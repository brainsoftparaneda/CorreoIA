// Funciones para gestión de múltiples cuentas de correo

// Variables globales para cuentas
let allAccounts = [];
let activeAccountId = null;

/**
 * Verifica si hay una cuenta pendiente de agregar después de la autenticación
 */
async function checkPendingAccount() {
    try {
        // Incluir API Key en la petición si está disponible
        let url = '/email/accounts/pending';
        const apiKey = localStorage.getItem('api_key') || 
                      (window.SessionManager ? window.SessionManager.getCurrentApiKey() : null) ||
                      new URLSearchParams(window.location.search).get('apiKey');
        
        if (apiKey) {
            url += (url.includes('?') ? '&' : '?') + `apiKey=${encodeURIComponent(apiKey)}`;
        }
        
        // Verificar si hay información de cuenta pendiente en el servidor
        const response = await fetch(url);
        const data = await response.json();
        
        if (data.success && data.hasPending && data.email && data.provider) {
            console.log('Cuenta pendiente detectada:', { email: data.email, provider: data.provider });
            
            // Llamar al endpoint AddAccount
            const success = await addAccountAfterAuth(data.provider, data.email);
            
            if (success) {
                console.log('Cuenta agregada exitosamente después de autenticación');
            } else {
                console.error('Error agregando cuenta después de autenticación');
            }
        }
    } catch (error) {
        console.error('Error verificando cuenta pendiente:', error);
    }
}

/**
 * Carga todas las cuentas configuradas desde el servidor
 */
async function loadAllAccounts() {
    try {
        const accountsList = document.getElementById('accountsList');
        if (accountsList) {
            accountsList.innerHTML = `
                <div class="p-6 text-center">
                    <i class="fas fa-spinner fa-spin text-primary-600 text-2xl mb-3"></i>
                    <p class="text-gray-500 text-sm">Cargando cuentas...</p>
                </div>
            `;
        }
        
        // Incluir API Key en la petición si está disponible
        let url = '/email/accounts/configured';
        const apiKey = localStorage.getItem('api_key') || 
                      (window.SessionManager ? window.SessionManager.getCurrentApiKey() : null) ||
                      new URLSearchParams(window.location.search).get('apiKey');
        
        if (apiKey) {
            url += (url.includes('?') ? '&' : '?') + `apiKey=${encodeURIComponent(apiKey)}`;
        }
        
        const response = await fetch(url);
        const data = await response.json();
        
        if (data.success && data.accounts) {
            allAccounts = data.accounts;
            activeAccountId = allAccounts.find(acc => acc.isActive)?.id || null;
            renderAllAccounts();
        } else {
            console.error('Error cargando cuentas:', data.error);
            allAccounts = [];
            renderAllAccounts();
        }
    } catch (error) {
        console.error('Error cargando cuentas:', error);
        allAccounts = [];
        renderAllAccounts();
    }
}

/**
 * Renderiza todas las cuentas en el dropdown
 */
