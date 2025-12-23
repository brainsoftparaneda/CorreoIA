// Funciones para la página de inicio

// Función para seleccionar proveedor de correo
function selectEmailProvider(provider) {
    // Actualizar visualmente las tarjetas
    document.querySelectorAll('.provider-card').forEach(card => {
        if (card.dataset.provider === provider) {
            card.classList.remove('border-gray-200');
            card.classList.add('border-primary-500', 'ring-2', 'ring-primary-200');
        } else {
            card.classList.remove('border-primary-500', 'ring-2', 'ring-primary-200');
            card.classList.add('border-gray-200');
        }
    });
    
    // Guardar en sesión
    fetch('/select-provider', {
        method: 'POST',
        headers: {
            'Content-Type': 'application/x-www-form-urlencoded',
        },
        body: `provider=${encodeURIComponent(provider)}`
    })
    .then(response => response.json())
    .then(data => {
        if (data.success) {
            // Actualizar el campo hidden del formulario
            const providerInput = document.getElementById('selectedProvider');
            if (providerInput) {
                providerInput.value = provider;
            }
            
            // Mostrar notificación
            if (typeof showNotification === 'function') {
                showNotification(`Proveedor seleccionado: ${provider === 'Outlook365' ? 'Outlook 365' : 'Gmail'}`, 'success');
            }
        }
    })
    .catch(error => {
        console.error('Error seleccionando proveedor:', error);
    });
}

// Funciones para gestionar API Key en localStorage
function saveApiKeyToStorage(apiKey) {
    if (apiKey && apiKey.trim() !== '') {
        localStorage.setItem('savedApiKey', apiKey);
        localStorage.setItem('apiKeySavedAt', new Date().toISOString());
    }
}

function getApiKeyFromStorage() {
    return localStorage.getItem('savedApiKey') || null;
}

function clearApiKeyFromStorage() {
    localStorage.removeItem('savedApiKey');
    localStorage.removeItem('apiKeySavedAt');
}

async function useDemoKey() {
    const demoKey = document.getElementById('demoApiKey')?.value || 'DEMO-12345-67890';
    
    try {
        let finalApiKey = demoKey;
        
        // Usar el nuevo sistema de sesiones
        if (typeof SessionManager !== 'undefined') {
            const result = await SessionManager.authenticateWithKey(demoKey);
            
            if (result.success) {
                finalApiKey = result.apiKey || demoKey;
                // Guardar la key en storage
                if (typeof saveApiKeyToStorage === 'function') {
                    saveApiKeyToStorage(finalApiKey);
                }
            } else {
                showNotification('Error activando clave demo: ' + (result.error || 'Error desconocido'), 'danger');
                return;
            }
        } else {
            // Fallback al método anterior si SessionManager no está disponible
            const response = await fetch('/api/purchase/use-demo-key', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                },
                body: JSON.stringify({ apiKey: demoKey })
            });
            
            const data = await response.json();
            
            if (data.success) {
                // Usar la key que retornó el servidor (puede ser diferente si la original estaba agotada)
                finalApiKey = data.apiKey || demoKey;
                if (typeof saveApiKeyToStorage === 'function') {
                    saveApiKeyToStorage(finalApiKey);
                }
            } else {
                showNotification('Error activando clave demo: ' + (data.error || 'Error desconocido'), 'danger');
                return;
            }
        }
        
        // Guardar la key en una variable global para usar después de seleccionar proveedor
        window.pendingApiKey = finalApiKey;
        
        // Mostrar modal para seleccionar proveedor
        showProviderSelectionModal();
        
    } catch (error) {
        console.error('Error activando demo key:', error);
        showNotification('Error de conexión. Por favor, intenta nuevamente.', 'danger');
    }
}

function showProviderSelectionModal() {
    const modal = document.getElementById('providerSelectionModal');
    if (modal) {
        modal.classList.remove('hidden');
        document.body.style.overflow = 'hidden'; // Prevenir scroll del body
    }
}

function closeProviderSelectionModal() {
    // No permitir cerrar el modal sin seleccionar un proveedor
    // Solo mostrar advertencia
    if (typeof showNotification === 'function') {
        showNotification('Debes seleccionar un proveedor de correo (Gmail o Outlook 365) para continuar.', 'warning');
    } else {
        alert('Debes seleccionar un proveedor de correo (Gmail o Outlook 365) para continuar.');
    }
}

