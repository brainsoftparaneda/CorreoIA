// Gestión de cuentas de email desde el header
let emailAccountsDropdownOpen = false;

// Hacer la función global
window.toggleEmailAccountsDropdown = function toggleEmailAccountsDropdown() {
    const dropdown = document.getElementById('emailAccountsDropdown');
    const button = document.getElementById('emailAccountsButton');
    if (dropdown && button) {
        const isHidden = dropdown.classList.contains('hidden') || dropdown.style.display === 'none';
        
        if (isHidden) {
            // Calcular posición del dropdown basado en la posición del botón
            const buttonRect = button.getBoundingClientRect();
            dropdown.style.top = `${buttonRect.bottom + window.scrollY + 8}px`;
            dropdown.style.right = `${window.innerWidth - buttonRect.right}px`;
            dropdown.style.zIndex = '999999';
            dropdown.style.backgroundColor = '#ffffff';
            dropdown.style.opacity = '1';
            dropdown.style.display = 'block';
            dropdown.classList.remove('hidden');
            emailAccountsDropdownOpen = true;
            loadEmailAccounts();
            
            // Cerrar al hacer clic fuera
            setTimeout(() => {
                document.addEventListener('click', closeEmailAccountsOnOutsideClick);
            }, 100);
        } else {
            dropdown.style.display = 'none';
            dropdown.classList.add('hidden');
            emailAccountsDropdownOpen = false;
            document.removeEventListener('click', closeEmailAccountsOnOutsideClick);
        }
    }
}

window.closeEmailAccountsOnOutsideClick = function closeEmailAccountsOnOutsideClick(event) {
    const container = document.getElementById('emailAccountsContainer');
    const dropdown = document.getElementById('emailAccountsDropdown');
    const button = document.getElementById('emailAccountsButton');
    
    if (dropdown && button) {
        // Verificar si el clic fue fuera del dropdown y del botón
        const clickedInsideDropdown = dropdown.contains(event.target);
        const clickedInsideButton = button.contains(event.target);
        
        if (!clickedInsideDropdown && !clickedInsideButton) {
            dropdown.style.display = 'none';
            dropdown.classList.add('hidden');
            emailAccountsDropdownOpen = false;
            document.removeEventListener('click', closeEmailAccountsOnOutsideClick);
        }
    }
}

window.loadEmailAccounts = async function loadEmailAccounts() {
    try {
        const response = await fetch('/email/accounts/configured', {
            method: 'GET',
            credentials: 'include',
            headers: {
                'Content-Type': 'application/json'
            }
        });
        
        if (!response.ok) {
            throw new Error('Error al cargar cuentas');
        }
        
        const data = await response.json();
        if (data.success && data.accounts) {
            renderEmailAccounts(data.accounts);
            updateEmailAccountsBadge(data.accounts.length);
        } else {
            renderEmailAccountsError('No se pudieron cargar las cuentas');
        }
    } catch (error) {
        console.error('Error cargando cuentas de email:', error);
        renderEmailAccountsError('Error al cargar las cuentas');
    }
}

