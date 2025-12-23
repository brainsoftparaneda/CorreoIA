// Funciones principales de la bandeja de entrada
// Variables globales (se inicializan desde Razor en el HTML)

// Inicialización
document.addEventListener('DOMContentLoaded', function() {
    setupEventListeners();
    updateUIState();
    
    // Validar y renovar tokens automáticamente al cargar/refrescar
    validateAndRefreshTokens();
    
    // Solo cargar emails si el contenedor está vacío o si se solicita explícitamente
    // Si ya hay emails renderizados en el servidor, no limpiarlos
    const container = document.getElementById('emailListContainer');
    const hasRenderedEmails = container && container.querySelector('.email-row');
    
    if (!hasRenderedEmails) {
        // Solo cargar si no hay emails renderizados
        loadInbox(true);
    } else {
        // Si hay emails renderizados, actualizar el contador pero no recargar
        const renderedRows = container.querySelectorAll('.email-row');
        if (renderedRows.length > 0) {
            loadedEmailsCount = renderedRows.length;
            // Verificar si hay más emails disponibles
            const totalCount = parseInt(document.querySelector('[data-total-count]')?.getAttribute('data-total-count') || '0');
            hasMoreEmails = loadedEmailsCount < totalCount;
        }
    }

    // Verificar autenticación cada 5 minutos y renovar tokens si es necesario
    setInterval(function() {
        checkAuthStatus();
        validateAndRefreshTokens();
    }, 300000);
    
    // Validar y renovar tokens cuando la página vuelve a estar visible (usuario vuelve a la pestaña)
    document.addEventListener('visibilitychange', function() {
        if (!document.hidden) {
            // La página está visible nuevamente, validar tokens
            validateAndRefreshTokens();
        }
    });
    
    // Validar y renovar tokens cuando la ventana recibe foco (usuario vuelve a la ventana)
    window.addEventListener('focus', function() {
        validateAndRefreshTokens();
    });
});

// Función para validar y renovar tokens automáticamente
async function validateAndRefreshTokens() {
    try {
        const apiKey = getApiKey();
        if (!apiKey) {
            console.log('No hay API Key, saltando validación de tokens');
            return;
        }
        
        console.log('Validando y renovando tokens automáticamente...');
        
        const response = await fetch('/email/accounts/validate-and-refresh', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json'
            }
        });
        
        if (!response.ok) {
            console.error('Error validando tokens:', response.statusText);
            return;
        }
        
        const result = await response.json();
        
        if (result.success) {
            if (result.tokensRefreshed > 0) {
                console.log(`✅ Tokens renovados automáticamente: ${result.tokensRefreshed} cuenta(s)`);
                
                // Si se renovaron tokens, recargar el inbox para asegurar que todo esté actualizado
                if (result.tokensRefreshed > 0) {
                    setTimeout(() => {
                        refreshInbox();
                    }, 1000);
                }
            } else {
                console.log('✅ Todos los tokens están vigentes');
            }
            
            if (result.errors && result.errors.length > 0) {
                console.warn('Advertencias al validar tokens:', result.errors);
            }
        } else {
            console.error('Error en validación de tokens:', result.error);
        }
    } catch (error) {
        console.error('Error validando tokens automáticamente:', error);
        // No bloquear la aplicación si falla la validación
    }
}

function setupEventListeners() {
    // Seleccionar todos los correos
    document.getElementById('selectAll')?.addEventListener('change', function(e) {
        const checkboxes = document.querySelectorAll('.email-checkbox');
        checkboxes.forEach(cb => cb.checked = e.target.checked);
    });
    
    // Seleccionar todos los correos (versión dinámica)
    document.addEventListener('change', function(e) {
        if (e.target.id === 'selectAllDynamic') {
            const checkboxes = document.querySelectorAll('.email-checkbox');
            checkboxes.forEach(cb => cb.checked = e.target.checked);
        }
    });
    
    // Click en fila de correo (excepto en botones)
    document.addEventListener('click', function(e) {
        const row = e.target.closest('.email-row');
        if (row && !e.target.closest('.btn') && !e.target.closest('input[type="checkbox"]') && !e.target.closest('button') && !e.target.closest('a')) {
            const emailId = row.dataset.id;
            if (emailId) {
                openEmailDetailModal(emailId);
            }
        }
    });
    
    // Botón "ojo" (ver correo)
    document.addEventListener('click', function(e) {
        const viewBtn = e.target.closest('.view-email');
        if (viewBtn) {
            e.preventDefault();
            e.stopPropagation();
            const emailId = viewBtn.dataset.id || viewBtn.getAttribute('href')?.split('/').pop()?.split('?')[0];
            if (emailId) {
                openEmailDetailModal(emailId);
            }
        }
    });
    
    // Botones de IA (delegación de eventos para elementos dinámicos)
    document.addEventListener('click', function(e) {
        const aiBtn = e.target.closest('.ai-reply-btn');
        if (aiBtn) {
            e.stopPropagation();
            const emailId = aiBtn.dataset.id;
            const subject = aiBtn.dataset.subject;
            const from = aiBtn.dataset.from;
            
            currentEmailId = emailId;
            openAIReplyModal(subject, from);
        }
    });
    
    // Botones de analizar correo
    document.addEventListener('click', function(e) {
        const analyzeBtn = e.target.closest('.analyze-email-btn');
        if (analyzeBtn) {
            e.stopPropagation();
            const emailId = analyzeBtn.dataset.id;
            const subject = analyzeBtn.dataset.subject;
            const from = analyzeBtn.dataset.from;
            
            analyzeEmailFromRow(emailId, from, subject);
        }
    });
    
    // Botones de marcar como leído/no leído
    document.addEventListener('click', function(e) {
        const markBtn = e.target.closest('.mark-read-btn');
        if (markBtn) {
            e.stopPropagation();
            const emailId = markBtn.dataset.id;
            const isCurrentlyRead = markBtn.dataset.read === 'true';
            markAsRead(emailId, !isCurrentlyRead);
        }
    });
    
    // Botones de eliminar correo
    document.addEventListener('click', function(e) {
        const deleteBtn = e.target.closest('.delete-email-btn');
        if (deleteBtn) {
            e.stopPropagation();
            const emailId = deleteBtn.dataset.id;
            const subject = deleteBtn.dataset.subject || 'este correo';
            deleteEmail(emailId, subject);
        }
    });
    
    // Modal de IA reply
    const aiReplyModal = document.getElementById('aiReplyModal');
    if (aiReplyModal) {
        // Ya no usamos Bootstrap, pero mantenemos la lógica de reset
        aiReplyModal.addEventListener('click', function(e) {
            if (e.target === aiReplyModal) {
                resetAIReplyModal();
            }
        });
    }
    
    // Formulario de nuevo correo
    document.getElementById('composeForm')?.addEventListener('submit', function(e) {
        e.preventDefault();
        sendNewEmail();
    });
}

