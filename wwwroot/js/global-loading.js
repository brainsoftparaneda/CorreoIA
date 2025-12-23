/**
 * Global Loading Manager
 * Intercepta todas las peticiones fetch y muestra/oculta un loading profesional
 */

(function() {
    'use strict';

    // Configuración
    const config = {
        minShowTime: 300, // Tiempo mínimo que se muestra el loading (ms)
        delayBeforeShow: 150, // Delay antes de mostrar (evita parpadeos en peticiones rápidas)
        mode: 'full', // 'full' o 'minimal'
        excludeUrls: [
            '/email/inbox/load', // Carga de inbox (tiene su propio loading)
            '/chatbot/partial', // Carga del chatbot (tiene su propio loading)
            '/email/accounts/validate-and-refresh' // Validación automática de tokens
        ]
    };

    // Estado
    let activeRequests = 0;
    let showTimeout = null;
    let hideTimeout = null;
    let minShowTimeout = null;
    let loadingElement = null;
    let startTime = null;

    // Inicializar
    function init() {
        createLoadingElement();
        interceptFetch();
        interceptXHR();
    }

    // Crear elemento de loading
    function createLoadingElement() {
        if (document.getElementById('globalLoading')) {
            loadingElement = document.getElementById('globalLoading');
            return;
        }

        loadingElement = document.createElement('div');
        loadingElement.id = 'globalLoading';
        loadingElement.className = config.mode === 'minimal' ? 'minimal' : '';
        loadingElement.innerHTML = `
            <div class="loading-container">
                <div class="loading-spinner pulse"></div>
                <div>
                    <div class="loading-text">Procesando...</div>
                    <div class="loading-progress">
                        <div class="loading-progress-bar"></div>
                    </div>
                </div>
            </div>
        `;
        document.body.appendChild(loadingElement);
    }

    // Mostrar loading
    function showLoading() {
        if (activeRequests === 0) {
            startTime = Date.now();
            
            // Delay antes de mostrar (evita parpadeos)
            if (showTimeout) {
                clearTimeout(showTimeout);
            }
            
            showTimeout = setTimeout(() => {
                if (activeRequests > 0 && loadingElement) {
                    loadingElement.classList.add('show');
                }
            }, config.delayBeforeShow);
        }
    }

    // Ocultar loading
    function hideLoading() {
        if (activeRequests === 0) {
            const elapsed = Date.now() - (startTime || 0);
            const remaining = Math.max(0, config.minShowTime - elapsed);

            if (hideTimeout) {
                clearTimeout(hideTimeout);
            }

            hideTimeout = setTimeout(() => {
                if (activeRequests === 0 && loadingElement) {
                    loadingElement.classList.remove('show');
                    startTime = null;
                }
            }, remaining);
        }
    }

    // Verificar si la URL debe ser excluida
    function shouldExcludeUrl(url) {
        if (!url) return true;
        
        try {
            const urlObj = new URL(url, window.location.origin);
            const pathname = urlObj.pathname;
            
            return config.excludeUrls.some(excluded => pathname.includes(excluded));
        } catch (e) {
            // Si no es una URL válida, verificar directamente
            return config.excludeUrls.some(excluded => url.includes(excluded));
        }
    }

    // Interceptar fetch
    function interceptFetch() {
        const originalFetch = window.fetch;
        
        window.fetch = function(...args) {
            const url = typeof args[0] === 'string' ? args[0] : args[0]?.url || '';
            
            // Verificar si debe excluirse
            if (shouldExcludeUrl(url)) {
                return originalFetch.apply(this, args);
            }

            // Incrementar contador
            activeRequests++;
            showLoading();

            // Interceptar la promesa
            const fetchPromise = originalFetch.apply(this, args);

            // Manejar respuesta (éxito o error)
            fetchPromise
                .finally(() => {
                    activeRequests = Math.max(0, activeRequests - 1);
                    hideLoading();
                });

            return fetchPromise;
        };
    }

    // Interceptar XMLHttpRequest (para compatibilidad con código legacy)
    function interceptXHR() {
        const originalOpen = XMLHttpRequest.prototype.open;
        const originalSend = XMLHttpRequest.prototype.send;

        XMLHttpRequest.prototype.open = function(method, url, ...rest) {
            this._url = url;
            return originalOpen.apply(this, [method, url, ...rest]);
        };

        XMLHttpRequest.prototype.send = function(...args) {
            const url = this._url || '';

            // Verificar si debe excluirse
            if (shouldExcludeUrl(url)) {
                return originalSend.apply(this, args);
            }

            // Incrementar contador
            activeRequests++;
            showLoading();

            // Interceptar eventos
            const originalOnLoad = this.onload;
            const originalOnError = this.onerror;
            const originalOnLoadEnd = this.onloadend;

            this.onload = function(...args) {
                activeRequests = Math.max(0, activeRequests - 1);
                hideLoading();
                if (originalOnLoad) originalOnLoad.apply(this, args);
            };

            this.onerror = function(...args) {
                activeRequests = Math.max(0, activeRequests - 1);
                hideLoading();
                if (originalOnError) originalOnError.apply(this, args);
            };

            this.onloadend = function(...args) {
                activeRequests = Math.max(0, activeRequests - 1);
                hideLoading();
                if (originalOnLoadEnd) originalOnLoadEnd.apply(this, args);
            };

            return originalSend.apply(this, args);
        };
    }

    // API pública para control manual
    window.GlobalLoading = {
        show: function(text = 'Procesando...') {
            if (!loadingElement) createLoadingElement();
            const textElement = loadingElement.querySelector('.loading-text');
            if (textElement) textElement.textContent = text;
            activeRequests++;
            showLoading();
        },
        
        hide: function() {
            activeRequests = Math.max(0, activeRequests - 1);
            hideLoading();
        },
        
        setMode: function(mode) {
            config.mode = mode;
            if (loadingElement) {
                loadingElement.className = mode === 'minimal' ? 'minimal' : '';
            }
        },
        
        addExcludedUrl: function(url) {
            if (!config.excludeUrls.includes(url)) {
                config.excludeUrls.push(url);
            }
        },
        
        removeExcludedUrl: function(url) {
            const index = config.excludeUrls.indexOf(url);
            if (index > -1) {
                config.excludeUrls.splice(index, 1);
            }
        }
    };

    // Inicializar cuando el DOM esté listo
    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', init);
    } else {
        init();
    }
})();
