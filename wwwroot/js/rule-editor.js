// Rule Editor JavaScript
let triggerCounter = 0;
let conditionCounter = 0;
let actionCounter = 0;

// Tipos disponibles
const TRIGGER_TYPES = [
    { value: 'email_received', label: 'Email Recibido', icon: 'fa-inbox' },
    { value: 'email_read', label: 'Email Leído', icon: 'fa-envelope-open' },
    { value: 'time_based', label: 'Basado en Tiempo', icon: 'fa-clock' }
];

const CONDITION_FIELDS = [
    { value: 'from', label: 'De (Remitente)' },
    { value: 'to', label: 'Para (Destinatario)' },
    { value: 'subject', label: 'Asunto' },
    { value: 'body', label: 'Cuerpo del Email' },
    { value: 'has_attachments', label: 'Tiene Adjuntos' },
    { value: 'is_read', label: 'Está Leído' },
    { value: 'importance', label: 'Importancia' }
];

const CONDITION_OPERATORS = [
    { value: 'equals', label: 'Igual a' },
    { value: 'contains', label: 'Contiene' },
    { value: 'starts_with', label: 'Comienza con' },
    { value: 'ends_with', label: 'Termina con' },
    { value: 'not_equals', label: 'No es igual a' },
    { value: 'not_contains', label: 'No contiene' }
];

const ACTION_TYPES = [
    { value: 'reply', label: 'Responder', icon: 'fa-reply' },
    { value: 'forward', label: 'Reenviar', icon: 'fa-share' },
    { value: 'mark_as_read', label: 'Marcar como Leído', icon: 'fa-check' },
    { value: 'delete', label: 'Eliminar', icon: 'fa-trash' },
    { value: 'add_label', label: 'Agregar Etiqueta', icon: 'fa-tag' },
    { value: 'send_notification', label: 'Enviar Notificación', icon: 'fa-bell' }
];

document.addEventListener('DOMContentLoaded', function() {
    initializeEditor();
    
    // Inicializar Sortable para drag & drop
    if (typeof Sortable !== 'undefined') {
        new Sortable(document.getElementById('triggersContainer'), {
            animation: 150,
            handle: '.drag-handle'
        });
        new Sortable(document.getElementById('conditionsContainer'), {
            animation: 150,
            handle: '.drag-handle'
        });
        new Sortable(document.getElementById('actionsContainer'), {
            animation: 150,
            handle: '.drag-handle'
        });
    }

    // Cargar regla existente si existe
    if (window.ruleData) {
        loadRule(window.ruleData);
    }

    // Form submit handler
    document.getElementById('ruleForm').addEventListener('submit', function(e) {
        e.preventDefault();
        saveRule();
    });
});

function initializeEditor() {
    // Agregar trigger inicial si no hay datos
    if (!window.ruleData) {
        addTrigger();
    }
    // Agregar acción inicial si no hay datos
    if (!window.ruleData) {
        addAction();
    }
}

function loadRule(rule) {
    document.getElementById('ruleName').value = rule.name || '';
    document.getElementById('ruleDescription').value = rule.description || '';
    document.getElementById('rulePriority').value = rule.priority || 0;

    // Cargar triggers
    if (rule.triggers && rule.triggers.length > 0) {
        rule.triggers.forEach(trigger => {
            addTrigger(trigger);
        });
    } else {
        addTrigger();
    }

    // Cargar condiciones
    if (rule.conditions && rule.conditions.length > 0) {
        rule.conditions.forEach(condition => {
            addCondition(condition);
        });
    }

    // Cargar acciones
    if (rule.actions && rule.actions.length > 0) {
        rule.actions.forEach(action => {
            addAction(action);
        });
    } else {
        addAction();
    }
}