async function selectProviderAndContinue(provider) {
    const apiKey = window.pendingApiKey;
    if (!apiKey) {
        showNotification('Error: No se encontró la clave demo. Por favor, intenta nuevamente.', 'danger');
        return;
    }
    
    // Guardar el proveedor seleccionado en el servidor y esperar confirmación
    try {
        const response = await fetch('/select-provider', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
            },
            credentials: 'include', // Importante: incluir cookies de sesión
            body: JSON.stringify({ provider: provider })
        });
        
        const data = await response.json();
        if (!data.success) {
            console.error('Error guardando proveedor:', data.error);
            showNotification('Error guardando proveedor: ' + (data.error || 'Error desconocido'), 'danger');
            return;
        }
        
        console.log('Proveedor guardado exitosamente:', provider);
    } catch (err) {
        console.error('Error guardando proveedor:', err);
        showNotification('Error de conexión al guardar proveedor. Por favor, intenta nuevamente.', 'danger');
        return;
    }
    
    // Cerrar modal
    closeProviderSelectionModal();
    
    // Mostrar notificación y redirigir con el proveedor en la URL para asegurar que se use
    showNotification('¡Clave demo activada! Redirigiendo a la bandeja de entrada...', 'success');
    
    // Incluir el proveedor en la URL para asegurar que se use correctamente
    setTimeout(() => {
        window.location.href = `/email/inbox?apiKey=${encodeURIComponent(apiKey)}&provider=${encodeURIComponent(provider)}`;
    }, 500);
}

// Exportar funciones globalmente
if (typeof window !== 'undefined') {
    window.showProviderSelectionModal = showProviderSelectionModal;
    window.closeProviderSelectionModal = closeProviderSelectionModal;
    window.selectProviderAndContinue = selectProviderAndContinue;
}