// Funciones de navegación y filtros
function changePage(page) {
    if (page < 1) return;
    
    // Validar que la página no exceda el total (se validará en el servidor también)
    currentPage = page;
    
    // Scroll suave hacia arriba
    window.scrollTo({ top: 0, behavior: 'smooth' });
    
    // Actualizar URL sin recargar
    updateBrowserURL();
    
    // Cargar inbox
    loadInbox();
}

// Función para cargar más correos (on-demand, 20 a la vez)
async function loadMoreEmails() {
    if (isLoadingMore || !hasMoreEmails || isLoading) return;
    
    try {
        isLoadingMore = true;
        showLoadMoreIndicator(true);
        
        // Calcular cuántos correos cargar (acumulativo: los ya cargados + 20 más)
        const nextLoadSize = loadedEmailsCount + LOAD_MORE_SIZE;
        
        const params = new URLSearchParams({
            page: 1,
            pageSize: nextLoadSize, // Total acumulativo de correos a mostrar
            search: currentSearch,
            sort: currentSort,
            filter: currentFilter
        });
        
        addApiKeyToParams(params);
        
        const response = await fetch(`/email/inbox/load?${params}`);
        const data = await response.json();
        
        if (data.error) {
            showNotification(data.error, 'danger');
            return;
        }
        
        // Agregar nuevos correos a la lista existente
        appendEmailsToInbox(data);
        
        // Actualizar estado
        if (data.pagination) {
            hasMoreEmails = data.pagination.hasMore || false;
            loadedEmailsCount = data.pagination.loadedCount || 0;
        }
        
    } catch (error) {
        console.error('Error loading more emails:', error);
        showNotification('Error cargando más correos: ' + error.message, 'danger');
    } finally {
        isLoadingMore = false;
        showLoadMoreIndicator(false);
    }
}

function applyFilter(filter) {
    currentFilter = filter;
    currentPage = 1;
    loadedEmailsCount = 0;
    hasMoreEmails = true;
    loadInbox(true);
    
    // Update active filter UI
    document.querySelectorAll('.stat-card').forEach(card => {
        card.classList.remove('active');
    });
}

function applySort(sort) {
    currentSort = sort;
    loadedEmailsCount = 0;
    hasMoreEmails = true;
    loadInbox(true);
}

function performSearch() {
    const searchInput = document.getElementById('searchInput');
    currentSearch = searchInput.value.trim();
    currentPage = 1;
    loadedEmailsCount = 0;
    hasMoreEmails = true;
    
    // Limpiar contenedor antes de nueva búsqueda
    const container = document.getElementById('emailListContainer');
    if (container) {
        container.innerHTML = '';
    }
    
    loadInbox();
}

function handleSearchKeyPress(e) {
    if (e.key === 'Enter') {
        performSearch();
    }
}

function resetFilters() {
    currentSearch = '';
    currentFilter = 'all';
    currentSort = 'date';
    currentPage = 1;
    loadedEmailsCount = 0;
    hasMoreEmails = true;
    
    document.getElementById('searchInput').value = '';
    loadInbox(true);
}

// Funciones de carga de datos
async function loadInbox(reset = true) {
    if (isLoading) return;
    
    try {
        isLoading = true;
        showLoading(true);
        
        // Si es reset, limpiar contenedor y resetear contadores
        if (reset) {
            loadedEmailsCount = 0;
            hasMoreEmails = true;
            const container = document.getElementById('emailListContainer');
            if (container) {
                container.innerHTML = '';
            }
        }
        
        // Calcular tamaño de carga (inicial o acumulativo)
        const loadSize = reset ? INITIAL_LOAD_SIZE : (loadedEmailsCount + LOAD_MORE_SIZE);
        
        const params = new URLSearchParams({
            page: 1,
            pageSize: loadSize,
            search: currentSearch,
            sort: currentSort,
            filter: currentFilter
        });
        
        addApiKeyToParams(params);
        
        const response = await fetch(`/email/inbox/load?${params}`);
        const data = await response.json();
        
        if (data.error) {
            showNotification(data.error, 'danger');
            return;
        }
        
        if (reset) {
            updateInboxUI(data);
        } else {
            appendEmailsToInbox(data);
        }
        
        updateStatsUI(data.stats);
        
        // Actualizar estado de carga on-demand
        if (data.pagination) {
            hasMoreEmails = data.pagination.hasMore || false;
            loadedEmailsCount = data.pagination.loadedCount || 0;
        }
        
    } catch (error) {
        console.error('Error loading inbox:', error);
        showNotification('Error cargando correos: ' + error.message, 'danger');
    } finally {
        isLoading = false;
        showLoading(false);
    }
}