function addTrigger(triggerData = null) {
    const id = `trigger_${triggerCounter++}`;
    const container = document.getElementById('triggersContainer');
    
    const trigger = triggerData || { type: 'email_received', parameters: {}, order: triggerCounter };
    
    const triggerHtml = `
        <div class="trigger-item border border-gray-200 rounded-lg p-4 bg-gray-50" data-id="${id}">
            <div class="flex items-center gap-3">
                <div class="drag-handle cursor-move text-gray-400 hover:text-gray-600">
                    <i class="fas fa-grip-vertical"></i>
                </div>
                <select class="flex-1 px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-primary-500" 
                        onchange="updateTriggerType('${id}', this.value)">
                    ${TRIGGER_TYPES.map(t => 
                        `<option value="${t.value}" ${trigger.type === t.value ? 'selected' : ''}>${t.label}</option>`
                    ).join('')}
                </select>
                <button type="button" onclick="removeTrigger('${id}')" 
                        class="px-3 py-2 text-red-600 hover:bg-red-50 rounded-lg transition-colors">
                    <i class="fas fa-times"></i>
                </button>
            </div>
            <div id="${id}_params" class="mt-3">
                ${getTriggerParamsHtml(id, trigger)}
            </div>
        </div>
    `;
    
    container.insertAdjacentHTML('beforeend', triggerHtml);
    updateTriggerOrder();
}

function addCondition(conditionData = null) {
    const id = `condition_${conditionCounter++}`;
    const container = document.getElementById('conditionsContainer');
    
    const condition = conditionData || { 
        field: 'subject', 
        operator: 'contains', 
        value: '', 
        logicalOperator: 'AND',
        order: conditionCounter 
    };
    
    const conditionHtml = `
        <div class="condition-item border border-gray-200 rounded-lg p-4 bg-gray-50" data-id="${id}">
            <div class="flex items-center gap-3 flex-wrap">
                <div class="drag-handle cursor-move text-gray-400 hover:text-gray-600">
                    <i class="fas fa-grip-vertical"></i>
                </div>
                ${conditionCounter > 1 ? `
                <select class="px-3 py-2 border border-gray-300 rounded-lg text-sm" 
                        onchange="updateConditionOperator('${id}', this.value)">
                    <option value="AND" ${condition.logicalOperator === 'AND' ? 'selected' : ''}>Y</option>
                    <option value="OR" ${condition.logicalOperator === 'OR' ? 'selected' : ''}>O</option>
                </select>
                ` : ''}
                <select class="px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-primary-500" 
                        onchange="updateConditionField('${id}', this.value)">
                    ${CONDITION_FIELDS.map(f => 
                        `<option value="${f.value}" ${condition.field === f.value ? 'selected' : ''}>${f.label}</option>`
                    ).join('')}
                </select>
                <select class="px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-primary-500" 
                        onchange="updateConditionOperatorType('${id}', this.value)">
                    ${CONDITION_OPERATORS.map(op => 
                        `<option value="${op.value}" ${condition.operator === op.value ? 'selected' : ''}>${op.label}</option>`
                    ).join('')}
                </select>
                <input type="text" class="flex-1 px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-primary-500" 
                       placeholder="Valor" value="${condition.value || ''}"
                       onchange="updateConditionValue('${id}', this.value)" />
                <button type="button" onclick="removeCondition('${id}')" 
                        class="px-3 py-2 text-red-600 hover:bg-red-50 rounded-lg transition-colors">
                    <i class="fas fa-times"></i>
                </button>
            </div>
        </div>
    `;
    
    container.insertAdjacentHTML('beforeend', conditionHtml);
    updateConditionOrder();
}

