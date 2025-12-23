// Dashboard Enhanced - WebSockets y Polling
let dashboardHub = null;
let pollingInterval = null;
let charts = {};

// Inicialización cuando el DOM está listo
document.addEventListener('DOMContentLoaded', function() {
    initializeDashboard();
});

async function initializeDashboard() {
    // Cargar datos iniciales en paralelo
    await Promise.all([
        loadTodayMetrics(),
        loadRecentEmails(),
        loadAISuggestions(),
        loadUnreadNotifications()
    ]);

    // Inicializar WebSocket
    initializeWebSocket();

    // Iniciar polling cada 30 segundos
    startPolling();

    // Inicializar gráficos
    initializeCharts();

    // Configurar eventos
    setupEventListeners();
}

// ========== CARGA INICIAL DE DATOS ==========

async function loadTodayMetrics() {
    try {
        const response = await fetch('/api/metrics/today', {
            credentials: 'include' // Incluir cookies para autenticación
        });
        
        if (response.status === 401) {
            console.warn('No autenticado, redirigiendo a login...');
            window.location.href = '/auth/login';
            return;
        }
        
        const data = await response.json();
        
        if (data.success && data.metrics) {
            updateMetricsWidgets(data.metrics);
        }
    } catch (error) {
        console.error('Error cargando métricas del día:', error);
    }
}

async function loadRecentEmails() {
    try {
        const response = await fetch('/api/emails/recent?limit=10', {
            credentials: 'include' // Incluir cookies para autenticación
        });
        
        if (response.status === 401) {
            console.warn('No autenticado, redirigiendo a login...');
            window.location.href = '/auth/login';
            return;
        }
        
        const data = await response.json();
        
        if (data.success && data.emails) {
            renderRecentEmails(data.emails);
        } else {
            document.getElementById('recentEmailsContainer').innerHTML = 
                '<p class="text-sm text-gray-500 text-center py-4">No hay emails recientes</p>';
        }
    } catch (error) {
        console.error('Error cargando emails recientes:', error);
        document.getElementById('recentEmailsContainer').innerHTML = 
            '<p class="text-sm text-red-500 text-center py-4">Error al cargar emails</p>';
    }
}

async function loadAISuggestions() {
    try {
        const response = await fetch('/api/ai/suggestions', {
            credentials: 'include' // Incluir cookies para autenticación
        });
        
        if (response.status === 401) {
            console.warn('No autenticado, redirigiendo a login...');
            window.location.href = '/auth/login';
            return;
        }
        
        const data = await response.json();
        
        if (data.success && data.suggestions) {
            renderAISuggestions(data.suggestions);
        } else {
            document.getElementById('aiSuggestionsContainer').innerHTML = 
                '<p class="text-sm text-gray-500 text-center py-4">No hay sugerencias pendientes</p>';
        }
    } catch (error) {
        console.error('Error cargando sugerencias:', error);
        document.getElementById('aiSuggestionsContainer').innerHTML = 
            '<p class="text-sm text-red-500 text-center py-4">Error al cargar sugerencias</p>';
    }
}

async function loadUnreadNotifications() {
    try {
        const response = await fetch('/api/notifications/unread', {
            credentials: 'include' // Incluir cookies para autenticación
        });
        
        if (response.status === 401) {
            console.warn('No autenticado, redirigiendo a login...');
            window.location.href = '/auth/login';
            return;
        }
        
        const data = await response.json();
        
        if (data.success && data.notifications) {
            updateNotificationBell(data.notifications.length);
        }
    } catch (error) {
        console.error('Error cargando notificaciones:', error);
    }
}

// ========== WEBSOCKET (SignalR) ==========