function updateInboxUI(data) {
    const container = document.getElementById('emailListContainer');
    if (!container) return;
    
    if (!data.emails || data.emails.length === 0) {
        container.innerHTML = `
            <div class="text-center py-12">
                <div class="mb-6">
                    <i class="fas fa-inbox text-6xl text-gray-400 mb-4"></i>
                    <h3 class="text-xl font-semibold text-gray-600 mb-2">No hay correos en la bandeja</h3>
                    <p class="text-gray-500 mb-6">No se encontraron correos con los filtros aplicados.</p>
                    <button class="px-6 py-3 bg-primary-600 text-white rounded-lg hover:bg-primary-700 transition-colors font-medium reset-filters-btn">
                        <i class="fas fa-redo mr-2"></i>Restablecer filtros
                    </button>
                </div>
            </div>
        `;
        
        // Agregar event listener al botón de reset
        const resetBtn = container.querySelector('.reset-filters-btn');
        if (resetBtn) {
            resetBtn.addEventListener('click', resetFilters);
        }
        return;
    }

    // Generar HTML para desktop (tabla) y mobile (tarjetas)
    const isMobile = window.innerWidth < 768;
    
    if (isMobile) {
        // Vista móvil: Tarjetas
        let cardsHtml = '<div class="md:hidden space-y-3">';
        
        data.emails.forEach(email => {
            const isImportant = email.importance === "High";
            const hasAttachment = email.hasAttachments;
            const isUnread = !email.isRead;
            const senderInitial = email.from ? email.from.substring(0, 1).toUpperCase() : "?";
            
            let senderName = "Desconocido";
            const atSymbol = String.fromCharCode(64);
            if (email.from && email.from.includes(atSymbol)) {
                const senderParts = email.from.split(atSymbol);
                senderName = senderParts[0] || "Desconocido";
            }
            
            const apiKey = getApiKey();
            const apiKeyParam = apiKey ? `?apiKey=${encodeURIComponent(apiKey)}` : '';
            
            cardsHtml += `
                <div class="email-row bg-white rounded-xl shadow-sm border border-gray-200 p-4 transition-all duration-200 hover:shadow-md active:scale-[0.98] ${isUnread ? 'border-l-4 border-l-primary-500 bg-blue-50/30' : ''} ${isImportant ? 'border-l-4 border-l-red-500' : ''}" 
                     data-id="${email.id}" data-read="${isUnread ? 'false' : 'true'}">
                    <div class="flex items-start justify-between mb-3">
                        <div class="flex items-center flex-1 min-w-0">
                            <input class="email-checkbox w-5 h-5 text-primary-600 border-gray-300 rounded focus:ring-2 focus:ring-primary-500 cursor-pointer mr-3 flex-shrink-0" type="checkbox" value="${email.id}">
                            <div class="flex-shrink-0 h-12 w-12 rounded-xl flex items-center justify-center text-white font-bold text-base shadow-md ${isImportant ? 'bg-gradient-to-br from-red-500 to-red-600' : isUnread ? 'bg-gradient-to-br from-primary-600 to-primary-700' : 'bg-gradient-to-br from-gray-400 to-gray-500'}">
                                ${senderInitial}
                            </div>
                            <div class="ml-3 flex-1 min-w-0">
                                <div class="flex items-center gap-2 mb-1">
                                    <div class="text-sm font-bold ${isUnread ? 'text-gray-900' : 'text-gray-700'} truncate">${escapeHtml(email.from)}</div>
                                    ${isUnread ? '<span class="inline-flex items-center justify-center w-2 h-2 rounded-full bg-primary-600 flex-shrink-0"></span>' : ''}
                                </div>
                                <div class="text-xs text-gray-500 truncate">${escapeHtml(senderName)}</div>
                            </div>
                        </div>
                        <div class="text-xs text-gray-500 ml-2 flex-shrink-0 text-right">
                            <div class="font-medium">${formatDate(email.receivedDateTime)}</div>
                            <div>${formatTime(email.receivedDateTime)}</div>
                        </div>
                    </div>
                    <div class="mb-3">
                        <div class="text-sm ${isUnread ? 'font-bold text-gray-900' : 'font-semibold text-gray-800'} mb-2 line-clamp-2">${escapeHtml(email.subject)}</div>
                        <div class="flex flex-wrap items-center gap-2">
                            ${isUnread ? '<span class="inline-flex items-center px-2 py-0.5 rounded-full text-xs font-semibold bg-primary-100 text-primary-800 border border-primary-200"><i class="fas fa-circle text-[6px] mr-1.5"></i>Nuevo</span>' : ''}
                            ${isImportant ? '<span class="inline-flex items-center px-2 py-0.5 rounded-full text-xs font-semibold bg-red-100 text-red-800 border border-red-200"><i class="fas fa-exclamation-circle text-xs mr-1"></i>Urgente</span>' : ''}
                            ${hasAttachment ? '<span class="inline-flex items-center px-2 py-0.5 rounded-full text-xs font-semibold bg-gray-100 text-gray-700 border border-gray-200"><i class="fas fa-paperclip text-xs"></i></span>' : ''}
                        </div>
                    </div>
                    <div class="flex items-center justify-between pt-3 border-t border-gray-100">
                        <div class="flex items-center gap-2">
                            <a href="/email/view/${email.id}${apiKeyParam}" 
                               class="flex items-center justify-center w-10 h-10 text-primary-600 hover:bg-primary-50 rounded-lg transition-all active:scale-95 view-email" 
                               title="Ver correo" data-id="${email.id}">
                                <i class="fas fa-eye text-sm"></i>
                            </a>
                            <button class="flex items-center justify-center w-10 h-10 text-green-600 hover:bg-green-50 rounded-lg transition-all active:scale-95 ai-reply-btn"
                                    data-id="${email.id}"
                                    data-subject="${escapeHtml(email.subject)}"
                                    data-from="${escapeHtml(email.from)}"
                                    title="Respuesta IA">
                                <i class="fas fa-robot text-sm"></i>
                            </button>
                            <button class="flex items-center justify-center w-10 h-10 text-blue-600 hover:bg-blue-50 rounded-lg transition-all active:scale-95 analyze-email-btn"
                                    data-id="${email.id}"
                                    data-subject="${escapeHtml(email.subject)}"
                                    data-from="${escapeHtml(email.from)}"
                                    title="Analizar correo">
                                <i class="fas fa-search text-sm"></i>
                            </button>
                        </div>
                        <div class="flex items-center gap-2">
                            <button class="flex items-center justify-center w-10 h-10 ${isUnread ? 'text-yellow-600 hover:bg-yellow-50' : 'text-blue-600 hover:bg-blue-50'} rounded-lg transition-all active:scale-95 mark-read-btn" 
                                    data-id="${email.id}"
                                    data-read="${isUnread ? 'false' : 'true'}" 
                                    title="${isUnread ? 'Marcar como leído' : 'Marcar como no leído'}">
                                <i class="fas fa-${isUnread ? 'check-double' : 'envelope'} text-sm"></i>
                            </button>
                            <button class="flex items-center justify-center w-10 h-10 text-red-600 hover:bg-red-50 rounded-lg transition-all active:scale-95 delete-email-btn"
                                    data-id="${email.id}"
                                    data-subject="${escapeHtml(email.subject)}"
                                    title="Eliminar correo">
                                <i class="fas fa-trash-alt text-sm"></i>
                            </button>
                        </div>
                    </div>
                </div>`;
        });
        
        cardsHtml += '</div>';
        container.innerHTML = cardsHtml;
    } else {
        // Vista desktop: Tabla
        let tableHtml = `
            <div class="hidden md:block bg-white rounded-xl shadow-sm overflow-hidden border border-gray-200">
                <div class="overflow-x-auto">
                    <table class="min-w-full divide-y divide-gray-200" id="emailsTable">
                        <thead class="bg-gradient-to-r from-gray-50 to-gray-100">
                            <tr>
                                <th class="px-4 lg:px-6 py-4 text-left text-xs font-semibold text-gray-600 uppercase tracking-wider w-12">
                                    <input type="checkbox" id="selectAllDynamic" class="w-5 h-5 text-primary-600 border-gray-300 rounded focus:ring-2 focus:ring-primary-500 cursor-pointer transition-all">
                                </th>
                                <th class="px-4 lg:px-6 py-4 text-left text-xs font-semibold text-gray-600 uppercase tracking-wider w-64">Remitente</th>
                                <th class="px-4 lg:px-6 py-4 text-left text-xs font-semibold text-gray-600 uppercase tracking-wider">Asunto</th>
                                <th class="px-4 lg:px-6 py-4 text-center text-xs font-semibold text-gray-600 uppercase tracking-wider w-32">Recibido</th>
                                <th class="px-4 lg:px-6 py-4 text-center text-xs font-semibold text-gray-600 uppercase tracking-wider w-40">Acciones</th>
                            </tr>
                        </thead>
                        <tbody class="bg-white divide-y divide-gray-100" id="emailsTableBody">`;
        
        data.emails.forEach(email => {
            const isImportant = email.importance === "High";
            const hasAttachment = email.hasAttachments;
            const isUnread = !email.isRead;
            const senderInitial = email.from ? email.from.substring(0, 1).toUpperCase() : "?";
            
            let senderName = "Desconocido";
            const atSymbol = String.fromCharCode(64);
            if (email.from && email.from.includes(atSymbol)) {
                const senderParts = email.from.split(atSymbol);
                senderName = senderParts[0] || "Desconocido";
            }
            
            const apiKey = getApiKey();
            const apiKeyParam = apiKey ? `?apiKey=${encodeURIComponent(apiKey)}` : '';
            
            tableHtml += `
                <tr class="email-row ${isUnread ? 'bg-blue-50/50' : 'bg-white'} ${isImportant ? 'border-l-4 border-red-500' : ''} hover:bg-gray-50 transition-all duration-200 cursor-pointer group border-b border-gray-100" 
                    data-id="${email.id}" data-read="${isUnread ? 'false' : 'true'}">
                    <td class="px-4 lg:px-6 py-4 whitespace-nowrap">
                        <input class="email-checkbox w-5 h-5 text-primary-600 border-gray-300 rounded focus:ring-2 focus:ring-primary-500 cursor-pointer transition-all" type="checkbox" value="${email.id}">
                    </td>
                    <td class="px-4 lg:px-6 py-4 whitespace-nowrap">
                        <div class="flex items-center">
                            <div class="flex-shrink-0 h-11 w-11 rounded-xl flex items-center justify-center text-white font-bold text-sm shadow-md transition-transform group-hover:scale-110 ${isImportant ? 'bg-gradient-to-br from-red-500 to-red-600' : isUnread ? 'bg-gradient-to-br from-primary-600 to-primary-700' : 'bg-gradient-to-br from-gray-400 to-gray-500'}">
                                ${senderInitial}
                            </div>
                            <div class="ml-4 min-w-0 flex-1">
                                <div class="text-sm font-semibold ${isUnread ? 'text-gray-900' : 'text-gray-700'} truncate">${escapeHtml(email.from)}</div>
                                <div class="text-xs text-gray-500 truncate">${escapeHtml(senderName)}</div>
                            </div>
                        </div>
                    </td>
                    <td class="px-4 lg:px-6 py-4">
                        <div class="flex items-center flex-wrap gap-2">
                            <span class="text-sm ${isUnread ? 'font-bold text-gray-900' : 'font-medium text-gray-700'}">${escapeHtml(email.subject)}</span>
                            ${isUnread ? '<span class="inline-flex items-center px-2 py-0.5 rounded-full text-xs font-semibold bg-primary-100 text-primary-800 border border-primary-200"><i class="fas fa-circle text-[6px] mr-1.5"></i>Nuevo</span>' : ''}
                            ${isImportant ? '<span class="inline-flex items-center px-2 py-0.5 rounded-full text-xs font-semibold bg-red-100 text-red-800 border border-red-200"><i class="fas fa-exclamation-circle text-xs mr-1"></i>Urgente</span>' : ''}
                            ${hasAttachment ? '<span class="inline-flex items-center px-2 py-0.5 rounded-full text-xs font-semibold bg-gray-100 text-gray-700 border border-gray-200"><i class="fas fa-paperclip text-xs"></i></span>' : ''}
                        </div>
                    </td>
                    <td class="px-4 lg:px-6 py-4 whitespace-nowrap text-center">
                        <div class="text-sm font-medium text-gray-900">${formatDate(email.receivedDateTime)}</div>
                        <div class="text-xs text-gray-500">${formatTime(email.receivedDateTime)}</div>
                    </td>
                    <td class="px-4 lg:px-6 py-4 whitespace-nowrap">
                        <div class="flex items-center justify-center gap-1">
                            <a href="/email/view/${email.id}${apiKeyParam}" 
                               class="p-2 text-primary-600 hover:bg-primary-50 rounded-lg transition-all hover:scale-110 active:scale-95 view-email" 
                               title="Ver correo" data-id="${email.id}">
                                <i class="fas fa-eye text-sm"></i>
                            </a>
                            <button class="p-2 text-green-600 hover:bg-green-50 rounded-lg transition-all hover:scale-110 active:scale-95 ai-reply-btn"
                                    data-id="${email.id}"
                                    data-subject="${escapeHtml(email.subject)}"
                                    data-from="${escapeHtml(email.from)}"
                                    title="Respuesta IA">
                                <i class="fas fa-robot text-sm"></i>
                            </button>
                            <button class="p-2 text-blue-600 hover:bg-blue-50 rounded-lg transition-all hover:scale-110 active:scale-95 analyze-email-btn"
                                    data-id="${email.id}"
                                    data-subject="${escapeHtml(email.subject)}"
                                    data-from="${escapeHtml(email.from)}"
                                    title="Analizar correo">
                                <i class="fas fa-search text-sm"></i>
                            </button>
                            <button class="p-2 ${isUnread ? 'text-yellow-600 hover:bg-yellow-50' : 'text-blue-600 hover:bg-blue-50'} rounded-lg transition-all hover:scale-110 active:scale-95 mark-read-btn" 
                                    data-id="${email.id}"
                                    data-read="${isUnread ? 'false' : 'true'}" 
                                    title="${isUnread ? 'Marcar como leído' : 'Marcar como no leído'}">
                                <i class="fas fa-${isUnread ? 'check-double' : 'envelope'} text-sm"></i>
                            </button>
                            <button class="p-2 text-red-600 hover:bg-red-50 rounded-lg transition-all hover:scale-110 active:scale-95 delete-email-btn"
                                    data-id="${email.id}"
                                    data-subject="${escapeHtml(email.subject)}"
                                    title="Eliminar correo">
                                <i class="fas fa-trash-alt text-sm"></i>
                            </button>
                        </div>
                    </td>
                </tr>`;
        });
        
        tableHtml += `</tbody></table></div></div>`;
        container.innerHTML = tableHtml;
    }
    
    // Agregar indicador de carga más (botón on-demand)
    if (data.pagination && data.pagination.hasMore) {
        container.innerHTML += `
            <div id="loadMoreIndicator" class="mt-4 text-center py-4">
                <button onclick="loadMoreEmails()" class="px-6 py-3 bg-primary-600 text-white rounded-lg hover:bg-primary-700 transition-colors font-medium min-w-[200px] min-h-[44px]">
                    <i class="fas fa-arrow-down mr-2"></i>Cargar más correos (20)
                </button>
            </div>`;
    }
    
    // Actualizar paginación en contenedor separado (solo info)
    updatePaginationContainer(data.pagination);
    
    setupEventListeners(); // Re-setup listeners para los nuevos elementos
}