function addAction(actionData = null) {
    const id = `action_${actionCounter++}`;
    const container = document.getElementById('actionsContainer');
    
    const action = actionData || { type: 'reply', parameters: {}, order: actionCounter };
    
    const actionHtml = `
        <div class="action-item border border-gray-200 rounded-lg p-4 bg-gray-50" data-id="${id}">
            <div class="flex items-center gap-3">
                <div class="drag-handle cursor-move text-gray-400 hover:text-gray-600">
                    <i class="fas fa-grip-vertical"></i>
                </div>
                <select class="flex-1 px-3 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-primary-500" 
                        onchange="updateActionType('${id}', this.value)">
                    ${ACTION_TYPES.map(a => 
                        `<option value="${a.value}" ${action.type === a.value ? 'selected' : ''}>${a.label}</option>`
                    ).join('')}
                </select>
                <button type="button" onclick="removeAction('${id}')" 
                        class="px-3 py-2 text-red-600 hover:bg-red-50 rounded-lg transition-colors">
                    <i class="fas fa-times"></i>
                </button>
            </div>
            <div id="${id}_params" class="mt-3">
                ${getActionParamsHtml(id, action)}
            </div>
        </div>
    `;
    
    container.insertAdjacentHTML('beforeend', actionHtml);
    updateActionOrder();
}

function getTriggerParamsHtml(id, trigger) {
    if (trigger.type === 'time_based') {
        return `
            <div class="grid grid-cols-2 gap-3">
                <input type="time" class="px-3 py-2 border border-gray-300 rounded-lg" 
                       placeholder="Hora" value="${trigger.parameters?.time || ''}" />
                <select class="px-3 py-2 border border-gray-300 rounded-lg">
                    <option>Diario</option>
                    <option>Semanal</option>
                    <option>Mensual</option>
                </select>
            </div>
        `;
    }
    return '<p class="text-sm text-gray-600">Este trigger se ejecutará cuando se cumpla la condición</p>';
}

function getActionParamsHtml(id, action) {
    if (action.type === 'reply') {
        return `
            <textarea class="w-full px-3 py-2 border border-gray-300 rounded-lg" 
                      rows="3" placeholder="Contenido de la respuesta..."
                      onchange="updateActionParam('${id}', 'content', this.value)">${action.parameters?.content || ''}</textarea>
        `;
    }
    if (action.type === 'forward') {
        return `
            <input type="email" class="w-full px-3 py-2 border border-gray-300 rounded-lg" 
                   placeholder="Email destino" 
                   value="${action.parameters?.to || ''}"
                   onchange="updateActionParam('${id}', 'to', this.value)" />
        `;
    }
    if (action.type === 'add_label') {
        return `
            <input type="text" class="w-full px-3 py-2 border border-gray-300 rounded-lg" 
                   placeholder="Nombre de la etiqueta"
                   value="${action.parameters?.label || ''}"
                   onchange="updateActionParam('${id}', 'label', this.value)" />
        `;
    }
    return '<p class="text-sm text-gray-600">Esta acción se ejecutará cuando se cumplan las condiciones</p>';
}

function updateTriggerType(id, type) {
    const paramsDiv = document.getElementById(`${id}_params`);
    const trigger = { type, parameters: {} };
    paramsDiv.innerHTML = getTriggerParamsHtml(id, trigger);
}

function updateConditionField(id, field) {
    // Actualizar operadores disponibles según el campo
    const item = document.querySelector(`[data-id="${id}"]`);
    const operatorSelect = item.querySelector('select:nth-of-type(2)');
    
    // Si es campo booleano, cambiar operadores
    if (field === 'has_attachments' || field === 'is_read') {
        operatorSelect.innerHTML = `
            <option value="equals">Es igual a</option>
            <option value="not_equals">No es igual a</option>
        `;
    } else {
        operatorSelect.innerHTML = CONDITION_OPERATORS.map(op => 
            `<option value="${op.value}">${op.label}</option>`
        ).join('');
    }
}

function updateConditionOperator(id, operator) {
    // Guardar operador lógico
}

function updateConditionOperatorType(id, operator) {
    // Guardar tipo de operador
}

function updateConditionValue(id, value) {
    // Guardar valor
}

function updateActionType(id, type) {
    const paramsDiv = document.getElementById(`${id}_params`);
    const action = { type, parameters: {} };
    paramsDiv.innerHTML = getActionParamsHtml(id, action);
}

function updateActionParam(id, key, value) {
    // Guardar parámetro de acción
}

function removeTrigger(id) {
    document.querySelector(`[data-id="${id}"]`).remove();
    updateTriggerOrder();
}