function renderAllAccounts() {
    const accountsList = document.getElementById('accountsList');
    if (!accountsList) return;
    
    // Agrupar cuentas por proveedor
    const outlookAccounts = allAccounts.filter(acc => acc.provider === 'Outlook365');
    const gmailAccounts = allAccounts.filter(acc => acc.provider === 'Gmail');
    
    let html = '';
    
    // Si no hay cuentas, mostrar mensaje mejorado con instrucciones claras
    if (allAccounts.length === 0) {
        html = `
            <div class="p-8 text-center">
                <div class="w-20 h-20 mx-auto mb-4 rounded-full bg-gradient-to-br from-primary-100 to-primary-200 flex items-center justify-center">
                    <i class="fas fa-inbox text-3xl text-primary-600"></i>
                </div>
                <h4 class="text-gray-800 font-bold mb-2 text-lg">No hay cuentas autenticadas</h4>
                <p class="text-gray-600 text-sm mb-4">Para ver tus correos reales, necesitas autenticarte con tu proveedor de correo</p>
                <div class="bg-yellow-50 border border-yellow-200 rounded-lg p-3 mb-6 text-left">
                    <p class="text-xs text-yellow-800 font-semibold mb-1">
                        <i class="fas fa-info-circle mr-1"></i>Importante:
                    </p>
                    <p class="text-xs text-yellow-700">
                        Debes autenticarte con Outlook 365 o Gmail para agregar tu cuenta. Los datos de prueba solo se muestran cuando no hay cuentas autenticadas.
                    </p>
                </div>
                <button onclick="showAddAccountModal()" class="inline-flex items-center px-6 py-3 bg-gradient-to-r from-primary-600 to-primary-700 text-white rounded-xl hover:from-primary-700 hover:to-primary-800 transition-all shadow-lg hover:shadow-xl transform hover:scale-105 text-sm font-bold">
                    <i class="fas fa-plus-circle mr-2 text-lg"></i>Autenticar Primera Cuenta
                </button>
                <p class="text-xs text-gray-500 mt-4">Soporta Outlook 365 y Gmail</p>
            </div>
        `;
        accountsList.innerHTML = html;
        updateActiveAccountDisplay(null);
        return;
    }
    
    // Sección de Outlook 365
    if (outlookAccounts.length > 0) {
        html += `
            <div class="px-4 py-3 bg-white border-b border-gray-200 sticky top-0 z-10 shadow-sm">
                <div class="flex items-center justify-between">
                    <div class="flex items-center gap-2">
                        <div class="w-8 h-8 bg-gradient-to-br from-blue-500 to-blue-600 rounded-lg flex items-center justify-center text-white shadow-sm">
                            <i class="fab fa-microsoft text-sm"></i>
                        </div>
                        <div>
                            <span class="text-xs font-bold text-gray-900 block">Outlook 365</span>
                            <span class="text-xs text-gray-500">${outlookAccounts.length} ${outlookAccounts.length === 1 ? 'cuenta' : 'cuentas'}</span>
                        </div>
                    </div>
                    <button onclick="event.stopPropagation(); showAddAccountModal('Outlook365')" class="w-7 h-7 flex items-center justify-center text-primary-600 hover:text-primary-700 hover:bg-primary-50 rounded-lg transition-colors" title="Agregar cuenta Outlook">
                        <i class="fas fa-plus text-xs"></i>
                    </button>
                </div>
            </div>
        `;
        outlookAccounts.forEach(account => {
            html += renderAccountItem(account);
        });
    }
    
    // Sección de Gmail
    if (gmailAccounts.length > 0) {
        html += `
            <div class="px-4 py-3 bg-white border-b border-gray-200 ${outlookAccounts.length > 0 ? 'border-t-2 border-gray-300' : ''} sticky top-0 z-10 shadow-sm">
                <div class="flex items-center justify-between">
                    <div class="flex items-center gap-2">
                        <div class="w-8 h-8 bg-gradient-to-br from-red-500 to-red-600 rounded-lg flex items-center justify-center text-white shadow-sm">
                            <i class="fab fa-google text-sm"></i>
                        </div>
                        <div>
                            <span class="text-xs font-bold text-gray-900 block">Gmail</span>
                            <span class="text-xs text-gray-500">${gmailAccounts.length} ${gmailAccounts.length === 1 ? 'cuenta' : 'cuentas'}</span>
                        </div>
                    </div>
                    <button onclick="event.stopPropagation(); showAddAccountModal('Gmail')" class="w-7 h-7 flex items-center justify-center text-primary-600 hover:text-primary-700 hover:bg-primary-50 rounded-lg transition-colors" title="Agregar cuenta Gmail">
                        <i class="fas fa-plus text-xs"></i>
                    </button>
                </div>
            </div>
        `;
        gmailAccounts.forEach(account => {
            html += renderAccountItem(account);
        });
    }
    
    accountsList.innerHTML = html;
    
    // Actualizar contador de cuentas
    const accountsCount = document.getElementById('accountsCount');
    if (accountsCount) {
        accountsCount.textContent = allAccounts.length.toString();
    }
    
    // Actualizar el botón del selector con la cuenta activa
    const activeAccount = allAccounts.find(acc => acc.isActive || acc.id === activeAccountId);
    updateActiveAccountDisplay(activeAccount);
    
    // Mostrar/ocultar aviso de no hay cuentas autenticadas
    const noAccountsWarning = document.getElementById('noAccountsWarning');
    if (noAccountsWarning) {
        if (allAccounts.length === 0) {
            noAccountsWarning.classList.remove('hidden');
        } else {
            noAccountsWarning.classList.add('hidden');
        }
    }
}

/**
 * Renderiza un item de cuenta individual
 */