// Función para agregar más correos a la lista existente
function appendEmailsToInbox(data) {
    if (!data.emails || data.emails.length === 0) return;
    
    const apiKey = getApiKey();
    const apiKeyParam = apiKey ? `?apiKey=${encodeURIComponent(apiKey)}` : '';
    const isMobile = window.innerWidth < 768;
    
    // Obtener solo los nuevos correos (después de los ya cargados)
    const newEmails = data.emails.slice(loadedEmailsCount);
    
    if (newEmails.length === 0) {
        // No hay nuevos correos, actualizar indicador
        const loadMoreIndicator = document.getElementById('loadMoreIndicator');
        if (loadMoreIndicator) {
            loadMoreIndicator.innerHTML = `
                <p class="text-gray-500 text-sm py-4">No hay más correos para cargar</p>
            `;
        }
        hasMoreEmails = false;
        return;
    }
    
    if (isMobile) {
        // Agregar tarjetas móviles
        const cardsContainer = document.querySelector('.md\\:hidden.space-y-3');
        if (cardsContainer) {
            newEmails.forEach(email => {
                const cardHtml = createMobileEmailCard(email, apiKeyParam);
                cardsContainer.insertAdjacentHTML('beforeend', cardHtml);
            });
        }
    } else {
        // Agregar filas a la tabla
        const tbody = document.getElementById('emailsTableBody');
        if (!tbody) return;
        
        newEmails.forEach(email => {
            const rowHtml = createDesktopEmailRow(email, apiKeyParam);
            tbody.insertAdjacentHTML('beforeend', rowHtml);
        });
    }
    
    // Actualizar indicador de carga más
    const loadMoreIndicator = document.getElementById('loadMoreIndicator');
    if (data.pagination && data.pagination.hasMore) {
        if (!loadMoreIndicator) {
            const container = document.getElementById('emailListContainer');
            if (container) {
                container.innerHTML += `
                    <div id="loadMoreIndicator" class="mt-4 text-center py-4">
                        <button onclick="loadMoreEmails()" class="px-6 py-3 bg-primary-600 text-white rounded-lg hover:bg-primary-700 transition-colors font-medium min-w-[200px] min-h-[44px]">
                            <i class="fas fa-arrow-down mr-2"></i>Cargar más correos (20)
                        </button>
                    </div>`;
            }
        } else {
            // Actualizar el botón existente
            loadMoreIndicator.innerHTML = `
                <button onclick="loadMoreEmails()" class="px-6 py-3 bg-primary-600 text-white rounded-lg hover:bg-primary-700 transition-colors font-medium min-w-[200px] min-h-[44px]">
                    <i class="fas fa-arrow-down mr-2"></i>Cargar más correos (20)
                </button>`;
        }
    } else if (loadMoreIndicator) {
        loadMoreIndicator.remove();
    }
    
    setupEventListeners(); // Re-setup listeners para los nuevos elementos
}

