// Rule Wizard - Formulario de 3 pasos
let currentStep = 1;
let ruleData = {
    triggers: [],
    conditions: [],
    actions: [],
    name: '',
    description: '',
    isActive: true
};

document.addEventListener('DOMContentLoaded', function() {
    initializeWizard();
    setupTriggerListeners();
    loadDraft();
});

function initializeWizard() {
    updateStepIndicator();
    setupAutoSave();
}

function setupTriggerListeners() {
    document.querySelectorAll('input[name="triggerType"]').forEach(radio => {
        radio.addEventListener('change', function() {
            showTriggerParams(this.value);
        });
    });
}

function showTriggerParams(triggerType) {
    const paramsContainer = document.getElementById('triggerParams');
    const paramsContent = document.getElementById('triggerParamsContent');
    
    if (!paramsContainer || !paramsContent) return;
    
    paramsContainer.classList.remove('hidden');
    
    let html = '';
    switch(triggerType) {
        case 'email_received':
            html = `
                <div class="space-y-3">
                    <label class="block text-sm font-medium text-gray-700">Filtrar por remitente (opcional)</label>
                    <input type="email" id="triggerSender" placeholder="email@ejemplo.com"
                           class="w-full px-4 py-2 border border-gray-300 rounded-lg">
                </div>
            `;
            break;
        case 'specific_time':
            html = `
                <div class="space-y-3">
                    <label class="block text-sm font-medium text-gray-700">Fecha y Hora</label>
                    <input type="datetime-local" id="triggerDateTime" required
                           class="w-full px-4 py-2 border border-gray-300 rounded-lg">
                </div>
            `;
            break;
        case 'daily':
            html = `
                <div class="space-y-3">
                    <label class="block text-sm font-medium text-gray-700">Hora</label>
                    <input type="time" id="triggerTime" required
                           class="w-full px-4 py-2 border border-gray-300 rounded-lg">
                </div>
            `;
            break;
        case 'weekly':
            html = `
                <div class="space-y-3">
                    <label class="block text-sm font-medium text-gray-700 mb-2">Días de la Semana</label>
                    <div class="flex flex-wrap gap-2">
                        ${['Lunes', 'Martes', 'Miércoles', 'Jueves', 'Viernes', 'Sábado', 'Domingo'].map((day, idx) => `
                            <label class="flex items-center px-3 py-2 border border-gray-300 rounded-lg cursor-pointer hover:bg-gray-50">
                                <input type="checkbox" name="triggerDays" value="${idx}" class="mr-2">
                                <span class="text-sm">${day}</span>
                            </label>
                        `).join('')}
                    </div>
                    <label class="block text-sm font-medium text-gray-700 mt-3">Hora</label>
                    <input type="time" id="triggerTime" required
                           class="w-full px-4 py-2 border border-gray-300 rounded-lg">
                </div>
            `;
            break;
    }
    
    paramsContent.innerHTML = html;
}

function nextStep() {
    if (!validateCurrentStep()) {
        return;
    }
    
    saveCurrentStepData();
    
    if (currentStep < 3) {
        document.getElementById(`step${currentStep}`).classList.add('hidden');
        currentStep++;
        document.getElementById(`step${currentStep}`).classList.remove('hidden');
        updateStepIndicator();
        updateNavigationButtons();
    }
}

function previousStep() {
    if (currentStep > 1) {
        document.getElementById(`step${currentStep}`).classList.add('hidden');
        currentStep--;
        document.getElementById(`step${currentStep}`).classList.remove('hidden');
        updateStepIndicator();
        updateNavigationButtons();
    }
}

function validateCurrentStep() {
    switch(currentStep) {
        case 1:
            const triggerType = document.querySelector('input[name="triggerType"]:checked');
            if (!triggerType) {
                alert('Por favor, selecciona un trigger');
                return false;
            }
            return true;
        case 2:
            if (ruleData.conditions.length === 0) {
                if (!confirm('No has agregado condiciones. ¿Deseas continuar sin condiciones?')) {
                    return false;
                }
            }
            return true;
        case 3:
            if (ruleData.actions.length === 0) {
                alert('Debes agregar al menos una acción');
                return false;
            }
            const ruleName = document.getElementById('ruleName').value;
            if (!ruleName.trim()) {
                alert('Por favor, ingresa un nombre para la regla');
                return false;
            }
            return true;
    }
    return true;
}