function renderAccountItem(account) {
    const isActive = account.isActive || account.id === activeAccountId;
    const lastUsed = account.lastUsedAt ? new Date(account.lastUsedAt).toLocaleDateString('es-ES', { 
        day: '2-digit', 
        month: 'short', 
        year: 'numeric' 
    }) : '';
    
    // Obtener iniciales del email para el avatar
    const emailParts = account.email.split('@');
    const initials = emailParts[0].substring(0, 2).toUpperCase();
    
    return `
        <div class="account-item group px-4 py-3 border-b border-gray-100 hover:bg-white transition-all cursor-pointer ${isActive ? 'bg-gradient-to-r from-primary-50 to-primary-100 border-l-4 border-primary-500 shadow-sm' : 'hover:shadow-sm'}" 
             data-account-id="${account.id}"
             onclick="activateAccount('${account.id}')">
            <div class="flex items-center justify-between gap-3">
                <div class="flex items-center gap-3 flex-1 min-w-0">
                    <!-- Avatar mejorado -->
                    <div class="relative flex-shrink-0">
                        <div class="w-12 h-12 ${account.color} rounded-xl flex items-center justify-center text-white shadow-md ${isActive ? 'ring-2 ring-primary-500 ring-offset-2' : ''} transition-transform group-hover:scale-110">
                            <i class="${account.icon} text-lg"></i>
                        </div>
                        ${isActive ? '<div class="absolute -top-1 -right-1 w-4 h-4 bg-green-500 rounded-full border-2 border-white"></div>' : ''}
                    </div>
                    
                    <!-- Información de la cuenta -->
                    <div class="flex-1 min-w-0">
                        <div class="flex items-center gap-2 mb-1">
                            <span class="font-semibold text-gray-900 text-sm truncate">${escapeHtml(account.displayName || account.email)}</span>
                            ${isActive ? '<span class="inline-flex items-center px-2 py-0.5 rounded-full text-xs font-bold bg-primary-600 text-white shadow-sm animate-pulse">ACTIVA</span>' : ''}
                        </div>
                        <div class="text-xs text-gray-600 truncate mb-1">${escapeHtml(account.email)}</div>
                        ${lastUsed ? `<div class="text-xs text-gray-400 flex items-center">
                            <i class="fas fa-clock mr-1 text-xs"></i>Último uso: ${lastUsed}
                        </div>` : ''}
                    </div>
                </div>
                
                <!-- Acciones -->
                <div class="flex items-center gap-2 flex-shrink-0">
                    ${isActive ? '<div class="w-2 h-2 bg-green-500 rounded-full animate-pulse"></div>' : ''}
                    <button onclick="event.stopPropagation(); deleteAccount('${account.id}', '${escapeHtml(account.email)}')" 
                            class="opacity-0 group-hover:opacity-100 text-red-500 hover:text-red-700 p-2 rounded-lg transition-all hover:bg-red-50 transform hover:scale-110" 
                            title="Eliminar cuenta">
                        <i class="fas fa-trash-alt text-sm"></i>
                    </button>
                </div>
            </div>
        </div>
    `;
}

/**
 * Actualiza la visualización de la cuenta activa en el botón del selector
 */
function updateActiveAccountDisplay(activeAccount) {
    const avatarEl = document.getElementById('activeAccountAvatar');
    const nameEl = document.getElementById('activeAccountName');
    const emailEl = document.getElementById('activeAccountEmail');
    
    if (!activeAccount) {
        if (avatarEl) {
            avatarEl.className = 'w-8 h-8 rounded-full bg-gradient-to-br from-gray-400 to-gray-500 flex items-center justify-center text-white text-xs font-semibold shadow-md transition-transform group-hover:scale-110';
            avatarEl.innerHTML = '<i class="fas fa-user text-xs"></i>';
        }
        if (nameEl) nameEl.textContent = 'Cuentas';
        if (emailEl) emailEl.textContent = '';
        return;
    }
    
    if (avatarEl) {
        avatarEl.className = `w-8 h-8 rounded-full ${activeAccount.color} flex items-center justify-center text-white text-xs font-semibold shadow-md transition-transform group-hover:scale-110`;
        avatarEl.innerHTML = `<i class="${activeAccount.icon} text-xs"></i>`;
    }
    
    if (nameEl) {
        const displayName = activeAccount.displayName || activeAccount.email.split('@')[0];
        nameEl.textContent = displayName.length > 15 ? displayName.substring(0, 15) + '...' : displayName;
    }
    
    if (emailEl) {
        emailEl.textContent = activeAccount.email;
    }
}