// Función helper para crear tarjeta móvil
function createMobileEmailCard(email, apiKeyParam) {
    const isImportant = email.importance === "High";
    const hasAttachment = email.hasAttachments;
    const isUnread = !email.isRead;
    const senderInitial = email.from ? email.from.substring(0, 1).toUpperCase() : "?";
    
    let senderName = "Desconocido";
    const atSymbol = String.fromCharCode(64);
    if (email.from && email.from.includes(atSymbol)) {
        const senderParts = email.from.split(atSymbol);
        senderName = senderParts[0] || "Desconocido";
    }
    
    return `
        <div class="email-row bg-white rounded-xl shadow-sm border border-gray-200 p-4 transition-all duration-200 hover:shadow-md active:scale-[0.98] ${isUnread ? 'border-l-4 border-l-primary-500 bg-blue-50/30' : ''} ${isImportant ? 'border-l-4 border-l-red-500' : ''}" 
             data-id="${email.id}" data-read="${isUnread ? 'false' : 'true'}">
            <div class="flex items-start justify-between mb-3">
                <div class="flex items-center flex-1 min-w-0">
                    <input class="email-checkbox w-5 h-5 text-primary-600 border-gray-300 rounded focus:ring-2 focus:ring-primary-500 cursor-pointer mr-3 flex-shrink-0" type="checkbox" value="${email.id}">
                    <div class="flex-shrink-0 h-12 w-12 rounded-xl flex items-center justify-center text-white font-bold text-base shadow-md ${isImportant ? 'bg-gradient-to-br from-red-500 to-red-600' : isUnread ? 'bg-gradient-to-br from-primary-600 to-primary-700' : 'bg-gradient-to-br from-gray-400 to-gray-500'}">
                        ${senderInitial}
                    </div>
                    <div class="ml-3 flex-1 min-w-0">
                        <div class="flex items-center gap-2 mb-1">
                            <div class="text-sm font-bold ${isUnread ? 'text-gray-900' : 'text-gray-700'} truncate">${escapeHtml(email.from)}</div>
                            ${isUnread ? '<span class="inline-flex items-center justify-center w-2 h-2 rounded-full bg-primary-600 flex-shrink-0"></span>' : ''}
                        </div>
                        <div class="text-xs text-gray-500 truncate">${escapeHtml(senderName)}</div>
                    </div>
                </div>
                <div class="text-xs text-gray-500 ml-2 flex-shrink-0 text-right">
                    <div class="font-medium">${formatDate(email.receivedDateTime)}</div>
                    <div>${formatTime(email.receivedDateTime)}</div>
                </div>
            </div>
            <div class="mb-3">
                <div class="text-sm ${isUnread ? 'font-bold text-gray-900' : 'font-semibold text-gray-800'} mb-2 line-clamp-2">${escapeHtml(email.subject)}</div>
                <div class="flex flex-wrap items-center gap-2">
                    ${isUnread ? '<span class="inline-flex items-center px-2 py-0.5 rounded-full text-xs font-semibold bg-primary-100 text-primary-800 border border-primary-200"><i class="fas fa-circle text-[6px] mr-1.5"></i>Nuevo</span>' : ''}
                    ${isImportant ? '<span class="inline-flex items-center px-2 py-0.5 rounded-full text-xs font-semibold bg-red-100 text-red-800 border border-red-200"><i class="fas fa-exclamation-circle text-xs mr-1"></i>Urgente</span>' : ''}
                    ${hasAttachment ? '<span class="inline-flex items-center px-2 py-0.5 rounded-full text-xs font-semibold bg-gray-100 text-gray-700 border border-gray-200"><i class="fas fa-paperclip text-xs"></i></span>' : ''}
                </div>
            </div>
            <div class="flex items-center justify-between pt-3 border-t border-gray-100">
                <div class="flex items-center gap-2">
                    <a href="/email/view/${email.id}${apiKeyParam}" 
                       class="flex items-center justify-center w-10 h-10 text-primary-600 hover:bg-primary-50 rounded-lg transition-all active:scale-95 view-email" 
                       title="Ver correo" data-id="${email.id}">
                        <i class="fas fa-eye text-sm"></i>
                    </a>
                    <button class="flex items-center justify-center w-10 h-10 text-green-600 hover:bg-green-50 rounded-lg transition-all active:scale-95 ai-reply-btn"
                            data-id="${email.id}"
                            data-subject="${escapeHtml(email.subject)}"
                            data-from="${escapeHtml(email.from)}"
                            title="Respuesta IA">
                        <i class="fas fa-robot text-sm"></i>
                    </button>
                    <button class="flex items-center justify-center w-10 h-10 text-blue-600 hover:bg-blue-50 rounded-lg transition-all active:scale-95 analyze-email-btn"
                            data-id="${email.id}"
                            data-subject="${escapeHtml(email.subject)}"
                            data-from="${escapeHtml(email.from)}"
                            title="Analizar correo">
                        <i class="fas fa-search text-sm"></i>
                    </button>
                </div>
                <div class="flex items-center gap-2">
                    <button class="flex items-center justify-center w-10 h-10 ${isUnread ? 'text-yellow-600 hover:bg-yellow-50' : 'text-blue-600 hover:bg-blue-50'} rounded-lg transition-all active:scale-95 mark-read-btn" 
                            data-id="${email.id}"
                            data-read="${isUnread ? 'false' : 'true'}" 
                            title="${isUnread ? 'Marcar como leído' : 'Marcar como no leído'}">
                        <i class="fas fa-${isUnread ? 'check-double' : 'envelope'} text-sm"></i>
                    </button>
                    <button class="flex items-center justify-center w-10 h-10 text-red-600 hover:bg-red-50 rounded-lg transition-all active:scale-95 delete-email-btn"
                            data-id="${email.id}"
                            data-subject="${escapeHtml(email.subject)}"
                            title="Eliminar correo">
                        <i class="fas fa-trash-alt text-sm"></i>
                    </button>
                </div>
            </div>
        </div>`;
}