function saveCurrentStepData() {
    switch(currentStep) {
        case 1:
            const triggerType = document.querySelector('input[name="triggerType"]:checked')?.value;
            if (triggerType) {
                ruleData.triggers = [{
                    type: triggerType,
                    parameters: getTriggerParameters(triggerType)
                }];
            }
            break;
        case 2:
            // Las condiciones ya se guardan cuando se agregan
            break;
        case 3:
            ruleData.name = document.getElementById('ruleName').value;
            ruleData.description = document.getElementById('ruleDescription').value;
            ruleData.isActive = document.getElementById('ruleIsActive').checked;
            // Las acciones ya se guardan cuando se agregan
            break;
    }
    
    saveDraft();
}

function getTriggerParameters(triggerType) {
    const params = { type: triggerType };
    
    switch(triggerType) {
        case 'email_received':
            const sender = document.getElementById('triggerSender')?.value;
            if (sender) params.sender = sender;
            break;
        case 'specific_time':
            params.dateTime = document.getElementById('triggerDateTime')?.value;
            break;
        case 'daily':
            params.time = document.getElementById('triggerTime')?.value;
            break;
        case 'weekly':
            const days = Array.from(document.querySelectorAll('input[name="triggerDays"]:checked')).map(cb => cb.value);
            params.days = days;
            params.time = document.getElementById('triggerTime')?.value;
            break;
    }
    
    return params;
}

function addCondition() {
    const container = document.getElementById('conditionsContainer');
    if (!container) return;
    
    const conditionId = `condition_${Date.now()}`;
    const conditionHtml = `
        <div class="p-4 border border-gray-200 rounded-lg" data-condition-id="${conditionId}">
            <div class="flex items-start justify-between mb-3">
                <h4 class="font-semibold text-gray-900">Condición</h4>
                <button type="button" onclick="removeCondition('${conditionId}')" class="text-red-600 hover:text-red-700">
                    <i class="fas fa-times"></i>
                </button>
            </div>
            <div class="space-y-3">
                <div>
                    <label class="block text-sm font-medium text-gray-700 mb-1">Tipo</label>
                    <select class="condition-type w-full px-4 py-2 border border-gray-300 rounded-lg" onchange="updateConditionParams('${conditionId}')">
                        <option value="sender">Remitente</option>
                        <option value="subject">Asunto contiene</option>
                        <option value="body">Cuerpo contiene</option>
                        <option value="has_attachments">Tiene adjuntos</option>
                        <option value="importance">Importancia</option>
                    </select>
                </div>
                <div class="condition-params">
                    <label class="block text-sm font-medium text-gray-700 mb-1">Valor</label>
                    <input type="text" class="condition-value w-full px-4 py-2 border border-gray-300 rounded-lg" placeholder="Ingresa el valor">
                </div>
            </div>
        </div>
    `;
    
    container.insertAdjacentHTML('beforeend', conditionHtml);
    
    ruleData.conditions.push({
        id: conditionId,
        type: 'sender',
        value: ''
    });
    
    saveDraft();
}

function removeCondition(conditionId) {
    const element = document.querySelector(`[data-condition-id="${conditionId}"]`);
    if (element) {
        element.remove();
        ruleData.conditions = ruleData.conditions.filter(c => c.id !== conditionId);
        saveDraft();
    }
}