window.renderEmailAccounts = function renderEmailAccounts(accounts) {
    const listContainer = document.getElementById('emailAccountsList');
    if (!listContainer) return;
    
    if (accounts.length === 0) {
        listContainer.innerHTML = `
            <div class="p-8 text-center text-gray-500">
                <i class="fas fa-envelope text-3xl mb-3 text-gray-300"></i>
                <p class="text-sm">No hay cuentas conectadas</p>
                <button onclick="showAddAccountModal()" 
                        class="mt-4 px-4 py-2 bg-primary-600 text-white rounded-lg hover:bg-primary-700 transition-colors text-sm">
                    <i class="fas fa-plus mr-2"></i>Agregar primera cuenta
                </button>
            </div>
        `;
        return;
    }
    
    listContainer.innerHTML = accounts.map(account => {
        const providerIcon = account.provider === 'Gmail' 
            ? '<i class="fab fa-google text-red-600"></i>' 
            : '<i class="fab fa-microsoft text-blue-600"></i>';
        const providerColor = account.provider === 'Gmail' 
            ? 'bg-red-100' 
            : 'bg-blue-100';
        const isActive = account.isActive ? 'border-primary-500 border-2' : 'border-gray-200';
        
        return `
            <div class="p-4 border-b border-gray-100 hover:bg-gray-50 transition-colors ${isActive}">
                <div class="flex items-center justify-between">
                    <div class="flex items-center flex-1">
                        <div class="w-10 h-10 ${providerColor} rounded-lg flex items-center justify-center mr-3">
                            ${providerIcon}
                        </div>
                        <div class="flex-1 min-w-0">
                            <p class="text-sm font-medium text-gray-900 truncate">${account.displayName || account.email}</p>
                            <p class="text-xs text-gray-500 truncate">${account.email}</p>
                            <p class="text-xs text-gray-400 mt-1">${account.providerName || account.provider}</p>
                        </div>
                    </div>
                    <div class="flex items-center space-x-2 ml-3">
                        ${account.isActive ? '<span class="px-2 py-1 bg-primary-100 text-primary-700 text-xs rounded-full">Activa</span>' : ''}
                        <button onclick="setActiveAccount('${account.id}')" 
                                class="p-1 text-gray-400 hover:text-gray-600 transition-colors"
                                title="${account.isActive ? 'Ya está activa' : 'Activar cuenta'}">
                            <i class="fas fa-check-circle ${account.isActive ? 'text-primary-600' : ''}"></i>
                        </button>
                    </div>
                </div>
            </div>
        `;
    }).join('');
}

window.renderEmailAccountsError = function renderEmailAccountsError(message) {
    const listContainer = document.getElementById('emailAccountsList');
    if (!listContainer) return;
    
    listContainer.innerHTML = `
        <div class="p-8 text-center text-gray-500">
            <i class="fas fa-exclamation-triangle text-2xl mb-2 text-yellow-500"></i>
            <p class="text-sm">${message}</p>
        </div>
    `;
}

window.updateEmailAccountsBadge = function updateEmailAccountsBadge(count) {
    const badge = document.getElementById('emailAccountsBadge');
    if (badge) {
        if (count > 0) {
            badge.textContent = count > 9 ? '9+' : count;
            badge.classList.remove('hidden');
        } else {
            badge.classList.add('hidden');
        }
    }
}

window.setActiveAccount = async function setActiveAccount(accountId) {
    try {
        const response = await fetch(`/email/accounts/${accountId}/activate`, {
            method: 'POST',
            credentials: 'include',
            headers: {
                'Content-Type': 'application/json'
            }
        });
        
        if (!response.ok) {
            throw new Error('Error al activar cuenta');
        }
        
        const data = await response.json();
        if (data.success) {
            // Recargar cuentas
            await loadEmailAccounts();
            
            // Mostrar notificación
            if (typeof showNotification === 'function') {
                showNotification('Cuenta activada correctamente', 'success');
            }
            
            // Si estamos en inbox, recargar emails
            if (window.location.pathname.includes('/email/inbox')) {
                if (typeof loadEmails === 'function') {
                    loadEmails();
                }
            }
        } else {
            throw new Error(data.error || 'Error al activar cuenta');
        }
    } catch (error) {
        console.error('Error activando cuenta:', error);
        if (typeof showNotification === 'function') {
            showNotification('Error al activar la cuenta', 'error');
        }
    }
}

