// Funciones para gestión de proveedores de correo y cuentas en el inbox

// Variables globales para proveedores y cuentas
let configuredAccounts = [];

/**
 * Carga las cuentas configuradas desde el servidor
 * @deprecated Usar loadAllAccounts() de inbox-accounts.js en su lugar
 */
async function loadConfiguredAccounts() {
    // Delegar a la función del nuevo sistema de cuentas
    if (typeof loadAllAccounts === 'function') {
        await loadAllAccounts();
    }
}

/**
 * Renderiza la lista de cuentas en el dropdown
 * @deprecated Usar renderAllAccounts() de inbox-accounts.js en su lugar
 */
function renderAccountsList() {
    // Delegar a la función del nuevo sistema de cuentas
    if (typeof renderAllAccounts === 'function') {
        renderAllAccounts();
    }
}

/**
 * Cambia de cuenta de correo
 * @param {string} accountId - ID de la cuenta a activar
 * @deprecated Usar activateAccount() de inbox-accounts.js en su lugar
 */
async function switchAccount(accountId) {
    // Delegar a la función del nuevo sistema de cuentas
    if (typeof activateAccount === 'function') {
        await activateAccount(accountId);
    }
}

/**
 * Cambia de proveedor de correo (Outlook 365 o Gmail)
 * @param {string} provider - Proveedor a cambiar (Gmail o Outlook365)
 * @returns {Promise<void>}
 */
async function switchProvider(provider) {
    if (typeof isLoading !== 'undefined' && isLoading) return;
    
    try {
        if (typeof isLoading !== 'undefined') {
            isLoading = true;
        }
        
        // Cerrar el dropdown
        const providerDropdown = document.getElementById('providerDropdown');
        if (providerDropdown) {
            providerDropdown.classList.add('hidden');
        }
        
        // Mostrar indicador de carga
        const providerBtn = document.getElementById('providerSelectorBtn');
        if (providerBtn) {
            providerBtn.innerHTML = '<i class="fas fa-spinner fa-spin"></i> <span class="hidden sm:inline">Cambiando...</span>';
            providerBtn.disabled = true;
        }
        
        // Cambiar proveedor en el servidor
        const response = await fetch('/select-provider', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/x-www-form-urlencoded',
            },
            body: `provider=${encodeURIComponent(provider)}`
        });
        
        const data = await response.json();
        
        console.log('Respuesta del servidor al cambiar proveedor:', data);
        
        if (data.success) {
            // Usar el proveedor que el servidor confirmó que guardó
            const confirmedProvider = data.provider || data.savedProvider || provider;
            
            // Calcular nombres e iconos del proveedor (definir antes de usarlos)
            const providerName = confirmedProvider === 'Gmail' ? 'Gmail' : 'Outlook 365';
            const providerIcon = confirmedProvider === 'Gmail' ? 'fab fa-google' : 'fab fa-microsoft';
            
            // Actualizar el botón del selector
            if (providerBtn) {
                providerBtn.innerHTML = `<i class="${providerIcon}"></i> <span class="hidden sm:inline">${providerName}</span> <i class="fas fa-chevron-down text-xs"></i>`;
                providerBtn.disabled = false;
            }
            
            // Actualizar la configuración global
            if (window.inboxConfig) {
                window.inboxConfig.provider = confirmedProvider;
            }
            
            // Recargar el inbox para mostrar los emails del nuevo proveedor
            // Si está en modo demo, solo actualizar la UI
            if (window.inboxConfig && window.inboxConfig.isDemoMode) {
                // En modo demo, solo cambiar el indicador visual
                if (typeof showNotification === 'function') {
                    showNotification(`Proveedor cambiado a ${providerName}`, 'success');
                } else {
                    alert(`Proveedor cambiado a ${providerName}`);
                }
                return Promise.resolve();
            } else {
                // En modo real, recargar para obtener los emails del nuevo proveedor
                // Agregar un pequeño delay para asegurar que la sesión se guarde
                return new Promise((resolve) => {
                    setTimeout(() => {
                        window.location.reload();
                        resolve();
                    }, 100);
                });
            }
        } else {
            console.error('Error al cambiar proveedor:', data.error);
            alert('Error al cambiar de proveedor: ' + (data.error || 'Error desconocido'));
            if (providerBtn) {
                // Restaurar el contenido original del botón
                const currentProvider = window.inboxConfig?.provider || 'Outlook365';
                const currentProviderName = currentProvider === 'Gmail' ? 'Gmail' : 'Outlook 365';
                const currentProviderIcon = currentProvider === 'Gmail' ? 'fab fa-google' : 'fab fa-microsoft';
                providerBtn.innerHTML = `<i class="${currentProviderIcon}"></i> <span class="hidden sm:inline">${currentProviderName}</span> <i class="fas fa-chevron-down text-xs"></i>`;
                providerBtn.disabled = false;
            }
            return Promise.reject(new Error(data.error || 'Error desconocido'));
        }
    } catch (error) {
        console.error('Error cambiando proveedor:', error);
        alert('Error al cambiar de proveedor. Por favor, intenta nuevamente.');
        const providerBtn = document.getElementById('providerSelectorBtn');
        if (providerBtn) {
            providerBtn.disabled = false;
        }
        return Promise.reject(error);
    } finally {
        if (typeof isLoading !== 'undefined') {
            isLoading = false;
        }
    }
}

