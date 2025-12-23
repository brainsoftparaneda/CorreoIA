// Servicio para gestionar API Keys guardadas
// Sincroniza localStorage con sesión del servidor

const ApiKeyStorage = {
    STORAGE_KEY: 'savedApiKey',
    TIMESTAMP_KEY: 'apiKeySavedAt',
    
    /**
     * Guarda la API Key en localStorage y sincroniza con el servidor
     */
    async save(apiKey) {
        if (!apiKey || apiKey.trim() === '') {
            return false;
        }
        
        // Guardar en localStorage
        localStorage.setItem(this.STORAGE_KEY, apiKey);
        localStorage.setItem(this.TIMESTAMP_KEY, new Date().toISOString());
        
        // Sincronizar con servidor (guardar en sesión)
        try {
            await fetch('/api/purchase/use-demo-key', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                },
                credentials: 'include' // Incluir cookies de sesión
            });
        } catch (error) {
            console.warn('No se pudo sincronizar API Key con servidor:', error);
            // Continuar aunque falle la sincronización
        }
        
        return true;
    },
    
    /**
     * Obtiene la API Key guardada
     */
    get() {
        return localStorage.getItem(this.STORAGE_KEY) || null;
    },
    
    /**
     * Elimina la API Key guardada
     */
    clear() {
        localStorage.removeItem(this.STORAGE_KEY);
        localStorage.removeItem(this.TIMESTAMP_KEY);
    },
    
    /**
     * Verifica si hay una API Key guardada
     */
    has() {
        return this.get() !== null;
    },
    
    /**
     * Redirige al inbox con la API Key guardada
     */
    redirectToInbox() {
        const apiKey = this.get();
        if (apiKey) {
            window.location.href = `/email/inbox?apiKey=${encodeURIComponent(apiKey)}`;
        } else {
            window.location.href = '/';
        }
    }
};

// Exportar para uso global
if (typeof window !== 'undefined') {
    window.ApiKeyStorage = ApiKeyStorage;
}