/**
 * Activa una cuenta específica
 */
async function activateAccount(accountId) {
    if (typeof isLoading !== 'undefined' && isLoading) return;
    
    try {
        if (typeof isLoading !== 'undefined') {
            isLoading = true;
        }
        
        const response = await fetch(`/email/accounts/${accountId}/activate`, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
            }
        });
        
        const data = await response.json();
        
        if (data.success) {
            // Actualizar cuenta activa localmente
            activeAccountId = accountId;
            
            // Cerrar el dropdown con animación
            const dropdown = document.getElementById('accountDropdown');
            if (dropdown) {
                dropdown.style.opacity = '0';
                dropdown.style.transform = 'translateY(-10px)';
                setTimeout(() => {
                    dropdown.classList.add('hidden');
                }, 200);
            }
            
            // Mostrar notificación de éxito
            if (typeof showNotification === 'function') {
                const account = allAccounts.find(acc => acc.id === accountId);
                showNotification(`✅ Cuenta activada: ${account?.email || 'Cuenta'}`, 'success');
            }
            
            // Recargar cuentas y actualizar la vista
            await loadAllAccounts();
            
            // Recargar la página para mostrar los emails de la nueva cuenta
            setTimeout(() => {
                window.location.reload();
            }, 500);
        } else {
            alert('Error al activar cuenta: ' + (data.error || 'Error desconocido'));
        }
    } catch (error) {
        console.error('Error activando cuenta:', error);
        alert('Error al activar cuenta. Por favor, intenta nuevamente.');
    } finally {
        if (typeof isLoading !== 'undefined') {
            isLoading = false;
        }
    }
}

/**
 * Elimina una cuenta
 */
async function deleteAccount(accountId, email) {
    if (!confirm(`¿Estás seguro de que deseas eliminar la cuenta ${email}?`)) {
        return;
    }
    
    try {
        const response = await fetch(`/email/accounts/${accountId}`, {
            method: 'DELETE',
            headers: {
                'Content-Type': 'application/json',
            }
        });
        
        const data = await response.json();
        
        if (data.success) {
            // Recargar cuentas
            await loadAllAccounts();
            
            // Si se eliminó la cuenta activa, recargar la página
            if (accountId === activeAccountId) {
                setTimeout(() => {
                    window.location.reload();
                }, 100);
            } else {
                if (typeof showNotification === 'function') {
                    showNotification('✅ Cuenta eliminada exitosamente', 'success');
                }
            }
        } else {
            alert('Error al eliminar cuenta: ' + (data.error || 'Error desconocido'));
        }
    } catch (error) {
        console.error('Error eliminando cuenta:', error);
        alert('Error al eliminar cuenta. Por favor, intenta nuevamente.');
    }
}

/**
 * Muestra el modal para agregar una nueva cuenta
 */
function showAddAccountModal(provider = null) {
    // Si se especifica un proveedor directamente, agregar la cuenta inmediatamente
    if (provider) {
        addAccountWithProvider(provider);
        return;
    }
    
    // Cerrar el dropdown de cuentas
    const dropdown = document.getElementById('accountDropdown');
    if (dropdown) {
        dropdown.classList.add('hidden');
    }
    
    // Mostrar el modal visual
    const modal = document.getElementById('addAccountModal');
    if (modal) {
        modal.classList.remove('hidden');
        // Animación de entrada
        modal.style.opacity = '0';
        setTimeout(() => {
            modal.style.transition = 'opacity 0.2s ease-out';
            modal.style.opacity = '1';
        }, 10);
    } else {
        // Fallback: redirigir directamente si no existe el modal
        window.location.href = '/auth/login';
    }
}

/**
 * Cierra el modal de agregar cuenta
 */
function closeAddAccountModal() {
    const modal = document.getElementById('addAccountModal');
    if (modal) {
        modal.style.transition = 'opacity 0.2s ease-out';
        modal.style.opacity = '0';
        setTimeout(() => {
            modal.classList.add('hidden');
        }, 200);
    }
}

/**
 * Agrega una cuenta con el proveedor especificado
 */