function removeCondition(id) {
    document.querySelector(`[data-id="${id}"]`).remove();
    updateConditionOrder();
}

function removeAction(id) {
    document.querySelector(`[data-id="${id}"]`).remove();
    updateActionOrder();
}

function updateTriggerOrder() {
    document.querySelectorAll('.trigger-item').forEach((item, index) => {
        // Actualizar orden si es necesario
    });
}

function updateConditionOrder() {
    document.querySelectorAll('.condition-item').forEach((item, index) => {
        if (index > 0) {
            const operatorSelect = item.querySelector('select');
            if (!operatorSelect || operatorSelect.options.length === 0) {
                // Agregar operador lógico si no existe
            }
        }
    });
}

function updateActionOrder() {
    // Actualizar orden de acciones
}

function validateRule() {
    const rule = buildRule();
    
    fetch('/automation/api/rules/validate', {
        method: 'POST',
        headers: {
            'Content-Type': 'application/json',
        },
        body: JSON.stringify(rule)
    })
    .then(response => response.json())
    .then(data => {
        if (data.isValid) {
            alert('✓ Regla válida' + (data.warnings.length > 0 ? '\n\nAdvertencias:\n' + data.warnings.join('\n') : ''));
        } else {
            alert('✗ Regla inválida:\n\n' + data.errors.join('\n'));
        }
    })
    .catch(error => {
        console.error('Error:', error);
        alert('Error al validar la regla');
    });
}

function buildRule() {
    const triggers = [];
    document.querySelectorAll('.trigger-item').forEach((item, index) => {
        const select = item.querySelector('select');
        triggers.push({
            type: select.value,
            parameters: {},
            order: index
        });
    });

    const conditions = [];
    document.querySelectorAll('.condition-item').forEach((item, index) => {
        const selects = item.querySelectorAll('select');
        const inputs = item.querySelectorAll('input[type="text"]');
        conditions.push({
            field: selects[0].value,
            operator: selects.length > 1 ? selects[selects.length - 2].value : 'contains',
            value: inputs[0]?.value || '',
            logicalOperator: selects.length > 1 && selects[0].value === 'AND' || selects[0].value === 'OR' ? selects[0].value : 'AND',
            order: index
        });
    });

    const actions = [];
    document.querySelectorAll('.action-item').forEach((item, index) => {
        const select = item.querySelector('select');
        const paramsDiv = document.getElementById(`${item.dataset.id}_params`);
        const params = {};
        
        // Extraer parámetros según el tipo
        if (select.value === 'reply') {
            const textarea = paramsDiv.querySelector('textarea');
            if (textarea) params.content = textarea.value;
        } else if (select.value === 'forward') {
            const input = paramsDiv.querySelector('input[type="email"]');
            if (input) params.to = input.value;
        } else if (select.value === 'add_label') {
            const input = paramsDiv.querySelector('input[type="text"]');
            if (input) params.label = input.value;
        }
        
        actions.push({
            type: select.value,
            parameters: params,
            order: index
        });
    });

    return {
        name: document.getElementById('ruleName').value,
        description: document.getElementById('ruleDescription').value,
        priority: parseInt(document.getElementById('rulePriority').value) || 0,
        isActive: true,
        triggers: triggers,
        conditions: conditions,
        actions: actions
    };
}

function saveRule() {
    const rule = buildRule();
    const ruleId = window.ruleData?.id;
    const url = ruleId 
        ? `/automation/api/rules/${ruleId}`
        : '/automation/api/rules';
    const method = ruleId ? 'PUT' : 'POST';

    fetch(url, {
        method: method,
        headers: {
            'Content-Type': 'application/json',
        },
        body: JSON.stringify(rule)
    })
    .then(response => response.json())
    .then(data => {
        if (data.success) {
            window.location.href = '/automation/rules';
        } else {
            alert('Error al guardar: ' + (data.error || 'Error desconocido'));
        }
    })
    .catch(error => {
        console.error('Error:', error);
        alert('Error al guardar la regla');
    });
}