// Función global de notificaciones (si no existe)
if (typeof showNotification === 'undefined') {
    window.showNotification = function(message, type = 'info') {
        const colorMap = {
            'success': { bg: 'bg-green-50', border: 'border-green-400', text: 'text-green-700', icon: 'text-green-600', iconName: 'check-circle' },
            'warning': { bg: 'bg-yellow-50', border: 'border-yellow-400', text: 'text-yellow-700', icon: 'text-yellow-600', iconName: 'exclamation-triangle' },
            'danger': { bg: 'bg-red-50', border: 'border-red-400', text: 'text-red-700', icon: 'text-red-600', iconName: 'times-circle' },
            'info': { bg: 'bg-blue-50', border: 'border-blue-400', text: 'text-blue-700', icon: 'text-blue-600', iconName: 'info-circle' }
        };
        
        const colors = colorMap[type] || colorMap['info'];
        
        const alert = document.createElement('div');
        alert.className = `fixed top-5 right-5 z-50 max-w-md ${colors.bg} ${colors.border} border-l-4 p-4 rounded-r-lg shadow-lg`;
        
        alert.innerHTML = `
            <div class="flex items-center">
                <i class="fas fa-${colors.iconName} ${colors.icon} mr-3 text-lg"></i>
                <div class="flex-1 ${colors.text}">${message}</div>
                <button type="button" class="ml-4 ${colors.text} hover:opacity-75 transition-opacity close-notification-btn">
                    <i class="fas fa-times"></i>
                </button>
            </div>
        `;
        
        document.body.appendChild(alert);
        
        // Agregar event listener al botón de cerrar
        alert.querySelector('.close-notification-btn')?.addEventListener('click', () => {
            alert.remove();
        });
        
        setTimeout(() => {
            if (alert.parentNode) {
                alert.style.opacity = '0';
                alert.style.transition = 'opacity 0.3s';
                setTimeout(() => alert.remove(), 300);
            }
        }, 5000);
    };
}

    // Inicialización cuando el DOM esté listo
    document.addEventListener('DOMContentLoaded', function() {
        // Verificar si hay una API Key guardada en localStorage
        const savedApiKey = getApiKeyFromStorage();
        if (savedApiKey) {
            // Si hay una key guardada, prellenar el campo si existe
            const apiKeyInput = document.getElementById('apiKey');
            if (apiKeyInput && !apiKeyInput.value) {
                apiKeyInput.value = savedApiKey;
            }
            
            // Sincronizar con el servidor (guardar en sesión)
            fetch('/api/purchase/use-demo-key', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                }
            }).catch(err => console.log('No se pudo sincronizar con servidor:', err));
        }
        
        // Si hay error, mostrarlo
        const errorElement = document.querySelector('[data-error]');
        if (errorElement) {
            const error = errorElement.dataset.error;
            if (error && error.trim() !== '') {
                setTimeout(() => {
                    showNotification(error, 'danger');
                }, 500);
            }
        }
        
        // Si hay requireKey en la URL, mostrar mensaje destacado
        const urlParams = new URLSearchParams(window.location.search);
        if (urlParams.get('requireKey') === 'true') {
            setTimeout(() => {
                showNotification('Se requiere una API Key para acceder a la bandeja de entrada. Solicita una clave demo o adquiere una licencia.', 'warning');
            }, 500);
        }

        // Event listeners para selección de proveedor
        document.querySelectorAll('.provider-card').forEach(card => {
            card.addEventListener('click', function() {
                const provider = this.dataset.provider;
                if (provider && typeof selectEmailProvider === 'function') {
                    selectEmailProvider(provider);
                }
            });
        });

        // Marcar el proveedor seleccionado inicialmente
        const selectedProvider = document.getElementById('selectedProvider')?.value || 'Outlook365';
        if (selectedProvider) {
            const providerCard = document.querySelector(`[data-provider="${selectedProvider}"]`);
            if (providerCard) {
                providerCard.classList.remove('border-gray-200');
                providerCard.classList.add('border-primary-500', 'ring-2', 'ring-primary-200');
            }
        }

        // Smooth scroll para enlaces internos
        document.querySelectorAll('a[href^="#"]').forEach(anchor => {
            anchor.addEventListener('click', function (e) {
                e.preventDefault();
                const target = document.querySelector(this.getAttribute('href'));
                if (target) {
                    target.scrollIntoView({
                        behavior: 'smooth',
                        block: 'start'
                    });
                }
            });
        });

    // Formulario de prueba
    document.getElementById('trialForm')?.addEventListener('submit', function(e) {
        e.preventDefault();
        showNotification('¡Solicitud enviada! Te contactaremos en menos de 24 horas con tu clave de prueba.', 'success');
        // Cerrar modal usando la función helper
        if (typeof hideModal === 'function') {
            hideModal('trialModal');
        } else {
            const modal = document.getElementById('trialModal');
            if (modal) {
                modal.classList.add('hidden');
                modal.classList.remove('flex');
            }
        }
    });

    // Efecto parallax en hero (opcional, puede mantenerse)
    window.addEventListener('scroll', function() {
        const scrolled = window.pageYOffset;
        const visualCard = document.querySelector('.hero-visual > div');
        if (visualCard) {
            visualCard.style.transform = `perspective(1000px) rotateY(-2deg) translateY(${scrolled * 0.02}px)`;
        }
    });

    // Observador de intersección para animaciones
    const observerOptions = {
        threshold: 0.1,
        rootMargin: '0px 0px -50px 0px'
    };

    const observer = new IntersectionObserver((entries) => {
        entries.forEach(entry => {
            if (entry.isIntersecting) {
                entry.target.style.opacity = '1';
                entry.target.style.transform = 'translateY(0)';
            }
        });
    }, observerOptions);

    // Observar elementos para animaciones
    document.querySelectorAll('[class*="rounded-xl"]').forEach(el => {
        el.style.opacity = '0';
        el.style.transform = 'translateY(20px)';
        el.style.transition = 'opacity 0.6s ease, transform 0.6s ease';
        observer.observe(el);
    });

    // Botones de plan de precios
    document.querySelectorAll('[class*="pricing"] button').forEach(btn => {
        btn.addEventListener('click', function() {
            const planCard = this.closest('[class*="rounded-xl"]');
            const planTitle = planCard?.querySelector('h4')?.textContent || 'plan';
            showNotification(`¡Excelente elección! Redirigiendo a la compra del plan ${planTitle}...`, 'info');
            
            // Simular redirección
            setTimeout(() => {
                alert(`En una implementación real, esto redirigiría al checkout del plan ${planTitle}`);
            }, 1500);
        });
    });
});
