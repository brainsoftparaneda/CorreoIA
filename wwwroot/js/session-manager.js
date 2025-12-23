// Gestor de sesiones con persistencia múltiple
// Implementa LocalStorage, Cookies, IndexedDB y Service Worker

const SessionManager = {
    STORAGE_KEYS: {
        DEVICE_TOKEN: 'device_token',
        API_KEY: 'api_key',
        SESSION_DATA: 'session_data'
    },
    
    COOKIE_NAME: 'device_token',
    COOKIE_EXPIRY_DAYS: 30,
    INDEXEDDB_NAME: 'EmailAIAssistantDB',
    INDEXEDDB_VERSION: 1,
    INDEXEDDB_STORE: 'auth',
    
    /**
     * Obtiene la huella digital del dispositivo
     */
    async getDeviceFingerprint() {
        try {
            const canvas = document.createElement('canvas');
            const ctx = canvas.getContext('2d');
            ctx.textBaseline = 'top';
            ctx.font = '14px Arial';
            ctx.fillText('Device fingerprint', 2, 2);
            
            const fingerprint = {
                userAgent: navigator.userAgent,
                language: navigator.language,
                platform: navigator.platform,
                screenResolution: `${screen.width}x${screen.height}`,
                timezone: Intl.DateTimeFormat().resolvedOptions().timeZone,
                canvasHash: canvas.toDataURL().substring(0, 100),
                hardwareConcurrency: navigator.hardwareConcurrency || 'unknown',
                deviceMemory: navigator.deviceMemory || 'unknown'
            };
            
            // Crear hash simple del fingerprint
            const fingerprintString = JSON.stringify(fingerprint);
            let hash = 0;
            for (let i = 0; i < fingerprintString.length; i++) {
                const char = fingerprintString.charCodeAt(i);
                hash = ((hash << 5) - hash) + char;
                hash = hash & hash; // Convertir a entero de 32 bits
            }
            
            return {
                hash: hash.toString(36),
                details: fingerprint
            };
        } catch (error) {
            console.warn('Error generando fingerprint:', error);
            return {
                hash: 'unknown',
                details: { userAgent: navigator.userAgent }
            };
        }
    },
    
    /**
     * Obtiene información del navegador
     */
    getBrowserInfo() {
        return {
            userAgent: navigator.userAgent,
            language: navigator.language,
            platform: navigator.platform,
            cookieEnabled: navigator.cookieEnabled,
            onLine: navigator.onLine,
            screenWidth: screen.width,
            screenHeight: screen.height,
            colorDepth: screen.colorDepth,
            pixelDepth: screen.pixelDepth,
            timestamp: new Date().toISOString()
        };
    },
    
    /**
     * Persiste el token en múltiples almacenamientos
     */
    async persistTokenLocally(deviceToken, apiKey = null) {
        try {
            // 1. LocalStorage (principal)
            localStorage.setItem(this.STORAGE_KEYS.DEVICE_TOKEN, deviceToken);
            if (apiKey) {
                localStorage.setItem(this.STORAGE_KEYS.API_KEY, apiKey);
            }
            
            // 2. Cookie de respaldo (30 días)
            const expiryDate = new Date();
            expiryDate.setTime(expiryDate.getTime() + (this.COOKIE_EXPIRY_DAYS * 24 * 60 * 60 * 1000));
            document.cookie = `${this.COOKIE_NAME}=${deviceToken}; expires=${expiryDate.toUTCString()}; path=/; SameSite=Lax`;
            
            // 3. IndexedDB (opcional, para mayor confiabilidad)
            // Usar try-catch para que si falla, continúe sin error
            try {
                await this.storeInIndexedDB(this.INDEXEDDB_STORE, { 
                    deviceToken: deviceToken,
                    apiKey: apiKey,
                    timestamp: new Date().toISOString()
                });
            } catch (error) {
                console.warn('Error guardando en IndexedDB (no crítico):', error);
            }
            
            // 4. SessionStorage (temporal para la sesión actual)
            sessionStorage.setItem('temp_device_token', deviceToken);
            
            console.log('Token persistido en múltiples almacenamientos');
            return true;
        } catch (error) {
            console.error('Error persistiendo token:', error);
            return false;
        }
    },
    
    /**
     * Almacena datos en IndexedDB
     */
    async storeInIndexedDB(storeName, data) {
        return new Promise((resolve) => {
            try {
                // Abrir base de datos con versión 1
                const request = indexedDB.open('EmailAIAssistantDB', 1);
                
                request.onerror = () => {
                    console.warn('Error abriendo IndexedDB:', request.error);
                    resolve(); // Continuar sin error, no es crítico
                };
                
                // Crear object store SOLO durante la actualización de esquema
                request.onupgradeneeded = (event) => {
                    const db = event.target.result;
                    // Crear object store solo si no existe
                    if (!db.objectStoreNames.contains(storeName)) {
                        db.createObjectStore(storeName);
                    }
                };
                
                // Una vez que la base de datos está abierta, usar el object store
                request.onsuccess = (event) => {
                    const db = event.target.result;
                    
                    // Verificar si el object store existe
                    if (!db.objectStoreNames.contains(storeName)) {
                        // Si no existe, cerrar y recrear con versión incrementada
                        db.close();
                        const upgradeRequest = indexedDB.open(this.INDEXEDDB_NAME, this.INDEXEDDB_VERSION + 1);
                        
                        upgradeRequest.onupgradeneeded = (e) => {
                            const upgradeDb = e.target.result;
                            if (!upgradeDb.objectStoreNames.contains(storeName)) {
                                upgradeDb.createObjectStore(storeName);
                            }
                        };
                        
                        upgradeRequest.onsuccess = (e) => {
                            const upgradeDb = e.target.result;
                            try {
                                const transaction = upgradeDb.transaction([storeName], 'readwrite');
                                const store = transaction.objectStore(storeName);
                                const putRequest = store.put(data, 'deviceToken');
                                putRequest.onsuccess = () => {
                                    upgradeDb.close();
                                    resolve();
                                };
                                putRequest.onerror = () => {
                                    console.warn('Error guardando en IndexedDB:', putRequest.error);
                                    upgradeDb.close();
                                    resolve(); // Continuar sin error
                                };
                            } catch (err) {
                                console.warn('Error en transacción IndexedDB:', err);
                                upgradeDb.close();
                                resolve();
                            }
                        };
                        
                        upgradeRequest.onerror = () => {
                            console.warn('Error actualizando IndexedDB:', upgradeRequest.error);
                            resolve(); // Continuar sin error
                        };
                    } else {
                        // Object store existe, usar normalmente
                        try {
                            const transaction = db.transaction([storeName], 'readwrite');
                            const store = transaction.objectStore(storeName);
                            const putRequest = store.put(data, 'deviceToken');
                            putRequest.onsuccess = () => resolve();
                            putRequest.onerror = () => {
                                console.warn('Error guardando en IndexedDB:', putRequest.error);
                                resolve(); // Continuar sin error
                            };
                        } catch (err) {
                            console.warn('Error en transacción IndexedDB:', err);
                            resolve();
                        }
                    }
                };
            } catch (error) {
                // IndexedDB no disponible, continuar sin error
                console.warn('IndexedDB no disponible:', error);
                resolve();
            }
        });
    },
    
    /**
     * Obtiene datos de IndexedDB
     */
    async getFromIndexedDB(storeName) {
        return new Promise((resolve) => {
            // Si IndexedDB no está disponible, retornar null
            if (!window.indexedDB) {
                resolve(null);
                return;
            }
            
            try {
                const request = indexedDB.open(this.INDEXEDDB_NAME, this.INDEXEDDB_VERSION);
                
                request.onerror = () => {
                    console.warn('Error abriendo IndexedDB:', request.error);
                    resolve(null);
                };
                
                // Crear object store solo durante la actualización de esquema
                request.onupgradeneeded = (event) => {
                    const db = event.target.result;
                    // Crear object store solo si no existe
                    if (!db.objectStoreNames.contains(storeName)) {
                        db.createObjectStore(storeName);
                    }
                };
                
                request.onsuccess = (event) => {
                    const db = event.target.result;
                    
                    // Si el object store no existe, no hay datos que leer
                    if (!db.objectStoreNames.contains(storeName)) {
                        resolve(null);
                        return;
                    }
                    
                    try {
                        const transaction = db.transaction([storeName], 'readonly');
                        const store = transaction.objectStore(storeName);
                        const getRequest = store.get('deviceToken');
                        
                        getRequest.onsuccess = () => {
                            resolve(getRequest.result?.deviceToken || null);
                        };
                        
                        getRequest.onerror = () => {
                            console.warn('Error leyendo de IndexedDB:', getRequest.error);
                            resolve(null);
                        };
                    } catch (err) {
                        console.warn('Error en transacción IndexedDB:', err);
                        resolve(null);
                    }
                };
            } catch (error) {
                console.warn('Error leyendo IndexedDB:', error);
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
        if (parts.length === 2) {
            return parts.pop().split(';').shift();
        }
        return null;
    },
    
    /**
     * Busca token en todas las fuentes disponibles
     */
    async findTokenInAllSources() {
        const tokenSources = [
            () => localStorage.getItem(this.STORAGE_KEYS.DEVICE_TOKEN),
            () => this.getCookie(this.COOKIE_NAME),
            () => this.getFromIndexedDB(this.INDEXEDDB_STORE),
            () => sessionStorage.getItem('temp_device_token')
        ];
        
        for (const source of tokenSources) {
            try {
                const token = await source();
                if (token && token.trim() !== '') {
                    return token;
                }
            } catch (error) {
                console.warn('Error leyendo fuente de token:', error);
            }
        }
        
        return null;
    },
    
    /**
     * Autentica con API Key y crea sesión
     */
    async authenticateWithKey(key) {
        try {
            // 1. Validar KEY
            const validationResponse = await fetch('/api/session/validate-key', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ key })
            });
            
            if (!validationResponse.ok) {
                const error = await validationResponse.json();
                return { success: false, error: error.error || 'Error validando KEY' };
            }
            
            // 2. Obtener huella digital del dispositivo
            const fingerprint = await this.getDeviceFingerprint();
            const browserInfo = this.getBrowserInfo();
            
            // 3. Buscar token existente
            const existingToken = await this.findTokenInAllSources();
            
            // 4. Crear o reutilizar sesión
            const sessionResponse = await fetch('/api/session/authenticate', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    key: key,
                    deviceToken: existingToken,
                    deviceFingerprint: fingerprint.hash,
                    browserInfo: JSON.stringify(browserInfo)
                })
            });
            
            if (!sessionResponse.ok) {
                const error = await sessionResponse.json();
                return { success: false, error: error.error || 'Error creando sesión' };
            }
            
            const sessionData = await sessionResponse.json();
            
            // 5. Persistir token localmente
            await this.persistTokenLocally(sessionData.deviceToken, key);
            
            return { 
                success: true, 
                deviceToken: sessionData.deviceToken,
                expiresAt: sessionData.expiresAt
            };
        } catch (error) {
            console.error('Error autenticando con KEY:', error);
            return { success: false, error: 'Error de conexión' };
        }
    },
    
    /**
     * Auto-login: busca token y restaura sesión
     */
    async autoLogin() {
        try {
            // Buscar token en todas las fuentes
            const deviceToken = await this.findTokenInAllSources();
            
            if (!deviceToken) {
                return { success: false, requiresAuth: true };
            }
            
            // Validar token con backend
            const validationResponse = await fetch('/api/session/validate', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ deviceToken })
            });
            
            if (!validationResponse.ok) {
                // Token inválido, limpiar almacenamientos
                await this.clearAllTokens();
                return { success: false, requiresAuth: true };
            }
            
            const validationData = await validationResponse.json();
            
            if (!validationData.success) {
                await this.clearAllTokens();
                return { success: false, requiresAuth: true };
            }
            
            // Restaurar sesión
            await this.persistTokenLocally(deviceToken, validationData.apiKey);
            
            return { 
                success: true, 
                apiKey: validationData.apiKey,
                expiresAt: validationData.expiresAt
            };
        } catch (error) {
            console.error('Error en auto-login:', error);
            return { success: false, requiresAuth: true };
        }
    },
    
    /**
     * Limpia todos los tokens almacenados
     */
    async clearAllTokens() {
        try {
            localStorage.removeItem(this.STORAGE_KEYS.DEVICE_TOKEN);
            localStorage.removeItem(this.STORAGE_KEYS.API_KEY);
            sessionStorage.removeItem('temp_device_token');
            
            // Eliminar cookie
            document.cookie = `${this.COOKIE_NAME}=; expires=Thu, 01 Jan 1970 00:00:00 UTC; path=/;`;
            
            // Limpiar IndexedDB
            try {
                const request = indexedDB.deleteDatabase('EmailAIAssistantDB');
                request.onsuccess = () => console.log('IndexedDB limpiado');
            } catch (error) {
                console.warn('Error limpiando IndexedDB:', error);
            }
        } catch (error) {
            console.error('Error limpiando tokens:', error);
        }
    },
    
    /**
     * Obtiene el token actual
     */
    async getCurrentToken() {
        return await this.findTokenInAllSources();
    },
    
    /**
     * Obtiene la API Key actual
     */
    getCurrentApiKey() {
        return localStorage.getItem(this.STORAGE_KEYS.API_KEY);
    }
};

// Exportar para uso global
if (typeof window !== 'undefined') {
    window.SessionManager = SessionManager;
}

