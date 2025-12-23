// Rule Editor Real-time - Persistencia en tiempo real con WebSocket
let ruleEditorHub = null;
let currentRuleId = null;
let autoSaveInterval = null;
let lastSavedState = null;

// Inicializar conexión SignalR para el editor de reglas
function initializeRuleEditorRealtime(ruleId = null) {
    currentRuleId = ruleId;
    
    ruleEditorHub = new signalR.HubConnectionBuilder()
        .withUrl("/ruleEditorHub", {
            transport: signalR.HttpTransportType.WebSockets | signalR.HttpTransportType.LongPolling,
            withCredentials: true
        })
        .withAutomaticReconnect({
            nextRetryDelayInMilliseconds: retryContext => {
                if (retryContext.previousRetryCount === 0) return 0;
                if (retryContext.previousRetryCount === 1) return 2000;
                if (retryContext.previousRetryCount === 2) return 10000;
                return 30000;
            }
        })
        .build();

    // Eventos del Hub
    ruleEditorHub.on("DraftUpdated", function(data) {
        // Si el draft fue actualizado por otro cliente, actualizar la UI
        if (data.updatedBy !== ruleEditorHub.connection.connectionId) {
            console.log('Draft actualizado por otro cliente:', data);
            loadDraftFromServer(data.ruleId, data.data);
        }
    });

    ruleEditorHub.on("Error", function(error) {
        console.error('Error en RuleEditorHub:', error);
        showNotification('Error en la conexión en tiempo real', 'error');
    });

    // Conectar con timeout
    const startPromise = ruleEditorHub.start();
    const timeoutPromise = new Promise((_, reject) => 
        setTimeout(() => reject(new Error('Timeout conectando a SignalR')), 10000)
    );
    
    Promise.race([startPromise, timeoutPromise])
        .then(function() {
            console.log('Conectado al RuleEditorHub');
            
            // Unirse al grupo de la regla si existe
            if (currentRuleId) {
                ruleEditorHub.invoke("JoinRuleGroup", currentRuleId)
                    .catch(err => console.warn('Error uniéndose al grupo (continuando sin grupo):', err));
            }
            
            // Iniciar auto-guardado
            if (typeof startAutoSave === 'function') {
                startAutoSave();
            }
        })
        .catch(function(err) {
            console.warn('Error conectando al RuleEditorHub (continuando sin tiempo real):', err.message || err);
            // La aplicación continuará funcionando sin conexión en tiempo real
        });

    // Manejo de reconexión
    ruleEditorHub.onreconnecting(function() {
        console.log('Reconectando al RuleEditorHub...');
    });

    ruleEditorHub.onreconnected(function() {
        console.log('Reconectado al RuleEditorHub');
        if (currentRuleId) {
            ruleEditorHub.invoke("JoinRuleGroup", currentRuleId)
                .catch(err => console.error('Error re-uniéndose al grupo:', err));
        }
    });

    ruleEditorHub.onclose(function() {
        console.log('Conexión cerrada con RuleEditorHub');
    });
}

// Guardar draft en tiempo real
function saveDraftRealtime(ruleData) {
    if (!ruleEditorHub || ruleEditorHub.state !== signalR.HubConnectionState.Connected) {
        console.warn('Hub no conectado, guardando localmente');
        saveDraftLocally(ruleData);
        return;
    }

    try {
        const ruleDataJson = JSON.stringify(ruleData);
        
        // Solo guardar si hay cambios
        if (ruleDataJson !== lastSavedState) {
            ruleEditorHub.invoke("SaveDraft", currentRuleId, ruleData)
                .then(() => {
                    lastSavedState = ruleDataJson;
                    updateSaveIndicator('saved');
                })
                .catch(err => {
                    console.error('Error guardando draft:', err);
                    saveDraftLocally(ruleData);
                    updateSaveIndicator('error');
                });
        }
    } catch (error) {
        console.error('Error serializando draft:', error);
        saveDraftLocally(ruleData);
    }
}

// Guardar draft localmente como fallback
function saveDraftLocally(ruleData) {
    try {
        const key = `rule_draft_${currentRuleId || 'new'}`;
        localStorage.setItem(key, JSON.stringify({
            data: ruleData,
            timestamp: new Date().toISOString()
        }));
    } catch (error) {
        console.error('Error guardando draft localmente:', error);
    }
}

// Cargar draft desde el servidor
function loadDraftFromServer(ruleId, data) {
    if (ruleId !== currentRuleId) {
        return; // No es la regla actual
    }

    // Confirmar con el usuario antes de sobrescribir cambios locales
    if (confirm('Hay una versión más reciente de esta regla. ¿Deseas cargarla?')) {
        // Cargar el draft en el editor
        if (window.loadRule && typeof window.loadRule === 'function') {
            window.loadRule(data);
        }
    }
}

// Iniciar auto-guardado cada 5 segundos
function startAutoSave() {
    if (autoSaveInterval) {
        clearInterval(autoSaveInterval);
    }

    autoSaveInterval = setInterval(() => {
        if (window.getRuleData && typeof window.getRuleData === 'function') {
            const ruleData = window.getRuleData();
            if (ruleData) {
                saveDraftRealtime(ruleData);
            }
        }
    }, 5000); // Guardar cada 5 segundos
}

// Detener auto-guardado
function stopAutoSave() {
    if (autoSaveInterval) {
        clearInterval(autoSaveInterval);
        autoSaveInterval = null;
    }
}

// Actualizar indicador de guardado
function updateSaveIndicator(status) {
    const indicator = document.getElementById('saveIndicator');
    if (!indicator) return;

    indicator.className = 'save-indicator';
    
    switch (status) {
        case 'saving':
            indicator.innerHTML = '<i class="fas fa-spinner fa-spin"></i> Guardando...';
            indicator.classList.add('text-blue-600');
            break;
        case 'saved':
            indicator.innerHTML = '<i class="fas fa-check"></i> Guardado';
            indicator.classList.add('text-green-600');
            setTimeout(() => {
                indicator.innerHTML = '';
                indicator.classList.remove('text-green-600');
            }, 2000);
            break;
        case 'error':
            indicator.innerHTML = '<i class="fas fa-exclamation-triangle"></i> Error al guardar';
            indicator.classList.add('text-red-600');
            break;
    }
}

// Inicializar cuando el DOM esté listo
document.addEventListener('DOMContentLoaded', function() {
    // Obtener ruleId de la URL o del atributo data
    const ruleId = document.body.getAttribute('data-rule-id') || 
                   new URLSearchParams(window.location.search).get('id') || 
                   null;
    
    initializeRuleEditorRealtime(ruleId);
    
    // Guardar antes de cerrar la página
    window.addEventListener('beforeunload', function() {
        if (window.getRuleData && typeof window.getRuleData === 'function') {
            const ruleData = window.getRuleData();
            if (ruleData) {
                // Guardar sincrónicamente antes de cerrar
                saveDraftLocally(ruleData);
            }
        }
    });
});

