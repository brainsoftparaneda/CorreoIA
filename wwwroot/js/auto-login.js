// Auto-login al cargar la aplicación
// Busca tokens en múltiples fuentes y restaura la sesión automáticamente

(async function() {
    'use strict';
    
    // Esperar a que SessionManager esté disponible
    if (typeof SessionManager === 'undefined') {
        console.warn('SessionManager no está disponible, esperando...');
        // Esperar hasta que se cargue
        await new Promise(resolve => {
            const checkInterval = setInterval(() => {
                if (typeof SessionManager !== 'undefined') {
                    clearInterval(checkInterval);
                    resolve();
                }
            }, 100);
            
            // Timeout después de 5 segundos
            setTimeout(() => {
                clearInterval(checkInterval);
                resolve();
            }, 5000);
        });
    }
    
    // Intentar auto-login solo si estamos en la página de inicio o inbox
    const currentPath = window.location.pathname;
    const shouldAutoLogin = currentPath === '/' || 
                           currentPath === '/home' || 
                           currentPath === '/email/inbox' ||
                           currentPath.startsWith('/email/');
    
    if (!shouldAutoLogin) {
        return;
    }
    
    try {
        // Intentar auto-login
        const loginResult = await SessionManager.autoLogin();
        
        if (loginResult.success) {
            console.log('Auto-login exitoso');
            
            // NO redirigir automáticamente desde la página de inicio
            // El usuario debe hacer clic explícitamente para ir al inbox
            
            // Si estamos en inbox y tenemos API key, asegurar que esté en la URL
            if (currentPath.startsWith('/email/') && loginResult.apiKey) {
                const urlParams = new URLSearchParams(window.location.search);
                if (!urlParams.has('apiKey')) {
                    urlParams.set('apiKey', loginResult.apiKey);
                    const newUrl = `${currentPath}?${urlParams.toString()}`;
                    window.history.replaceState({}, '', newUrl);
                }
            }
        } else {
            console.log('Auto-login fallido, requiere autenticación');
            
            // NO redirigir si el usuario está autenticado con sesión HTTP (UserId en sesión)
            // El device_token es opcional para usuarios autenticados con sesión HTTP
            // Solo redirigir si realmente no hay autenticación (ni device_token ni sesión HTTP)
            const hasHttpSession = document.body.getAttribute('data-user-id') && 
                                  document.body.getAttribute('data-user-id') !== '';
            
            if (currentPath.startsWith('/email/') && loginResult.requiresAuth && !hasHttpSession) {
                console.log('No hay autenticación (ni device_token ni sesión HTTP), redirigiendo a inicio');
                window.location.href = '/';
            } else if (hasHttpSession) {
                console.log('Usuario autenticado con sesión HTTP, no redirigir');
            }
        }
    } catch (error) {
        console.error('Error en auto-login:', error);
        // Continuar normalmente, no bloquear la aplicación
    }
})();