/**
 * Maneja los clics fuera de los dropdowns para cerrarlos
 */
function setupDropdownCloseHandlers() {
    document.addEventListener('click', function(event) {
        // Cerrar dropdown de proveedor
        const providerContainer = document.getElementById('providerSelectorContainer');
        const providerDropdown = document.getElementById('providerDropdown');
        const providerButton = document.getElementById('providerSelectorBtn');
        
        if (providerContainer && providerDropdown && providerButton) {
            if (!providerContainer.contains(event.target) && !providerDropdown.contains(event.target)) {
                providerDropdown.classList.add('hidden');
            }
        }
        
        // Cerrar dropdown de cuentas con animación
        const container = document.getElementById('accountSelectorContainer');
        const dropdown = document.getElementById('accountDropdown');
        const button = document.getElementById('accountSelectorBtn');
        
        if (container && dropdown && button) {
            if (!container.contains(event.target)) {
                // Animar el cierre
                if (!dropdown.classList.contains('hidden')) {
                    dropdown.style.transition = 'all 0.2s ease-out';
                    dropdown.style.opacity = '0';
                    dropdown.style.transform = 'translateY(-10px)';
                    setTimeout(() => {
                        dropdown.classList.add('hidden');
                    }, 200);
                }
            }
        }
    });
}

/**
 * Inicializa los event listeners para los selectores de proveedor y cuentas
 */
function initializeProviderSelectors() {
    // Event listener para el botón de selector de proveedor (siempre disponible)
    const providerSelectorBtn = document.getElementById('providerSelectorBtn');
    if (providerSelectorBtn) {
        providerSelectorBtn.addEventListener('click', function(e) {
            e.stopPropagation();
            const dropdown = document.getElementById('providerDropdown');
            if (dropdown) {
                dropdown.classList.toggle('hidden');
            }
        });
    }
    
    // Event listener para el botón de selector de cuentas (solo si no es modo demo)
    if (window.inboxConfig && !window.inboxConfig.isDemoMode) {
        // Las cuentas se cargan automáticamente desde inbox-accounts.js
        
        const accountSelectorBtn = document.getElementById('accountSelectorBtn');
        if (accountSelectorBtn) {
            accountSelectorBtn.addEventListener('click', function(e) {
                e.stopPropagation();
                const dropdown = document.getElementById('accountDropdown');
                if (dropdown) {
                    const isHidden = dropdown.classList.contains('hidden');
                    
                    if (isHidden) {
                        // Abrir dropdown con animación
                        dropdown.style.opacity = '0';
                        dropdown.style.transform = 'translateY(-10px)';
                        dropdown.classList.remove('hidden');
                        
                        setTimeout(() => {
                            dropdown.style.transition = 'all 0.2s ease-out';
                            dropdown.style.opacity = '1';
                            dropdown.style.transform = 'translateY(0)';
                        }, 10);
                        
                        // Asegurar que las cuentas estén cargadas
                        if (typeof loadAllAccounts === 'function') {
                            loadAllAccounts();
                        }
                    } else {
                        // Cerrar dropdown con animación
                        dropdown.style.transition = 'all 0.2s ease-out';
                        dropdown.style.opacity = '0';
                        dropdown.style.transform = 'translateY(-10px)';
                        setTimeout(() => {
                            dropdown.classList.add('hidden');
                        }, 200);
                    }
                }
            });
        }
    }
}

// Inicializar cuando el DOM esté listo
document.addEventListener('DOMContentLoaded', function() {
    setupDropdownCloseHandlers();
    initializeProviderSelectors();
});