function addAccountWithProvider(provider) {
    // Cerrar el modal
    closeAddAccountModal();
    
    // Mostrar mensaje informativo
    if (typeof showNotification === 'function') {
        const providerName = provider === 'Gmail' ? 'Gmail' : 'Outlook 365';
        showNotification(`Redirigiendo a ${providerName} para autenticación...`, 'info');
    }
    
    // Guardar el proveedor en la sesión antes de redirigir
    // Esto asegura que el servidor sepa qué proveedor usar
    fetch('/email/accounts/switch', {
        method: 'POST',
        headers: {
            'Content-Type': 'application/json',
        },
        body: JSON.stringify({ provider: provider })
    }).then(() => {
        // Redirigir a autenticación con el proveedor específico
        const apiKey = window.inboxConfig?.apiKey || '';
        const returnUrl = `/email/inbox${apiKey ? `?apiKey=${encodeURIComponent(apiKey)}` : ''}`;
        window.location.href = `/auth/login?provider=${encodeURIComponent(provider)}&returnUrl=${encodeURIComponent(returnUrl)}`;
    }).catch(() => {
        // Si falla, intentar redirigir de todas formas
        const apiKey = window.inboxConfig?.apiKey || '';
        const returnUrl = `/email/inbox${apiKey ? `?apiKey=${encodeURIComponent(apiKey)}` : ''}`;
        window.location.href = `/auth/login?provider=${encodeURIComponent(provider)}&returnUrl=${encodeURIComponent(returnUrl)}`;
    });
}

/**
 * Agrega una cuenta después de la autenticación
 */
async function addAccountAfterAuth(provider, email, displayName = null) {
    try {
        const response = await fetch('/email/accounts/add', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
            },
            body: JSON.stringify({
                provider: provider,
                email: email,
                displayName: displayName
            })
        });
        
        const data = await response.json();
        
        if (data.success) {
            // Recargar cuentas
            await loadAllAccounts();
            
            // Activar la cuenta recién agregada
            if (data.account && data.account.id) {
                await activateAccount(data.account.id);
            }
            
            return true;
        } else {
            console.error('Error agregando cuenta:', data.error);
            return false;
        }
    } catch (error) {
        console.error('Error agregando cuenta:', error);
        return false;
    }
}

// Hacer las funciones disponibles globalmente
window.showAddAccountModal = showAddAccountModal;
window.closeAddAccountModal = closeAddAccountModal;
window.addAccountWithProvider = addAccountWithProvider;

// Inicializar cuando el DOM esté listo
document.addEventListener('DOMContentLoaded', function() {
    // Verificar si hay una cuenta pendiente de agregar después de la autenticación
    checkPendingAccount();
    
    // Cargar cuentas siempre (incluso en modo demo si hay cuentas guardadas)
    // Esto asegura que las cuentas autenticadas aparezcan en el selector
    loadAllAccounts();
    
    // Recargar cuentas después de un breve delay para asegurar que se actualicen
    // después de cualquier operación de autenticación
    setTimeout(() => {
        loadAllAccounts();
    }, 1000);
    
    // Recargar cuentas cuando la página se vuelve visible (después de redirección OAuth)
    document.addEventListener('visibilitychange', function() {
        if (!document.hidden) {
            setTimeout(() => {
                loadAllAccounts();
            }, 500);
        }
    });
    
    // Agregar animación al abrir el dropdown
    const accountSelectorBtn = document.getElementById('accountSelectorBtn');
    const accountDropdown = document.getElementById('accountDropdown');
    
    if (accountSelectorBtn && accountDropdown) {
        accountSelectorBtn.addEventListener('click', function() {
            if (accountDropdown.classList.contains('hidden')) {
                accountDropdown.style.opacity = '0';
                accountDropdown.style.transform = 'translateY(-10px)';
                accountDropdown.classList.remove('hidden');
                
                // Animar la aparición
                setTimeout(() => {
                    accountDropdown.style.transition = 'all 0.2s ease-out';
                    accountDropdown.style.opacity = '1';
                    accountDropdown.style.transform = 'translateY(0)';
                }, 10);
            }
        });
    }
    
    // Cerrar modal al presionar ESC
    document.addEventListener('keydown', function(e) {
        if (e.key === 'Escape') {
            const modal = document.getElementById('addAccountModal');
            if (modal && !modal.classList.contains('hidden')) {
                closeAddAccountModal();
            }
        }
    });
});