function updateConditionParams(conditionId) {
    const element = document.querySelector(`[data-condition-id="${conditionId}"]`);
    const type = element.querySelector('.condition-type').value;
    const paramsContainer = element.querySelector('.condition-params');
    
    let html = '';
    switch(type) {
        case 'sender':
            html = `
                <label class="block text-sm font-medium text-gray-700 mb-1">Email del Remitente</label>
                <input type="email" class="condition-value w-full px-4 py-2 border border-gray-300 rounded-lg" placeholder="email@ejemplo.com">
            `;
            break;
        case 'importance':
            html = `
                <label class="block text-sm font-medium text-gray-700 mb-1">Nivel de Importancia</label>
                <select class="condition-value w-full px-4 py-2 border border-gray-300 rounded-lg">
                    <option value="high">Alta</option>
                    <option value="normal">Normal</option>
                    <option value="low">Baja</option>
                </select>
            `;
            break;
        case 'has_attachments':
            html = `
                <label class="block text-sm font-medium text-gray-700 mb-1">Tiene Adjuntos</label>
                <select class="condition-value w-full px-4 py-2 border border-gray-300 rounded-lg">
                    <option value="true">Sí</option>
                    <option value="false">No</option>
                </select>
            `;
            break;
        default:
            html = `
                <label class="block text-sm font-medium text-gray-700 mb-1">Texto a Buscar</label>
                <input type="text" class="condition-value w-full px-4 py-2 border border-gray-300 rounded-lg" placeholder="Palabra clave">
            `;
    }
    
    paramsContainer.innerHTML = html;
    
    // Actualizar en ruleData
    const condition = ruleData.conditions.find(c => c.id === conditionId);
    if (condition) {
        condition.type = type;
    }
    saveDraft();
}

function addAction() {
    const container = document.getElementById('actionsContainer');
    if (!container) return;
    
    const actionId = `action_${Date.now()}`;
    const actionHtml = `
        <div class="p-4 border border-gray-200 rounded-lg" data-action-id="${actionId}">
            <div class="flex items-start justify-between mb-3">
                <h4 class="font-semibold text-gray-900">Acción</h4>
                <button type="button" onclick="removeAction('${actionId}')" class="text-red-600 hover:text-red-700">
                    <i class="fas fa-times"></i>
                </button>
            </div>
            <div class="space-y-3">
                <div>
                    <label class="block text-sm font-medium text-gray-700 mb-1">Tipo de Acción</label>
                    <select class="action-type w-full px-4 py-2 border border-gray-300 rounded-lg" onchange="updateActionParams('${actionId}')">
                        <option value="reply">Responder</option>
                        <option value="forward">Reenviar</option>
                        <option value="mark_read">Marcar como Leído</option>
                        <option value="mark_unread">Marcar como No Leído</option>
                        <option value="add_label">Agregar Etiqueta</option>
                        <option value="move_to_folder">Mover a Carpeta</option>
                        <option value="delete">Eliminar</option>
                    </select>
                </div>
                <div class="action-params">
                    <label class="block text-sm font-medium text-gray-700 mb-1">Parámetros</label>
                    <input type="text" class="action-value w-full px-4 py-2 border border-gray-300 rounded-lg" placeholder="Configuración de la acción">
                </div>
            </div>
        </div>
    `;
    
    container.insertAdjacentHTML('beforeend', actionHtml);
    
    ruleData.actions.push({
        id: actionId,
        type: 'reply',
        parameters: {}
    });
    
    saveDraft();
}

function removeAction(actionId) {
    const element = document.querySelector(`[data-action-id="${actionId}"]`);
    if (element) {
        element.remove();
        ruleData.actions = ruleData.actions.filter(a => a.id !== actionId);
        saveDraft();
    }
}

function updateActionParams(actionId) {
    const element = document.querySelector(`[data-action-id="${actionId}"]`);
    const type = element.querySelector('.action-type').value;
    const paramsContainer = element.querySelector('.action-params');
    
    let html = '';
    switch(type) {
        case 'reply':
            html = `
                <label class="block text-sm font-medium text-gray-700 mb-1">Contenido de la Respuesta</label>
                <textarea class="action-value w-full px-4 py-2 border border-gray-300 rounded-lg" rows="3" placeholder="Escribe la respuesta automática"></textarea>
            `;
            break;
        case 'forward':
            html = `
                <label class="block text-sm font-medium text-gray-700 mb-1">Email de Destino</label>
                <input type="email" class="action-value w-full px-4 py-2 border border-gray-300 rounded-lg" placeholder="destino@ejemplo.com">
            `;
            break;
        case 'add_label':
            html = `
                <label class="block text-sm font-medium text-gray-700 mb-1">Nombre de la Etiqueta</label>
                <input type="text" class="action-value w-full px-4 py-2 border border-gray-300 rounded-lg" placeholder="Etiqueta">
            `;
            break;
        case 'move_to_folder':
            html = `
                <label class="block text-sm font-medium text-gray-700 mb-1">Nombre de la Carpeta</label>
                <input type="text" class="action-value w-full px-4 py-2 border border-gray-300 rounded-lg" placeholder="Carpeta">
            `;
            break;
        default:
            html = `
                <p class="text-sm text-gray-600">Esta acción no requiere parámetros adicionales</p>
                <input type="hidden" class="action-value" value="">
            `;
    }
    
    paramsContainer.innerHTML = html;
    
    // Actualizar en ruleData
    const action = ruleData.actions.find(a => a.id === actionId);
    if (action) {
        action.type = type;
    }
    saveDraft();
}

