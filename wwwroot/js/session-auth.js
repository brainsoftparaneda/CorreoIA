// Servicio de autenticación con sesiones persistentes
// Maneja múltiples almacenamientos locales y validación automática

const SessionAuth = {
    STORAGE_KEY: 'device_token',
    API_KEY_STORAGE_KEY: 'user_api_key',
    
    /**
     * Genera una huella digital del dispositivo
     */
    async getDeviceFingerprint() {
        try {
            const canvas = document.createElement('canvas');
            const ctx = canvas.getContext('2d');
            ctx.textBaseline = 'top';
            ctx.font = '14px Arial';
            ctx.fillText('Device fingerprint', 2, 2);
            
            const fingerprint = {
                screen: `${screen.width}x${screen.height}`,
                timezone: Intl.DateTimeFormat().resolvedOptions().timeZone,
                language: navigator.language,
                platform: navigator.platform,
                userAgent: navigator.userAgent.substring(0, 100),
                canvas: canvas.toDataURL().substring(0, 50)
            };
            
            // Crear hash simple del fingerprint
            const fingerprintString = JSON.stringify(fingerprint);
            let hash = 0;
            for (let i = 0; i < fingerprintString.length; i++) {
                const char = fingerprintString.charCodeAt(i);
                hash = ((hash << 5) - hash) + char;
                hash = hash & hash; // Convert to 32bit integer
            }
            
            return Math.abs(hash).toString(36);
        } catch (error) {
            console.warn('Error generando fingerprint:', error);
            return 'unknown';
        }
    },
    
    /**
     * Obtiene información del navegador
     */
    getBrowserInfo() {
        return JSON.stringify({
            userAgent: navigator.userAgent,
            language: navigator.language,
            platform: navigator.platform,
            screenWidth: screen.width,
            screenHeight: screen.height,
            timezone: Intl.DateTimeFormat().resolvedOptions().timeZone
        });
    },
    
    /**
     * Persiste el token en múltiples almacenamientos
     */
    persistTokenLocally(token) {
        try {
            // 1. LocalStorage (principal)
            localStorage.setItem(this.STORAGE_KEY, token);
            
            // 2. Cookie de respaldo (30 días)
            const expires = new Date(Date.now() + 30 * 24 * 60 * 60 * 1000).toUTCString();
            document.cookie = `${this.STORAGE_KEY}=${token}; expires=${expires}; path=/; SameSite=Lax`;
            
            // 3. SessionStorage (temporal)
            sessionStorage.setItem('temp_' + this.STORAGE_KEY, token);
            
            // 4. IndexedDB (opcional, para mayor confiabilidad)
            this.storeInIndexedDB('auth', { deviceToken: token }).catch(err => {
                console.warn('No se pudo guardar en IndexedDB:', err);
            });
        } catch (error) {
            console.error('Error persistiendo token:', error);
        }
    },
    
    /**
     * Almacena en IndexedDB
     */
    async storeInIndexedDB(dbName, data) {
        return new Promise((resolve, reject) => {
            const request = indexedDB.open(dbName, 1);
            
            request.onerror = () => reject(request.error);
            request.onsuccess = () => {
                const db = request.result;
                const transaction = db.transaction(['auth'], 'readwrite');
                const store = transaction.objectStore('auth');
                store.put(data, 'deviceToken');
                resolve();
            };
            
            request.onupgradeneeded = (event) => {
                const db = event.target.result;
                if (!db.objectStoreNames.contains('auth')) {
                    db.createObjectStore('auth');
                }
            };
        });
    },
    
    /**
     * Obtiene token de IndexedDB
     */
    async getFromIndexedDB(dbName) {
        return new Promise((resolve) => {
            try {
                const request = indexedDB.open(dbName, 1);
                request.onsuccess = () => {
                    const db = request.result;
                    if (!db.objectStoreNames.contains('auth')) {
                        resolve(null);
                        return;
                    }
                    const transaction = db.transaction(['auth'], 'readonly');
                    const store = transaction.objectStore('auth');
                    const getRequest = store.get('deviceToken');
                    getRequest.onsuccess = () => {
                        resolve(getRequest.result?.deviceToken || null);
                    };
                    getRequest.onerror = () => resolve(null);
                };
                request.onerror = () => resolve(null);
            } catch (error) {
                resolve(null);
            }
        });
    },
    
    /**
     * Obtiene cookie por nombre
     */
    getCookie(name) {
        const value = `; ${document.cookie}`;
        const parts = value.split(`; ${name}=`);
        if (parts.length === 2) return parts.pop().split(';').shift();
        return null;
    },
    
    /**
     * Intenta obtener token de múltiples fuentes
     */
    async getTokenFromAllSources() {
        // Intentar múltiples fuentes de token
        const tokenSources = [
            () => localStorage.getItem(this.STORAGE_KEY),
            () => this.getCookie(this.STORAGE_KEY),
            () => this.getFromIndexedDB('auth'),
            () => sessionStorage.getItem('temp_' + this.STORAGE_KEY)
        ];
        
        for (const source of tokenSources) {
            try {
                const token = await source();
                if (token) return token;
            } catch (error) {
                console.warn('Error obteniendo token de fuente:', error);
            }
        }
        
        return null;
    },
    
    /**
     * Autentica con una API Key
     */
    async authenticateWithKey(key) {
        try {
            // 1. Validar KEY y consumos disponibles
            const isValid = await this.validateKey(key);
            
            if (!isValid.success) {
                return isValid;
            }
            
            // 2. Obtener token existente si hay
            const existingToken = await this.getTokenFromAllSources();
            
            // 3. Obtener huella digital del dispositivo
            const fingerprint = await this.getDeviceFingerprint();
            
            // 4. Obtener información del navegador
            const browserInfo = this.getBrowserInfo();
            
            // 5. Guardar sesión en backend
            const response = await fetch('/api/session/authenticate', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                },
                credentials: 'include',
                body: JSON.stringify({
                    key: key,
                    deviceToken: existingToken,
                    deviceFingerprint: fingerprint,
                    browserInfo: browserInfo
                })
            });
            
            const data = await response.json();
            
            if (data.success) {
                // 6. Guardar token localmente (múltiples métodos)
                this.persistTokenLocally(data.deviceToken);
                
                // Guardar también la API key
                localStorage.setItem(this.API_KEY_STORAGE_KEY, key);
                
                return { success: true, deviceToken: data.deviceToken };
            } else {
                return { success: false, error: data.error, requiresPurchase: data.requiresPurchase };
            }
        } catch (error) {
            console.error('Error autenticando con KEY:', error);
            return { success: false, error: 'Error al autenticar' };
        }
    },
    
    /**
     * Valida una KEY
     */
    async validateKey(key) {
        try {
            // Aquí podrías hacer una llamada al backend para validar
            // Por ahora, validación básica
            if (!key || key.trim() === '') {
                return { success: false, error: 'API Key es requerida' };
            }
            
            return { success: true };
        } catch (error) {
            return { success: false, error: 'Error validando KEY' };
        }
    },
    
    /**
     * Auto-login al cargar la aplicación
     */
    async autoLogin() {
        try {
            // Intentar múltiples fuentes de token
            const deviceToken = await this.getTokenFromAllSources();
            
            if (deviceToken) {
                // Validar token con backend
                const isValid = await this.validateDeviceToken(deviceToken);
                
                if (isValid.success) {
                    // Restaurar sesión automáticamente
                    await this.restoreSession(deviceToken, isValid.apiKey);
                    return true;
                } else {
                    // Token inválido, limpiar almacenamientos
                    this.clearAllTokens();
                }
            }
            
            return false;
        } catch (error) {
            console.error('Error en auto-login:', error);
            return false;
        }
    },
    
    /**
     * Valida un device token
     */
    async validateDeviceToken(deviceToken) {
        try {
            const response = await fetch('/api/session/validate', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                },
                credentials: 'include',
                body: JSON.stringify({ deviceToken: deviceToken })
            });
            
            const data = await response.json();
            return data;
        } catch (error) {
            console.error('Error validando device token:', error);
            return { success: false, error: 'Error al validar token' };
        }
    },
    
    /**
     * Restaura la sesión
     */
    async restoreSession(deviceToken, apiKey) {
        try {
            // Guardar en localStorage para uso futuro
            localStorage.setItem(this.STORAGE_KEY, deviceToken);
            if (apiKey) {
                localStorage.setItem(this.API_KEY_STORAGE_KEY, apiKey);
            }
            
            // Sincronizar con servidor (guardar en sesión)
            if (apiKey && window.ApiKeyStorage) {
                await window.ApiKeyStorage.save(apiKey);
            }
            
            return true;
        } catch (error) {
            console.error('Error restaurando sesión:', error);
            return false;
        }
    },
    
    /**
     * Limpia todos los tokens almacenados
     */
    clearAllTokens() {
        localStorage.removeItem(this.STORAGE_KEY);
        localStorage.removeItem(this.API_KEY_STORAGE_KEY);
        sessionStorage.removeItem('temp_' + this.STORAGE_KEY);
        document.cookie = `${this.STORAGE_KEY}=; expires=Thu, 01 Jan 1970 00:00:00 UTC; path=/;`;
    },
    
    /**
     * Obtiene la API Key guardada
     */
    getSavedApiKey() {
        return localStorage.getItem(this.API_KEY_STORAGE_KEY);
    },
    
    /**
     * Obtiene el device token guardado
     */
    getSavedDeviceToken() {
        return localStorage.getItem(this.STORAGE_KEY);
    }
};

// Exportar para uso global
if (typeof window !== 'undefined') {
    window.SessionAuth = SessionAuth;
}

// Auto-login al cargar
if (typeof document !== 'undefined') {
    document.addEventListener('DOMContentLoaded', async function() {
        const hasSession = await SessionAuth.autoLogin();
        if (hasSession) {
            console.log('Sesión restaurada automáticamente');
        }
    });
}

