// Notification Bell Component
class NotificationBell {
    constructor(userId) {
        this.userId = userId;
        this.connection = null;
        this.unreadCount = 0;
        this.init();
    }

    async init() {
        await this.loadStats();
        await this.connectSignalR();
        this.renderBell();
        this.setupEventListeners();
    }

    async loadStats() {
        try {
            const response = await fetch('/notifications/api/notifications/stats');
            const data = await response.json();
            if (data.success) {
                this.unreadCount = data.stats.unread;
                this.updateBadge();
            }
        } catch (error) {
            console.error('Error loading notification stats:', error);
        }
    }

    async connectSignalR() {
        try {
            const connection = new signalR.HubConnectionBuilder()
                .withUrl("/notificationHub", {
                    transport: signalR.HttpTransportType.WebSockets | signalR.HttpTransportType.LongPolling,
                    skipNegotiation: false,
                    withCredentials: true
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
                .configureLogging(signalR.LogLevel.Warning) // Reducir logging en producción
                .build();

            // Escuchar nuevas notificaciones
            connection.on("ReceiveNotification", (notification) => {
                this.unreadCount++;
                this.updateBadge();
                this.showNotificationToast(notification);
            });

            // Escuchar cuando se marca como leída
            connection.on("NotificationRead", (notificationId) => {
                this.unreadCount = Math.max(0, this.unreadCount - 1);
                this.updateBadge();
            });

            // Escuchar cuando se marcan todas como leídas
            connection.on("AllNotificationsRead", () => {
                this.unreadCount = 0;
                this.updateBadge();
            });

            // Escuchar cuando se elimina
            connection.on("NotificationDeleted", (notificationId) => {
                this.unreadCount = Math.max(0, this.unreadCount - 1);
                this.updateBadge();
            });

            // Manejo de reconexión
            connection.onreconnecting((error) => {
                console.log('SignalR reconectando...', error);
            });

            connection.onreconnected((connectionId) => {
                console.log('SignalR reconectado:', connectionId);
                // Re-uniéndose al grupo después de reconectar
                if (this.userId) {
                    connection.invoke("JoinUserGroup", this.userId).catch(err => {
                        console.error('Error re-uniéndose al grupo:', err);
                    });
                }
            });

            connection.onclose((error) => {
                if (error) {
                    console.warn('SignalR conexión cerrada con error:', error);
                } else {
                    console.log('SignalR conexión cerrada normalmente');
                }
            });

            // Iniciar conexión con timeout
            const startPromise = connection.start();
            const timeoutPromise = new Promise((_, reject) => 
                setTimeout(() => reject(new Error('Timeout conectando a SignalR')), 10000)
            );
            
            await Promise.race([startPromise, timeoutPromise]);
            
            // Unirse al grupo del usuario después de conectar
            if (this.userId) {
                try {
                    await connection.invoke("JoinUserGroup", this.userId);
                } catch (invokeError) {
                    console.warn('Error uniéndose al grupo de SignalR:', invokeError);
                    // Continuar aunque falle unirse al grupo
                }
            }

            this.connection = connection;
        } catch (error) {
            console.warn('Error conectando a SignalR (continuando sin conexión en tiempo real):', error.message || error);
            // No lanzar el error, permitir que la aplicación continúe sin SignalR
            // La aplicación funcionará sin notificaciones en tiempo real
            this.connection = null;
        }
    }

    renderBell() {
        const bellHtml = `
            <div class="relative">
                <button id="notificationBell" 
                        class="relative p-2 text-gray-600 hover:text-gray-900 transition-colors"
                        onclick="if(window.notificationBell) window.notificationBell.toggleDropdown(); else if(typeof showNotifications === 'function') showNotifications();">
                    <i class="fas fa-bell text-xl"></i>
                    <span id="notificationBadge" 
                          class="absolute top-0 right-0 bg-red-500 text-white text-xs rounded-full w-5 h-5 flex items-center justify-center hidden">
                        0
                    </span>
                </button>
                <div id="notificationDropdown" 
                     class="hidden fixed w-80 md:w-96 bg-white rounded-lg shadow-xl border border-gray-200"
                     style="display: none; z-index: 999999; background-color: #ffffff !important; opacity: 1 !important;">
                    <div class="p-4 border-b border-gray-200">
                        <div class="flex items-center justify-between">
                            <h3 class="font-bold text-gray-900">Notificaciones</h3>
                            <a href="/notifications" class="text-sm text-blue-600 hover:underline">Ver todas</a>
                        </div>
                    </div>
                    <div id="notificationList" class="max-h-96 overflow-y-auto">
                        <div class="p-8 text-center text-gray-500">
                            <i class="fas fa-spinner fa-spin text-2xl mb-2"></i>
                            <p>Cargando...</p>
                        </div>
                    </div>
                </div>
            </div>
        `;

        // Buscar el contenedor de notificaciones en el header contextual
        const notificationContainer = document.getElementById('notificationBellContainer');
        if (notificationContainer) {
            notificationContainer.innerHTML = bellHtml;
            return;
        }

        // Fallback: Buscar donde insertar la campana (normalmente en el header)
        const headerNav = document.querySelector('.hidden.md\\:flex.items-center.space-x-1');
        if (headerNav) {
            const bellContainer = document.createElement('div');
            bellContainer.innerHTML = bellHtml;
            headerNav.appendChild(bellContainer.firstElementChild);
        }
    }

    toggleDropdown() {
        const dropdown = document.getElementById('notificationDropdown');
        const bell = document.getElementById('notificationBell');
        if (dropdown && bell) {
            const isHidden = dropdown.classList.contains('hidden') || dropdown.style.display === 'none';
            
            if (isHidden) {
                // Calcular posición del dropdown basado en la posición del botón
                const bellRect = bell.getBoundingClientRect();
                dropdown.style.top = `${bellRect.bottom + window.scrollY + 8}px`;
                dropdown.style.right = `${window.innerWidth - bellRect.right}px`;
                dropdown.style.zIndex = '999999';
                dropdown.style.backgroundColor = '#ffffff';
                dropdown.style.opacity = '1';
                dropdown.style.display = 'block';
                dropdown.classList.remove('hidden');
                this.loadNotifications();
            } else {
                dropdown.style.display = 'none';
                dropdown.classList.add('hidden');
            }
        }
    }

    async loadNotifications() {
        try {
            const response = await fetch('/notifications/api/notifications?unreadOnly=false&limit=10');
            const data = await response.json();
            if (data.success) {
                this.renderNotifications(data.notifications);
            }
        } catch (error) {
            console.error('Error loading notifications:', error);
        }
    }

    renderNotifications(notifications) {
        const list = document.getElementById('notificationList');
        if (!list) return;

        if (notifications.length === 0) {
            list.innerHTML = `
                <div class="p-8 text-center text-gray-500">
                    <i class="fas fa-bell-slash text-2xl mb-2"></i>
                    <p>No hay notificaciones</p>
                </div>
            `;
            return;
        }

        list.innerHTML = notifications.map(notif => `
            <div class="p-4 border-b border-gray-100 hover:bg-gray-50 transition-colors ${notif.isRead ? 'opacity-75' : ''}">
                <div class="flex items-start gap-3">
                    <div class="flex-shrink-0">
                        <div class="w-8 h-8 rounded-full ${this.getTypeColor(notif.type)} flex items-center justify-center">
                            <i class="${notif.icon || 'fa-bell'} text-white text-xs"></i>
                        </div>
                    </div>
                    <div class="flex-1 min-w-0">
                        <p class="text-sm font-semibold text-gray-900 ${notif.isRead ? '' : 'font-bold'}">
                            ${notif.title}
                        </p>
                        <p class="text-xs text-gray-600 mt-1">${notif.message}</p>
                        <p class="text-xs text-gray-400 mt-1">${this.formatDate(notif.createdAt)}</p>
                        ${notif.actionUrl ? `
                            <a href="${notif.actionUrl}" class="mt-2 inline-block text-xs text-blue-600 hover:underline">
                                ${notif.actionText || 'Ver más'}
                            </a>
                        ` : ''}
                    </div>
                    ${!notif.isRead ? `
                        <button onclick="notificationBell.markAsRead('${notif.id}')" 
                                class="flex-shrink-0 p-1 text-gray-400 hover:text-blue-600">
                            <i class="fas fa-check text-xs"></i>
                        </button>
                    ` : ''}
                </div>
            </div>
        `).join('');
    }

    async markAsRead(notificationId) {
        try {
            const response = await fetch(`/notifications/api/notifications/${notificationId}/read`, {
                method: 'POST'
            });
            const data = await response.json();
            if (data.success) {
                this.loadNotifications();
                this.loadStats();
            }
        } catch (error) {
            console.error('Error marking as read:', error);
        }
    }

    updateBadge() {
        const badge = document.getElementById('notificationBadge');
        if (badge) {
            if (this.unreadCount > 0) {
                badge.textContent = this.unreadCount > 99 ? '99+' : this.unreadCount;
                badge.classList.remove('hidden');
            } else {
                badge.classList.add('hidden');
            }
        }
    }

    showNotificationToast(notification) {
        // Crear toast notification
        const toast = document.createElement('div');
        toast.className = 'fixed top-4 right-4 bg-white rounded-lg shadow-lg p-4 z-[9999] border-l-4 ' + this.getBorderColor(notification.type);
        toast.innerHTML = `
            <div class="flex items-start gap-3">
                <div class="flex-shrink-0">
                    <div class="w-8 h-8 rounded-full ${this.getTypeColor(notification.type)} flex items-center justify-center">
                        <i class="${notification.icon || 'fa-bell'} text-white text-xs"></i>
                    </div>
                </div>
                <div class="flex-1 min-w-0">
                    <p class="font-semibold text-gray-900">${notification.title}</p>
                    <p class="text-sm text-gray-600 mt-1">${notification.message}</p>
                </div>
                <button onclick="this.parentElement.remove()" class="flex-shrink-0 text-gray-400 hover:text-gray-600">
                    <i class="fas fa-times"></i>
                </button>
            </div>
        `;
        document.body.appendChild(toast);

        // Auto-remove after 5 seconds
        setTimeout(() => {
            toast.remove();
        }, 5000);
    }

    getTypeColor(type) {
        const colors = {
            'success': 'bg-green-500',
            'error': 'bg-red-500',
            'warning': 'bg-yellow-500',
            'info': 'bg-blue-500',
            'email': 'bg-purple-500',
            'system': 'bg-gray-500'
        };
        return colors[type] || 'bg-blue-500';
    }

    getBorderColor(type) {
        const colors = {
            'success': 'border-green-500',
            'error': 'border-red-500',
            'warning': 'border-yellow-500',
            'info': 'border-blue-500',
            'email': 'border-purple-500',
            'system': 'border-gray-500'
        };
        return colors[type] || 'border-blue-500';
    }

    formatDate(dateString) {
        const date = new Date(dateString);
        const now = new Date();
        const diff = now - date;
        const minutes = Math.floor(diff / 60000);
        const hours = Math.floor(diff / 3600000);
        const days = Math.floor(diff / 86400000);

        if (minutes < 1) return 'Ahora';
        if (minutes < 60) return `Hace ${minutes} min`;
        if (hours < 24) return `Hace ${hours} h`;
        if (days < 7) return `Hace ${days} días`;
        return date.toLocaleDateString('es-ES');
    }

    setupEventListeners() {
        // Cerrar dropdown al hacer clic fuera
        document.addEventListener('click', (e) => {
            const dropdown = document.getElementById('notificationDropdown');
            const bell = document.getElementById('notificationBell');
            if (dropdown && bell && !dropdown.contains(e.target) && !bell.contains(e.target)) {
                dropdown.style.display = 'none';
                dropdown.classList.add('hidden');
            }
        });
    }
}

// Inicializar cuando el DOM esté listo
let notificationBell;
document.addEventListener('DOMContentLoaded', () => {
    // Buscar userId en el header contextual o en el body
    const header = document.querySelector('header[data-user-id]');
    const userId = header?.getAttribute('data-user-id') || 
                   document.querySelector('[data-user-id]')?.getAttribute('data-user-id') || 
                   document.body.getAttribute('data-user-id');
    if (userId) {
        notificationBell = new NotificationBell(userId);
        window.notificationBell = notificationBell; // Hacer disponible globalmente
    }
});