function updateStepIndicator() {
    for (let i = 1; i <= 3; i++) {
        const indicator = document.getElementById(`step${i}-indicator`);
        const line = document.getElementById(`step${i}-line`);
        
        if (i < currentStep) {
            indicator.classList.remove('bg-gray-300', 'text-gray-600', 'bg-primary-600', 'text-white');
            indicator.classList.add('bg-green-500', 'text-white');
            indicator.innerHTML = '<i class="fas fa-check text-sm"></i>';
            if (line) line.classList.add('bg-green-500');
        } else if (i === currentStep) {
            indicator.classList.remove('bg-gray-300', 'text-gray-600', 'bg-green-500');
            indicator.classList.add('bg-primary-600', 'text-white');
            indicator.innerHTML = i;
            if (line) line.classList.remove('bg-green-500');
        } else {
            indicator.classList.remove('bg-primary-600', 'text-white', 'bg-green-500');
            indicator.classList.add('bg-gray-300', 'text-gray-600');
            indicator.innerHTML = i;
            if (line) line.classList.remove('bg-green-500');
        }
    }
}

function updateNavigationButtons() {
    const prevBtn = document.getElementById('prevBtn');
    const nextBtn = document.getElementById('nextBtn');
    const submitBtn = document.getElementById('submitBtn');
    
    if (prevBtn) {
        prevBtn.classList.toggle('hidden', currentStep === 1);
    }
    
    if (nextBtn) {
        nextBtn.classList.toggle('hidden', currentStep === 3);
    }
    
    if (submitBtn) {
        submitBtn.classList.toggle('hidden', currentStep !== 3);
    }
}

function setupAutoSave() {
    // Guardar draft cada 5 segundos
    setInterval(() => {
        saveCurrentStepData();
        saveDraft();
    }, 5000);
}

async function saveDraft() {
    try {
        await fetch('/automation/api/rules/draft', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json'
            },
            body: JSON.stringify({
                ruleId: null,
                ruleData: ruleData
            })
        });
    } catch (error) {
        console.error('Error guardando draft:', error);
    }
}

async function loadDraft() {
    try {
        const response = await fetch('/automation/api/rules/draft');
        const data = await response.json();
        
        if (data.success && data.draft) {
            ruleData = data.draft;
            // Restaurar el estado del formulario
            // Esto se puede mejorar para restaurar completamente el estado
        }
    } catch (error) {
        console.error('Error cargando draft:', error);
    }
}

// Submit form
document.getElementById('ruleWizardForm').addEventListener('submit', async function(e) {
    e.preventDefault();
    
    if (!validateCurrentStep()) {
        return;
    }
    
    saveCurrentStepData();
    
    // Construir request
    const request = {
        name: ruleData.name,
        description: ruleData.description,
        isActive: ruleData.isActive,
        triggers: ruleData.triggers.map(t => ({
            type: t.type,
            parameters: t.parameters
        })),
        conditions: ruleData.conditions.map(c => ({
            type: c.type,
            value: document.querySelector(`[data-condition-id="${c.id}"] .condition-value`)?.value || c.value
        })),
        actions: ruleData.actions.map(a => ({
            type: a.type,
            parameters: {
                value: document.querySelector(`[data-action-id="${a.id}"] .action-value`)?.value || ''
            }
        }))
    };
    
    try {
        const response = await fetch('/automation/api/rules', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json'
            },
            body: JSON.stringify(request)
        });
        
        const result = await response.json();
        
        if (result.success) {
            alert('Regla creada exitosamente');
            window.location.href = '/automation/rules';
        } else {
            alert('Error: ' + (result.error || 'Error desconocido'));
        }
    } catch (error) {
        console.error('Error creando regla:', error);
        alert('Error al crear la regla');
    }
});