// Función helper para crear fila desktop
function createDesktopEmailRow(email, apiKeyParam) {
    const isImportant = email.importance === "High";
    const hasAttachment = email.hasAttachments;
    const isUnread = !email.isRead;
    const senderInitial = email.from ? email.from.substring(0, 1).toUpperCase() : "?";
    
    let senderName = "Desconocido";
    const atSymbol = String.fromCharCode(64);
    if (email.from && email.from.includes(atSymbol)) {
        const senderParts = email.from.split(atSymbol);
        senderName = senderParts[0] || "Desconocido";
    }
    
    return `
        <tr class="email-row ${isUnread ? 'bg-blue-50/50' : 'bg-white'} ${isImportant ? 'border-l-4 border-red-500' : ''} hover:bg-gray-50 transition-all duration-200 cursor-pointer group border-b border-gray-100" 
            data-id="${email.id}" data-read="${isUnread ? 'false' : 'true'}">
            <td class="px-4 lg:px-6 py-4 whitespace-nowrap">
                <input class="email-checkbox w-5 h-5 text-primary-600 border-gray-300 rounded focus:ring-2 focus:ring-primary-500 cursor-pointer transition-all" type="checkbox" value="${email.id}">
            </td>
            <td class="px-4 lg:px-6 py-4 whitespace-nowrap">
                <div class="flex items-center">
                    <div class="flex-shrink-0 h-11 w-11 rounded-xl flex items-center justify-center text-white font-bold text-sm shadow-md transition-transform group-hover:scale-110 ${isImportant ? 'bg-gradient-to-br from-red-500 to-red-600' : isUnread ? 'bg-gradient-to-br from-primary-600 to-primary-700' : 'bg-gradient-to-br from-gray-400 to-gray-500'}">
                        ${senderInitial}
                    </div>
                    <div class="ml-4 min-w-0 flex-1">
                        <div class="text-sm font-semibold ${isUnread ? 'text-gray-900' : 'text-gray-700'} truncate">${escapeHtml(email.from)}</div>
                        <div class="text-xs text-gray-500 truncate">${escapeHtml(senderName)}</div>
                    </div>
                </div>
            </td>
            <td class="px-4 lg:px-6 py-4">
                <div class="flex items-center flex-wrap gap-2">
                    <span class="text-sm ${isUnread ? 'font-bold text-gray-900' : 'font-medium text-gray-700'}">${escapeHtml(email.subject)}</span>
                    ${isUnread ? '<span class="inline-flex items-center px-2 py-0.5 rounded-full text-xs font-semibold bg-primary-100 text-primary-800 border border-primary-200"><i class="fas fa-circle text-[6px] mr-1.5"></i>Nuevo</span>' : ''}
                    ${isImportant ? '<span class="inline-flex items-center px-2 py-0.5 rounded-full text-xs font-semibold bg-red-100 text-red-800 border border-red-200"><i class="fas fa-exclamation-circle text-xs mr-1"></i>Urgente</span>' : ''}
                    ${hasAttachment ? '<span class="inline-flex items-center px-2 py-0.5 rounded-full text-xs font-semibold bg-gray-100 text-gray-700 border border-gray-200"><i class="fas fa-paperclip text-xs"></i></span>' : ''}
                </div>
            </td>
            <td class="px-4 lg:px-6 py-4 whitespace-nowrap text-center">
                <div class="text-sm font-medium text-gray-900">${formatDate(email.receivedDateTime)}</div>
                <div class="text-xs text-gray-500">${formatTime(email.receivedDateTime)}</div>
            </td>
            <td class="px-4 lg:px-6 py-4 whitespace-nowrap">
                <div class="flex items-center justify-center gap-1">
                    <a href="/email/view/${email.id}${apiKeyParam}" 
                       class="p-2 text-primary-600 hover:bg-primary-50 rounded-lg transition-all hover:scale-110 active:scale-95 view-email" 
                       title="Ver correo" data-id="${email.id}">
                        <i class="fas fa-eye text-sm"></i>
                    </a>
                    <button class="p-2 text-green-600 hover:bg-green-50 rounded-lg transition-all hover:scale-110 active:scale-95 ai-reply-btn"
                            data-id="${email.id}"
                            data-subject="${escapeHtml(email.subject)}"
                            data-from="${escapeHtml(email.from)}"
                            title="Respuesta IA">
                        <i class="fas fa-robot text-sm"></i>
                    </button>
                    <button class="p-2 text-blue-600 hover:bg-blue-50 rounded-lg transition-all hover:scale-110 active:scale-95 analyze-email-btn"
                            data-id="${email.id}"
                            data-subject="${escapeHtml(email.subject)}"
                            data-from="${escapeHtml(email.from)}"
                            title="Analizar correo">
                        <i class="fas fa-search text-sm"></i>
                    </button>
                    <button class="p-2 ${isUnread ? 'text-yellow-600 hover:bg-yellow-50' : 'text-blue-600 hover:bg-blue-50'} rounded-lg transition-all hover:scale-110 active:scale-95 mark-read-btn" 
                            data-id="${email.id}"
                            data-read="${isUnread ? 'false' : 'true'}" 
                            title="${isUnread ? 'Marcar como leído' : 'Marcar como no leído'}">
                        <i class="fas fa-${isUnread ? 'check-double' : 'envelope'} text-sm"></i>
                    </button>
                    <button class="p-2 text-red-600 hover:bg-red-50 rounded-lg transition-all hover:scale-110 active:scale-95 delete-email-btn"
                            data-id="${email.id}"
                            data-subject="${escapeHtml(email.subject)}"
                            title="Eliminar correo">
                        <i class="fas fa-trash-alt text-sm"></i>
                    </button>
                </div>
            </td>
        </tr>`;
}