function initializeWebSocket() {
    const userId = document.body.getAttribute('data-user-id');
    if (!userId) {
        console.warn('No se encontró userId, WebSocket no se inicializará');
        return;
    }

    // Construir URL con userId como query parameter para fallback
    let hubUrl = "/ws";
    if (userId) {
        hubUrl += `?userId=${encodeURIComponent(userId)}`;
    }

    dashboardHub = new signalR.HubConnectionBuilder()
        .withUrl(hubUrl, {
            transport: signalR.HttpTransportType.WebSockets | signalR.HttpTransportType.LongPolling,
            skipNegotiation: false,
            withCredentials: true // Incluir cookies para sesión
        })
        .withAutomaticReconnect({
            nextRetryDelayInMilliseconds: retryContext => {
                // Reintentar después de 0, 2, 10 y 30 segundos
                if (retryContext.previousRetryCount === 0) return 0;
                if (retryContext.previousRetryCount === 1) return 2000;
                if (retryContext.previousRetryCount === 2) return 10000;
                return 30000;
            }
        })
        .configureLogging(signalR.LogLevel.Information)
        .build();

    // Eventos del Hub
    dashboardHub.on("new_email", function(data) {
        console.log('Nuevo email recibido:', data);
        updateEmailCounters();
        loadRecentEmails(); // Recargar lista
    });

    dashboardHub.on("ai_processing_complete", function(data) {
        console.log('Procesamiento IA completado:', data);
        loadAISuggestions(); // Recargar sugerencias
        showNotification('Sugerencias de IA actualizadas', 'success');
    });

    dashboardHub.on("rule_executed", function(data) {
        console.log('Regla ejecutada:', data);
        showNotification(`Regla ejecutada: ${data.ruleName}`, 'info');
        updateMetricsWidgets(); // Actualizar métricas
    });

    dashboardHub.on("metrics_updated", function(data) {
        console.log('Métricas actualizadas:', data);
        updateMetricsWidgets(data);
    });

    // Manejo de conexión con timeout
    const startPromise = dashboardHub.start();
    const timeoutPromise = new Promise((_, reject) => 
        setTimeout(() => reject(new Error('Timeout conectando a SignalR')), 10000)
    );
    
    Promise.race([startPromise, timeoutPromise])
        .then(function() {
            console.log('Conectado al DashboardHub');
            // Suscribirse a eventos específicos
            dashboardHub.invoke("SubscribeToEvents", ["new_email", "ai_processing_complete", "rule_executed", "metrics_updated"])
                .catch(err => console.warn('Error suscribiéndose a eventos (continuando sin suscripción):', err));
        })
        .catch(function(err) {
            console.warn('Error conectando al Hub (continuando sin WebSocket):', err.message || err);
            // La aplicación continuará funcionando sin WebSocket
        });

    // Manejo de reconexión
    dashboardHub.onreconnecting(function() {
        console.log('Reconectando al DashboardHub...');
    });

    dashboardHub.onreconnected(function() {
        console.log('Reconectado al DashboardHub');
        // Re-suscribirse a eventos
        dashboardHub.invoke("SubscribeToEvents", ["new_email", "ai_processing_complete", "rule_executed", "metrics_updated"])
            .catch(err => console.error('Error re-suscribiéndose a eventos:', err));
    });

    dashboardHub.onclose(function() {
        console.log('Conexión cerrada');
    });
}

// ========== POLLING ==========

function startPolling() {
    // Polling cada 30 segundos
    pollingInterval = setInterval(async () => {
        try {
            // Cargar métricas actualizadas
            const metricsResponse = await fetch('/api/metrics/today', {
                credentials: 'include' // Incluir cookies para autenticación
            });
            
            if (metricsResponse.status === 401) {
                console.warn('No autenticado, deteniendo polling...');
                stopPolling();
                window.location.href = '/auth/login';
                return;
            }
            
            const metricsData = await metricsResponse.json();
            if (metricsData.success) {
                updateMetricsWidgets(metricsData.metrics);
            }

            // Cargar notificaciones
            const notificationsResponse = await fetch('/api/notifications/unread', {
                credentials: 'include' // Incluir cookies para autenticación
            });
            
            if (notificationsResponse.status === 401) {
                console.warn('No autenticado, deteniendo polling...');
                stopPolling();
                window.location.href = '/auth/login';
                return;
            }
            
            const notificationsData = await notificationsResponse.json();
            if (notificationsData.success) {
                updateNotificationBell(notificationsData.notifications.length);
            }
        } catch (error) {
            console.error('Error en polling:', error);
        }
    }, 30000); // 30 segundos
}

function stopPolling() {
    if (pollingInterval) {
        clearInterval(pollingInterval);
        pollingInterval = null;
    }
}

// ========== ACTUALIZACIÓN DE UI ==========