window.showAddAccountModal = function showAddAccountModal() {
    // Cerrar dropdown
    const dropdown = document.getElementById('emailAccountsDropdown');
    if (dropdown) {
        dropdown.classList.add('hidden');
        emailAccountsDropdownOpen = false;
    }
    
    // Crear modal para seleccionar proveedor
    const existingModal = document.getElementById('addAccountModal');
    if (existingModal) {
        existingModal.classList.remove('hidden');
        return;
    }
    
    const modal = document.createElement('div');
    modal.id = 'addAccountModal';
    modal.className = 'fixed inset-0 flex items-center justify-center p-4';
    modal.style.cssText = 'z-index: 999998; background-color: rgba(0, 0, 0, 0.5) !important; opacity: 1 !important;';
    modal.onclick = function(e) {
        if (e.target === modal) {
            modal.classList.add('hidden');
        }
    };
    
    modal.innerHTML = `
        <div class="bg-white rounded-lg shadow-xl max-w-md w-full relative" style="z-index: 999999; background-color: #ffffff !important; opacity: 1 !important;">
            <div class="p-6 border-b border-gray-200">
                <div class="flex items-center justify-between">
                    <h3 class="text-lg font-semibold text-gray-900">Agregar Cuenta de Email</h3>
                    <button onclick="document.getElementById('addAccountModal').classList.add('hidden')" 
                            class="text-gray-400 hover:text-gray-600 transition-colors">
                        <i class="fas fa-times"></i>
                    </button>
                </div>
            </div>
            <div class="p-6">
                <p class="text-sm text-gray-600 mb-4">Selecciona el proveedor de email que deseas conectar:</p>
                <div class="space-y-3">
                    <button onclick="connectEmailProvider('Outlook365')" 
                            class="w-full p-4 border-2 border-gray-200 rounded-lg hover:border-blue-500 hover:shadow-md transition-all text-left group">
                        <div class="flex items-center">
                            <div class="w-12 h-12 bg-blue-100 rounded-lg flex items-center justify-center mr-4 group-hover:bg-blue-200 transition-colors">
                                <i class="fab fa-microsoft text-blue-600 text-2xl"></i>
                            </div>
                            <div>
                                <h4 class="font-bold text-gray-900">Outlook 365</h4>
                                <p class="text-sm text-gray-600">Microsoft Outlook</p>
                            </div>
                        </div>
                    </button>
                    
                    <button onclick="connectEmailProvider('Gmail')" 
                            class="w-full p-4 border-2 border-gray-200 rounded-lg hover:border-red-500 hover:shadow-md transition-all text-left group">
                        <div class="flex items-center">
                            <div class="w-12 h-12 bg-red-100 rounded-lg flex items-center justify-center mr-4 group-hover:bg-red-200 transition-colors">
                                <i class="fab fa-google text-red-600 text-2xl"></i>
                            </div>
                            <div>
                                <h4 class="font-bold text-gray-900">Gmail</h4>
                                <p class="text-sm text-gray-600">Google Mail</p>
                            </div>
                        </div>
                    </button>
                </div>
            </div>
        </div>
    `;
    
    document.body.appendChild(modal);
}

window.connectEmailProvider = async function connectEmailProvider(provider) {
    try {
        // Cerrar modal
        const modal = document.getElementById('addAccountModal');
        if (modal) {
            modal.classList.add('hidden');
        }
        
        // Mostrar loading
        if (typeof showNotification === 'function') {
            showNotification('Conectando con ' + provider + '...', 'info');
        }
        
        // Llamar al endpoint de conexión con returnUrl en el body
        const response = await fetch('/onboarding/connect-email', {
            method: 'POST',
            credentials: 'include',
            headers: {
                'Content-Type': 'application/json'
            },
            body: JSON.stringify({
                provider: provider,
                email: window.location.pathname // Usar el campo Email para pasar returnUrl (hack temporal)
            })
        });
        
        if (!response.ok) {
            throw new Error('Error al iniciar conexión');
        }
        
        const data = await response.json();
        if (data.success && data.redirect) {
            // Redirigir a OAuth
            window.location.href = data.redirect;
        } else {
            throw new Error(data.error || 'Error al iniciar conexión');
        }
    } catch (error) {
        console.error('Error conectando proveedor:', error);
        if (typeof showNotification === 'function') {
            showNotification('Error al conectar con ' + provider, 'error');
        }
    }
}

// Cargar cuentas al cargar la página
document.addEventListener('DOMContentLoaded', () => {
    // Cargar cuentas después de un pequeño delay para asegurar que el usuario esté autenticado
    setTimeout(() => {
        loadEmailAccounts();
    }, 1000);
});