// Scroll infinito eliminado - ahora se usa botón "Cargar más" on-demand

function showLoadMoreIndicator(show) {
    const indicator = document.getElementById('loadMoreIndicator');
    if (indicator) {
        if (show) {
            indicator.innerHTML = `
                <div class="flex items-center justify-center py-4">
                    <div class="animate-spin rounded-full h-8 w-8 border-b-2 border-primary-600"></div>
                    <span class="ml-3 text-gray-600">Cargando más correos...</span>
                </div>
            `;
        } else {
            if (hasMoreEmails) {
                indicator.innerHTML = `
                    <button onclick="loadMoreEmails()" class="px-6 py-3 bg-primary-600 text-white rounded-lg hover:bg-primary-700 transition-colors font-medium min-w-[200px] min-h-[44px]">
                        <i class="fas fa-arrow-down mr-2"></i>Cargar más correos (20)
                    </button>
                `;
            } else {
                indicator.innerHTML = `
                    <p class="text-gray-500 text-sm py-4">No hay más correos para cargar</p>
                `;
            }
        }
    }
}

function updatePaginationContainer(pagination) {
    const paginationContainer = document.getElementById('paginationContainer');
    if (!paginationContainer) return;
    
    if (!pagination || pagination.totalCount === 0) {
        paginationContainer.innerHTML = '';
        return;
    }
    
    const totalCount = pagination.totalCount || 0;
    const loadedCount = pagination.loadedCount || 0;
    
    let paginationHtml = `
        <div class="mt-6 bg-white rounded-lg shadow-md border border-gray-200 p-3 sm:p-4">
            <div class="flex flex-col gap-3 sm:gap-4">
                <!-- Información de paginación -->
                <div class="text-center sm:text-left text-xs sm:text-sm text-gray-600">
                    <span class="font-medium">Mostrando</span> 
                    <span class="font-semibold text-gray-900">${loadedCount}</span> 
                    <span class="font-medium">de</span> 
                    <span class="font-semibold text-gray-900">${totalCount}</span> 
                    <span class="font-medium">correos</span>`;
    
    if (loadedCount < totalCount) {
        paginationHtml += `
                    <span class="mx-2 text-gray-400 hidden sm:inline">|</span>
                    <span class="text-primary-600 font-semibold">${totalCount - loadedCount} más disponibles</span>`;
    }
    
    paginationHtml += `
                </div>`;
    
    paginationHtml += `
            </div>
        </div>`;
    
    paginationContainer.innerHTML = paginationHtml;
}

// Funciones auxiliares para formatear fecha y hora
function formatDate(dateString) {
    try {
        const date = new Date(dateString);
        return date.toLocaleDateString('es-ES', { 
            day: '2-digit', 
            month: '2-digit' 
        });
    } catch (error) {
        return '--/--';
    }
}

function formatTime(dateString) {
    try {
        const date = new Date(dateString);
        return date.toLocaleTimeString('es-ES', { 
            hour: '2-digit', 
            minute: '2-digit' 
        });
    } catch (error) {
        return '--:--';
    }
}

function updateStatsUI(stats) {
    const statsContainer = document.getElementById('emailStats');
    if (!statsContainer || !stats) return;
    
    const statElements = statsContainer.querySelectorAll('[class*="text-2xl"]');
    
    if (statElements.length >= 5) {
        if (statElements[0]) statElements[0].textContent = stats.total || 0;
        if (statElements[1]) statElements[1].textContent = stats.unread || 0;
        if (statElements[2]) statElements[2].textContent = stats.important || 0;
        if (statElements[3]) statElements[3].textContent = stats.withAttachments || 0;
        if (statElements[4]) statElements[4].textContent = stats.today || 0;
    }
}