function updateMetricsWidgets(metrics) {
    if (!metrics) return;

    // Actualizar emails procesados
    if (metrics.emailsToday !== undefined) {
        document.getElementById('emailsToday').textContent = metrics.emailsToday;
        document.getElementById('totalEmails').textContent = metrics.emailsToday;
    }

    // Actualizar respuestas generadas
    if (metrics.repliesGenerated !== undefined) {
        document.getElementById('repliesToday').textContent = metrics.repliesGenerated;
        document.getElementById('totalReplies').textContent = metrics.repliesGenerated;
    }

    // Actualizar tiempo ahorrado
    if (metrics.timeSaved) {
        const hours = metrics.timeSaved.hours || 0;
        const minutes = metrics.timeSaved.minutes || 0;
        document.getElementById('timeSaved').textContent = `${hours}h ${minutes}m`;
    }
}

function renderRecentEmails(emails) {
    const container = document.getElementById('recentEmailsContainer');
    
    if (!emails || emails.length === 0) {
        container.innerHTML = '<p class="text-sm text-gray-500 text-center py-4">No hay emails recientes</p>';
        return;
    }

    container.innerHTML = emails.map(email => `
        <div class="flex items-start space-x-3 p-3 rounded-lg hover:bg-gray-50 transition-colors cursor-pointer" onclick="window.location.href='/email/view?id=${email.id}'">
            <div class="flex-shrink-0">
                <div class="w-10 h-10 bg-primary-100 rounded-full flex items-center justify-center">
                    <span class="text-primary-600 font-semibold text-sm">${email.from.charAt(0).toUpperCase()}</span>
                </div>
            </div>
            <div class="flex-1 min-w-0">
                <div class="flex items-center justify-between mb-1">
                    <p class="text-sm font-medium text-gray-900 truncate">${email.from}</p>
                    <span class="text-xs text-gray-500">${formatDate(email.receivedAt)}</span>
                </div>
                <p class="text-sm text-gray-600 truncate">${email.subject || 'Sin asunto'}</p>
                ${email.isRead ? '' : '<span class="inline-block w-2 h-2 bg-primary-600 rounded-full mt-1"></span>'}
            </div>
        </div>
    `).join('');
}

function renderAISuggestions(suggestions) {
    const container = document.getElementById('aiSuggestionsContainer');
    
    if (!suggestions || suggestions.length === 0) {
        container.innerHTML = '<p class="text-sm text-gray-500 text-center py-4">No hay sugerencias pendientes</p>';
        return;
    }

    container.innerHTML = suggestions.map((suggestion, index) => `
        <div class="p-4 bg-gradient-to-r from-primary-50 to-purple-50 rounded-lg border border-primary-200">
            <div class="flex items-start justify-between mb-2">
                <div class="flex items-center space-x-2">
                    <i class="fas fa-lightbulb text-yellow-500"></i>
                    <span class="text-sm font-semibold text-gray-900">Sugerencia ${index + 1}</span>
                </div>
                <span class="text-xs px-2 py-1 bg-primary-100 text-primary-700 rounded-full">${suggestion.tone || 'Profesional'}</span>
            </div>
            <p class="text-sm text-gray-700 line-clamp-2">${suggestion.text || suggestion.preview || 'Sin contenido'}</p>
            <button onclick="useSuggestion(${index})" class="mt-2 text-xs text-primary-600 hover:text-primary-700 font-medium">
                Usar sugerencia <i class="fas fa-arrow-right ml-1"></i>
            </button>
        </div>
    `).join('');
}

function updateNotificationBell(count) {
    const container = document.getElementById('notificationBellContainer');
    if (!container) return;

    // Si ya existe una campanilla renderizada por NotificationBell, solo actualizar el badge
    const existingBell = container.querySelector('#notificationBell');
    if (existingBell) {
        const badge = container.querySelector('#notificationBadge');
        if (badge) {
            if (count > 0) {
                badge.textContent = count > 9 ? '9+' : count;
                badge.classList.remove('hidden');
            } else {
                badge.classList.add('hidden');
            }
        }
        return;
    }

    // Si no existe, crear el botón básico
    container.innerHTML = `
        <button onclick="showNotifications()" class="relative p-2 text-gray-600 hover:text-gray-900 transition-colors">
            <i class="fas fa-bell text-xl"></i>
            ${count > 0 ? `<span class="absolute top-0 right-0 w-5 h-5 bg-red-500 text-white rounded-full text-xs flex items-center justify-center">${count > 9 ? '9+' : count}</span>` : ''}
        </button>
    `;
}

// Función para mostrar notificaciones (global)
window.showNotifications = function showNotifications() {
    // Si existe una instancia de NotificationBell, usar su método
    if (typeof window.notificationBell !== 'undefined' && window.notificationBell) {
        window.notificationBell.toggleDropdown();
        return;
    }
    
    // Si no, crear un modal simple de notificaciones
    const existingModal = document.getElementById('notificationsModal');
    if (existingModal) {
        existingModal.classList.remove('hidden');
        loadNotificationsInModal();
        return;
    }
    
    // Crear modal de notificaciones
    const modal = document.createElement('div');
    modal.id = 'notificationsModal';
    modal.className = 'fixed inset-0 bg-black bg-opacity-50 z-50 flex items-center justify-center p-4';
    modal.onclick = function(e) {
        if (e.target === modal) {
            modal.classList.add('hidden');
        }
    };
    
    modal.innerHTML = `
        <div class="bg-white rounded-lg shadow-xl max-w-md w-full max-h-[80vh] flex flex-col">
            <div class="p-4 border-b border-gray-200 flex items-center justify-between">
                <h3 class="text-lg font-semibold text-gray-900">Notificaciones</h3>
                <button onclick="document.getElementById('notificationsModal').classList.add('hidden')" 
                        class="text-gray-400 hover:text-gray-600 transition-colors">
                    <i class="fas fa-times"></i>
                </button>
            </div>
            <div id="notificationsList" class="flex-1 overflow-y-auto p-4">
                <div class="text-center text-gray-500 py-8">
                    <i class="fas fa-spinner fa-spin text-2xl mb-2"></i>
                    <p>Cargando notificaciones...</p>
                </div>
            </div>
            <div class="p-4 border-t border-gray-200 text-center">
                <a href="/notifications" class="text-primary-600 hover:text-primary-700 text-sm font-medium">
                    Ver todas las notificaciones
                </a>
            </div>
        </div>
    `;
    
    document.body.appendChild(modal);
    loadNotificationsInModal();
}

// Función para cargar notificaciones en el modal
async function loadNotificationsInModal() {
    const listContainer = document.getElementById('notificationsList');
    if (!listContainer) return;
    
    try {
        const response = await fetch('/api/notifications/unread', {
            credentials: 'include' // Incluir cookies para autenticación
        });
        
        if (response.status === 401) {
            listContainer.innerHTML = `
                <div class="text-center text-gray-500 py-8">
                    <i class="fas fa-exclamation-circle text-2xl mb-2"></i>
                    <p>Debes iniciar sesión para ver notificaciones</p>
                    <a href="/auth/login" class="text-primary-600 hover:text-primary-700 text-sm font-medium mt-2 inline-block">
                        Iniciar sesión
                    </a>
                </div>
            `;
            return;
        }
        
        const data = await response.json();
        
        if (data.success && data.notifications && data.notifications.length > 0) {
            listContainer.innerHTML = data.notifications.map(notif => `
                <div class="mb-4 p-3 bg-gray-50 rounded-lg border border-gray-200">
                    <div class="flex items-start justify-between">
                        <div class="flex-1">
                            <p class="text-sm font-medium text-gray-900">${notif.title || 'Notificación'}</p>
                            <p class="text-xs text-gray-600 mt-1">${notif.message || ''}</p>
                            <p class="text-xs text-gray-400 mt-2">${formatNotificationDate(notif.createdAt)}</p>
                        </div>
                    </div>
                </div>
            `).join('');
        } else {
            listContainer.innerHTML = `
                <div class="text-center text-gray-500 py-8">
                    <i class="fas fa-bell-slash text-3xl mb-2"></i>
                    <p>No hay notificaciones nuevas</p>
                </div>
            `;
        }
    } catch (error) {
        console.error('Error cargando notificaciones:', error);
        listContainer.innerHTML = `
            <div class="text-center text-red-500 py-8">
                <i class="fas fa-exclamation-circle text-2xl mb-2"></i>
                <p>Error al cargar notificaciones</p>
            </div>
        `;
    }
}