function generatePaginationHTML(pagination) {
    if (!pagination || pagination.totalPages <= 1) return '';
    
    const startItem = ((pagination.currentPage - 1) * pagination.pageSize) + 1;
    const endItem = Math.min(pagination.currentPage * pagination.pageSize, pagination.totalCount);
    
    let paginationHtml = `
        <div class="mt-6 bg-white rounded-lg shadow-sm border border-gray-200 p-4">
            <div class="flex flex-col sm:flex-row items-center justify-between gap-4">
                <!-- Información de paginación -->
                <div class="text-sm text-gray-600">
                    <span class="font-medium">Mostrando</span> 
                    <span class="font-semibold text-gray-900">${startItem}-${endItem}</span> 
                    <span class="font-medium">de</span> 
                    <span class="font-semibold text-gray-900">${pagination.totalCount}</span> 
                    <span class="font-medium">correos</span>
                    <span class="mx-2 text-gray-400">|</span>
                    <span class="font-medium">Página</span> 
                    <span class="font-semibold text-primary-600">${pagination.currentPage}</span> 
                    <span class="font-medium">de</span> 
                    <span class="font-semibold text-primary-600">${pagination.totalPages}</span>
                </div>
                
                <!-- Controles de paginación -->
                <nav aria-label="Paginación de correos">
                    <ul class="flex items-center space-x-1">`;
    
    const startPage = Math.max(1, pagination.currentPage - 2);
    const endPage = Math.min(pagination.totalPages, pagination.currentPage + 2);
    
    // Primera página
    if (pagination.currentPage > 3) {
        paginationHtml += `
            <li>
                <a class="px-3 py-2 rounded-lg bg-white text-gray-700 hover:bg-gray-100 border border-gray-300 transition-colors change-page-btn" 
                   href="#" data-page="1" aria-label="Primera página" title="Primera página">
                    <i class="fas fa-angle-double-left"></i>
                </a>
            </li>`;
    }
    
    // Botón anterior
    paginationHtml += `
        <li>
            <a class="px-3 py-2 rounded-lg ${pagination.currentPage === 1 ? 'bg-gray-200 text-gray-400 cursor-not-allowed pointer-events-none' : 'bg-white text-gray-700 hover:bg-gray-100 border border-gray-300'} transition-colors change-page-btn" 
               href="#" data-page="${pagination.currentPage - 1}" aria-label="Anterior" title="Página anterior">
                <i class="fas fa-chevron-left"></i>
            </a>
        </li>`;
    
    // Puntos suspensivos y primera página si es necesario
    if (startPage > 1) {
        paginationHtml += `
            <li>
                <a class="px-4 py-2 rounded-lg bg-white text-gray-700 hover:bg-gray-100 border border-gray-300 transition-colors change-page-btn" 
                   href="#" data-page="1">1</a>
            </li>`;
        if (startPage > 2) {
            paginationHtml += `
                <li>
                    <span class="px-2 text-gray-400">...</span>
                </li>`;
        }
    }
    
    // Números de página
    for (let i = startPage; i <= endPage; i++) {
        paginationHtml += `
            <li>
                <a class="px-4 py-2 rounded-lg ${i === pagination.currentPage ? 'bg-primary-600 text-white font-semibold shadow-md' : 'bg-white text-gray-700 hover:bg-gray-100 border border-gray-300'} transition-colors change-page-btn" 
                   href="#" data-page="${i}">${i}</a>
            </li>`;
    }
    
    // Puntos suspensivos y última página si es necesario
    if (endPage < pagination.totalPages) {
        if (endPage < pagination.totalPages - 1) {
            paginationHtml += `
                <li>
                    <span class="px-2 text-gray-400">...</span>
                </li>`;
        }
        paginationHtml += `
            <li>
                <a class="px-4 py-2 rounded-lg bg-white text-gray-700 hover:bg-gray-100 border border-gray-300 transition-colors change-page-btn" 
                   href="#" data-page="${pagination.totalPages}">${pagination.totalPages}</a>
            </li>`;
    }
    
    // Botón siguiente
    paginationHtml += `
        <li>
            <a class="px-3 py-2 rounded-lg ${pagination.currentPage === pagination.totalPages ? 'bg-gray-200 text-gray-400 cursor-not-allowed pointer-events-none' : 'bg-white text-gray-700 hover:bg-gray-100 border border-gray-300'} transition-colors change-page-btn" 
               href="#" data-page="${pagination.currentPage + 1}" aria-label="Siguiente" title="Página siguiente">
                <i class="fas fa-chevron-right"></i>
            </a>
        </li>`;
    
    // Última página
    if (pagination.currentPage < pagination.totalPages - 2) {
        paginationHtml += `
            <li>
                <a class="px-3 py-2 rounded-lg bg-white text-gray-700 hover:bg-gray-100 border border-gray-300 transition-colors change-page-btn" 
                   href="#" data-page="${pagination.totalPages}" aria-label="Última página" title="Última página">
                    <i class="fas fa-angle-double-right"></i>
                </a>
            </li>`;
    }
    
    paginationHtml += `
                    </ul>
                </nav>
            </div>
        </div>`;
    
    return paginationHtml;
}

// Agregar event listeners a los botones de paginación dinámicos
document.addEventListener('click', function(e) {
    const pageBtn = e.target.closest('.change-page-btn');
    if (pageBtn) {
        e.preventDefault();
        e.stopPropagation();
        
        // Verificar si el botón está deshabilitado
        if (pageBtn.classList.contains('pointer-events-none') || pageBtn.classList.contains('cursor-not-allowed')) {
            return;
        }
        
        const page = parseInt(pageBtn.getAttribute('data-page'));
        if (page && page > 0) {
            changePage(page);
        }
    }
});

function showLoading(show) {
    const loadingIndicator = document.getElementById('loadingIndicator');
    const emailListContainer = document.getElementById('emailListContainer');
    
    if (loadingIndicator && emailListContainer) {
        if (show) {
            loadingIndicator.style.display = 'block';
            emailListContainer.style.opacity = '0.5';
        } else {
            loadingIndicator.style.display = 'none';
            emailListContainer.style.opacity = '1';
        }
    }
}

function updateUIState() {
    // Actualizar controles según el estado actual
    const searchInput = document.getElementById('searchInput');
    if (searchInput) {
        searchInput.value = currentSearch;
    }
    
    // Actualizar URL en navegador (sin recargar)
    updateBrowserURL();
}

function updateBrowserURL() {
    const params = new URLSearchParams();
    
    // Agregar API Key si existe
    const apiKey = getApiKey();
    if (apiKey) {
        params.append('apiKey', apiKey);
    }
    
    // Agregar parámetros de paginación
    if (currentPage > 1) {
        params.append('page', currentPage);
    }
    if (currentPageSize !== 20) {
        params.append('pageSize', currentPageSize);
    }
    
    // Agregar otros parámetros
    if (currentSearch) params.append('search', currentSearch);
    if (currentSort && currentSort !== 'date') params.append('sort', currentSort);
    if (currentFilter && currentFilter !== 'all') params.append('filter', currentFilter);
    
    const newUrl = `/email/inbox?${params.toString()}`;
    window.history.replaceState({}, '', newUrl);
}

function resetAIReplyModal() {
    // Limpiar el carrusel y datos
    const container = document.getElementById('aiReplyCarouselContainer');
    if (container) {
        container.innerHTML = '';
    }
    const loadingDiv = document.getElementById('aiReplyLoading');
    const contentDiv = document.getElementById('aiReplyContent');
    if (loadingDiv) loadingDiv.style.display = 'none';
    if (contentDiv) contentDiv.style.display = 'none';
    
    window.currentAIReplies = null;
    window.currentEmailData = null;
    currentEmailId = '';
}

async function checkAuthStatus() {
    try {
        const params = new URLSearchParams();
        addApiKeyToParams(params);
        
        const response = await fetch(`/email/auth/check?${params}`);
        const data = await response.json();
        
        if (!data.authenticated && !data.hasApiKey) {
            // Si no está autenticado y no tiene API key, mostrar advertencia
            if (!sessionStorage.getItem('authWarningShown')) {
                showNotification('Tu sesión expirará pronto. Considera guardar tu trabajo.', 'warning');
                sessionStorage.setItem('authWarningShown', 'true');
                setTimeout(() => sessionStorage.removeItem('authWarningShown'), 300000);
            }
        }
    } catch (error) {
        console.error('Error checking auth status:', error);
    }
}

// Funciones auxiliares
function getSelectedEmailIds() {
    const checkboxes = document.querySelectorAll('.email-checkbox:checked');
    return Array.from(checkboxes).map(cb => cb.value);
}

function viewEmail(emailId) {
    openEmailDetailModal(emailId);
}

function refreshInbox() {
    loadInbox();
    loadStats();
}

async function loadStats() {
    try {
        const params = new URLSearchParams();
        addApiKeyToParams(params);
        
        const response = await fetch(`/email/inbox/stats?${params}`);
        const data = await response.json();
        
        if (data.success) {
            updateStatsUI(data.stats);
        }
    } catch (error) {
        console.error('Error loading stats:', error);
    }
}