// Función auxiliar para formatear fecha
function formatNotificationDate(dateString) {
    if (!dateString) return '';
    const date = new Date(dateString);
    const now = new Date();
    const diffMs = now - date;
    const diffMins = Math.floor(diffMs / 60000);
    const diffHours = Math.floor(diffMs / 3600000);
    const diffDays = Math.floor(diffMs / 86400000);
    
    if (diffMins < 1) return 'Hace un momento';
    if (diffMins < 60) return `Hace ${diffMins} minuto${diffMins > 1 ? 's' : ''}`;
    if (diffHours < 24) return `Hace ${diffHours} hora${diffHours > 1 ? 's' : ''}`;
    if (diffDays < 7) return `Hace ${diffDays} día${diffDays > 1 ? 's' : ''}`;
    
    return date.toLocaleDateString('es-ES', { day: 'numeric', month: 'short' });
}

// ========== GRÁFICOS ==========

function initializeCharts() {
    // Gráfico de actividad
    const activityCtx = document.getElementById('activityChart');
    if (activityCtx) {
        charts.activity = new Chart(activityCtx, {
            type: 'line',
            data: {
                labels: [],
                datasets: [{
                    label: 'Emails',
                    data: [],
                    borderColor: 'rgb(37, 99, 235)',
                    backgroundColor: 'rgba(37, 99, 235, 0.1)',
                    tension: 0.4
                }, {
                    label: 'Respuestas',
                    data: [],
                    borderColor: 'rgb(16, 185, 129)',
                    backgroundColor: 'rgba(16, 185, 129, 0.1)',
                    tension: 0.4
                }]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                plugins: {
                    legend: {
                        position: 'top',
                    }
                },
                scales: {
                    y: {
                        beginAtZero: true
                    }
                }
            }
        });
    }

    // Gráfico de distribución
    const distributionCtx = document.getElementById('emailTypeChart');
    if (distributionCtx) {
        charts.distribution = new Chart(distributionCtx, {
            type: 'doughnut',
            data: {
                labels: [],
                datasets: [{
                    data: [],
                    backgroundColor: [
                        'rgba(37, 99, 235, 0.8)',
                        'rgba(16, 185, 129, 0.8)',
                        'rgba(139, 92, 246, 0.8)',
                        'rgba(245, 158, 11, 0.8)'
                    ]
                }]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                plugins: {
                    legend: {
                        position: 'bottom',
                    }
                }
            }
        });
    }
}

// ========== EVENTOS ==========

function setupEventListeners() {
    // Toggle sidebar
    const sidebarToggle = document.getElementById('sidebarToggle');
    const sidebar = document.getElementById('sidebar');
    const mainContent = document.getElementById('mainContent');
    
    if (sidebarToggle) {
        sidebarToggle.addEventListener('click', () => {
            sidebar.classList.toggle('collapsed');
            mainContent.classList.toggle('sidebar-collapsed');
        });
    }

    // Filtro de período
    const periodFilter = document.getElementById('periodFilter');
    if (periodFilter) {
        periodFilter.addEventListener('change', (e) => {
            loadMetricsForPeriod(e.target.value);
        });
    }
}

// ========== FUNCIONES AUXILIARES ==========

function formatDate(dateString) {
    const date = new Date(dateString);
    const now = new Date();
    const diffMs = now - date;
    const diffMins = Math.floor(diffMs / 60000);
    const diffHours = Math.floor(diffMs / 3600000);
    const diffDays = Math.floor(diffMs / 86400000);

    if (diffMins < 1) return 'Ahora';
    if (diffMins < 60) return `Hace ${diffMins}m`;
    if (diffHours < 24) return `Hace ${diffHours}h`;
    if (diffDays < 7) return `Hace ${diffDays}d`;
    return date.toLocaleDateString('es-ES');
}

function showNotification(message, type = 'info') {
    // Implementar notificación toast
    console.log(`[${type.toUpperCase()}] ${message}`);
}

function refreshSuggestions() {
    loadAISuggestions();
}

function useSuggestion(index) {
    // Implementar lógica para usar sugerencia
    console.log('Usar sugerencia:', index);
}

function loadMetricsForPeriod(period) {
    // Cargar métricas para el período seleccionado
    console.log('Cargar métricas para:', period);
}

function updateEmailCounters() {
    loadTodayMetrics();
}

// Limpiar al salir
window.addEventListener('beforeunload', () => {
    stopPolling();
    if (dashboardHub) {
        dashboardHub.stop();
    }
});
