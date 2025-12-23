// Flowchart Editor JavaScript
let jsPlumbInstance = null;
let nodeCounter = 0;
let selectedNode = null;
let currentZoom = 1;
let panOffset = { x: 0, y: 0 };
let isPanning = false;
let panStart = { x: 0, y: 0 };
let undoStack = [];
let redoStack = [];
let maxUndoSteps = 50;

// Helper function para verificar que jsPlumbInstance esté disponible
function ensureJsPlumbInstance() {
    if (!jsPlumbInstance) {
        console.warn('jsPlumbInstance no está inicializado. Intentando reinicializar...');
        // Intentar reinicializar
        initializeEditor();
        if (!jsPlumbInstance) {
            console.error('No se pudo inicializar jsPlumbInstance');
            return false;
        }
    }
    return true;
}

// Configuración de nodos
const NODE_TYPES = {
    trigger: {
        color: '#3b82f6',
        icon: 'fa-bolt',
        label: 'Trigger'
    },
    condition: {
        color: '#a855f7',
        icon: 'fa-filter',
        label: 'Condición'
    },
    action: {
        color: '#10b981',
        icon: 'fa-cog',
        label: 'Acción'
    }
};

// Esperar a que jsPlumb esté disponible
function waitForJsPlumb(callback, maxAttempts = 50) {
    let attempts = 0;
    const checkInterval = setInterval(() => {
        attempts++;
        if (typeof jsPlumb !== 'undefined') {
            clearInterval(checkInterval);
            callback();
        } else if (attempts >= maxAttempts) {
            clearInterval(checkInterval);
            console.error('jsPlumb no se cargó después de múltiples intentos');
        }
    }, 100);
}

document.addEventListener('DOMContentLoaded', function() {
    waitForJsPlumb(function() {
        initializeEditor();
        setupDragAndDrop();
        setupPanAndZoom();
        setupEventListeners();
        
        // Cargar regla existente si existe
        if (window.ruleData) {
            loadRule(window.ruleData);
        }
    });
});

function initializeEditor() {
    // Verificar que jsPlumb esté cargado
    if (typeof jsPlumb === 'undefined') {
        console.error('jsPlumb no está cargado. Asegúrate de que el script se cargue antes de este archivo.');
        return;
    }
    
    // Inicializar jsPlumb - usar la API correcta según la versión
    const canvas = document.getElementById('flowchartCanvas');
    if (!canvas) {
        console.error('No se encontró el elemento flowchartCanvas');
        return;
    }
    
    // Para jsPlumb 2.15.6, usar jsPlumb.jsPlumb() o jsPlumb.getInstance()
    // La API newInstance no existe en esta versión
    try {
        // Intentar con jsPlumb.getInstance() primero (API estándar de 2.x)
        if (typeof jsPlumb.getInstance === 'function') {
            jsPlumbInstance = jsPlumb.getInstance({
                Container: canvas,
                Connector: ['Flowchart', { stub: [10, 15], gap: 5, cornerRadius: 5, alwaysRespectStubs: true }],
                PaintStyle: { stroke: '#2563eb', strokeWidth: 2 },
                EndpointStyle: { fill: '#2563eb', radius: 6 },
                HoverPaintStyle: { stroke: '#1d4ed8', strokeWidth: 3 },
                EndpointHoverStyle: { fill: '#1d4ed8' },
                ConnectionOverlays: [
                    ['Arrow', { location: 1, width: 10, length: 10 }]
                ]
            });
        } else if (typeof jsPlumb.jsPlumb === 'function') {
            // API alternativa
            jsPlumbInstance = jsPlumb.jsPlumb({
                Container: canvas,
                Connector: ['Flowchart', { stub: [10, 15], gap: 5, cornerRadius: 5, alwaysRespectStubs: true }],
                PaintStyle: { stroke: '#2563eb', strokeWidth: 2 },
                EndpointStyle: { fill: '#2563eb', radius: 6 },
                HoverPaintStyle: { stroke: '#1d4ed8', strokeWidth: 3 },
                EndpointHoverStyle: { fill: '#1d4ed8' },
                ConnectionOverlays: [
                    ['Arrow', { location: 1, width: 10, length: 10 }]
                ]
            });
        } else {
            // Fallback: usar la instancia por defecto
            jsPlumbInstance = jsPlumb;
            jsPlumbInstance.importDefaults({
                Connector: ['Flowchart', { stub: [10, 15], gap: 5, cornerRadius: 5, alwaysRespectStubs: true }],
                PaintStyle: { stroke: '#2563eb', strokeWidth: 2 },
                EndpointStyle: { fill: '#2563eb', radius: 6 },
                HoverPaintStyle: { stroke: '#1d4ed8', strokeWidth: 3 },
                EndpointHoverStyle: { fill: '#1d4ed8' },
                ConnectionOverlays: [
                    ['Arrow', { location: 1, width: 10, length: 10 }]
                ]
            });
        }
        
        console.log('jsPlumb inicializado correctamente');
    } catch (error) {
        console.error('Error inicializando jsPlumb:', error);
        return;
    }
    
    // Hacer el canvas droppable (canvas ya está declarado arriba)
    canvas.addEventListener('dragover', handleDragOver);
    canvas.addEventListener('drop', handleDrop);
    canvas.addEventListener('click', handleCanvasClick);
}

function setupDragAndDrop() {
    // Configurar drag desde la paleta
    document.querySelectorAll('.palette-item').forEach(item => {
        item.addEventListener('dragstart', handleDragStart);
    });
}

function handleDragStart(e) {
    e.dataTransfer.setData('application/json', JSON.stringify({
        type: e.target.closest('.palette-item').dataset.type,
        triggerType: e.target.closest('.palette-item').dataset.triggerType,
        actionType: e.target.closest('.palette-item').dataset.actionType
    }));
    e.target.closest('.palette-item').classList.add('dragging');
}

function handleDragOver(e) {
    e.preventDefault();
    e.dataTransfer.dropEffect = 'copy';
}

function handleDrop(e) {
    e.preventDefault();
    e.target.closest('.palette-item')?.classList.remove('dragging');
    
    const data = JSON.parse(e.dataTransfer.getData('application/json'));
    const canvas = document.getElementById('flowchartCanvas');
    const rect = canvas.getBoundingClientRect();
    
    const x = (e.clientX - rect.left - panOffset.x) / currentZoom;
    const y = (e.clientY - rect.top - panOffset.y) / currentZoom;
    
    createNode(data.type, x, y, data);
    saveState();
}

function createNode(type, x, y, data = {}) {
    const nodeId = `node_${nodeCounter++}`;
    const nodeType = NODE_TYPES[type];
    
    const node = document.createElement('div');
    node.id = nodeId;
    node.className = `flowchart-node ${type}`;
    node.style.left = `${x}px`;
    node.style.top = `${y}px`;
    node.dataset.nodeType = type;
    node.dataset.nodeId = nodeId;
    
    // Header
    const header = document.createElement('div');
    header.className = 'node-header';
    
    const title = document.createElement('div');
    title.className = 'node-title';
    title.innerHTML = `<i class="fas ${nodeType.icon} mr-2"></i>${getNodeLabel(type, data)}`;
    
    const deleteBtn = document.createElement('button');
    deleteBtn.className = 'text-gray-400 hover:text-red-600 transition-colors';
    deleteBtn.innerHTML = '<i class="fas fa-times text-xs"></i>';
    deleteBtn.onclick = (e) => {
        e.stopPropagation();
        deleteNode(nodeId);
    };
    
    header.appendChild(title);
    header.appendChild(deleteBtn);
    
    // Content
    const content = document.createElement('div');
    content.className = 'node-content text-xs text-gray-600 mt-2';
    content.textContent = getNodeDescription(type, data);
    
    // Connectors
    const sourceConnector = document.createElement('div');
    sourceConnector.className = 'node-connector source';
    sourceConnector.id = `${nodeId}_source`;
    
    const targetConnector = document.createElement('div');
    targetConnector.className = 'node-connector target';
    targetConnector.id = `${nodeId}_target`;
    
    node.appendChild(header);
    node.appendChild(content);
    node.appendChild(sourceConnector);
    node.appendChild(targetConnector);
    
    // Agregar al canvas
    document.getElementById('nodesContainer').appendChild(node);
    document.getElementById('emptyState').classList.add('hidden');
    
    // Hacer el nodo draggable
    makeNodeDraggable(node);
    
    // Configurar endpoints de jsPlumb
    setupNodeEndpoints(nodeId);
    
    // Click para seleccionar
    node.addEventListener('click', (e) => {
        e.stopPropagation();
        selectNode(nodeId);
    });
    
    // Guardar datos del nodo
    node.dataset.nodeData = JSON.stringify({
        type: type,
        ...data,
        x: x,
        y: y
    });
    
    return nodeId;
}

function getNodeLabel(type, data) {
    if (type === 'trigger' && data.triggerType) {
        const labels = {
            'email_received': 'Email Recibido',
            'email_read': 'Email Leído',
            'time_based': 'Basado en Tiempo'
        };
        return labels[data.triggerType] || 'Trigger';
    }
    if (type === 'action' && data.actionType) {
        const labels = {
            'reply': 'Responder',
            'forward': 'Reenviar',
            'mark_as_read': 'Marcar Leído',
            'delete': 'Eliminar',
            'add_label': 'Agregar Etiqueta',
            'send_notification': 'Notificación'
        };
        return labels[data.actionType] || 'Acción';
    }
    return NODE_TYPES[type].label;
}

function getNodeDescription(type, data) {
    if (type === 'trigger') {
        return 'Se ejecuta cuando se cumple esta condición';
    }
    if (type === 'condition') {
        return 'Filtra emails según criterios';
    }
    if (type === 'action') {
        return 'Acción a realizar';
    }
    return '';
}

function setupNodeEndpoints(nodeId) {
    const node = document.getElementById(nodeId);
    if (!node) return;
    
    if (!ensureJsPlumbInstance()) {
        return;
    }
    
    // Endpoint de salida (source)
    jsPlumbInstance.addEndpoint(nodeId, {
        anchor: 'Bottom',
        uuid: `${nodeId}_source_endpoint`,
        maxConnections: -1
    }, {
        endpoint: ['Dot', { radius: 6 }],
        paintStyle: { fill: '#2563eb' },
        hoverPaintStyle: { fill: '#1d4ed8' }
    });
    
    // Endpoint de entrada (target)
    jsPlumbInstance.addEndpoint(nodeId, {
        anchor: 'Top',
        uuid: `${nodeId}_target_endpoint`,
        maxConnections: -1
    }, {
        endpoint: ['Dot', { radius: 6 }],
        paintStyle: { fill: '#2563eb' },
        hoverPaintStyle: { fill: '#1d4ed8' },
        isTarget: true
    });
    
    // Hacer el nodo draggable con jsPlumb
    jsPlumbInstance.draggable(nodeId, {
        grid: [20, 20],
        containment: 'parent'
    });
}

function makeNodeDraggable(node) {
    let isDragging = false;
    let startX, startY, initialX, initialY;
    
    node.addEventListener('mousedown', (e) => {
        if (e.target.closest('button')) return;
        
        isDragging = true;
        startX = e.clientX;
        startY = e.clientY;
        initialX = parseInt(node.style.left) || 0;
        initialY = parseInt(node.style.top) || 0;
        
        node.style.cursor = 'grabbing';
    });
    
    document.addEventListener('mousemove', (e) => {
        if (!isDragging) return;
        
        const dx = (e.clientX - startX) / currentZoom;
        const dy = (e.clientY - startY) / currentZoom;
        
        node.style.left = `${initialX + dx}px`;
        node.style.top = `${initialY + dy}px`;
        
        // Actualizar conexiones de jsPlumb
        if (jsPlumbInstance) {
            jsPlumbInstance.repaintEverything();
        }
    });
    
    document.addEventListener('mouseup', () => {
        if (isDragging) {
            isDragging = false;
            node.style.cursor = 'move';
            saveState();
        }
    });
}

function selectNode(nodeId) {
    // Deseleccionar nodo anterior
    if (selectedNode) {
        document.getElementById(selectedNode)?.classList.remove('selected');
    }
    
    // Seleccionar nuevo nodo
    selectedNode = nodeId;
    const node = document.getElementById(nodeId);
    if (node) {
        node.classList.add('selected');
        showConfigPanel(node);
    }
}

function showConfigPanel(node) {
    const panel = document.getElementById('configPanel');
    const nodeConfigSection = document.getElementById('nodeConfigSection');
    const nodeConfigContent = document.getElementById('nodeConfigContent');
    
    panel.classList.remove('hidden');
    
    const nodeData = JSON.parse(node.dataset.nodeData || '{}');
    const nodeType = node.dataset.nodeType;
    
    // Generar configuración según el tipo de nodo
    let configHtml = '';
    
    if (nodeType === 'trigger') {
        configHtml = getTriggerConfigHtml(nodeData);
    } else if (nodeType === 'condition') {
        configHtml = getConditionConfigHtml(nodeData);
    } else if (nodeType === 'action') {
        configHtml = getActionConfigHtml(nodeData);
    }
    
    nodeConfigSection.classList.remove('hidden');
    nodeConfigContent.innerHTML = configHtml;
    
    // Actualizar preview
    updatePreview();
}

function getTriggerConfigHtml(data) {
    return `
        <div class="space-y-3">
            <div>
                <label class="block text-xs font-medium text-gray-700 mb-1">Tipo de Trigger</label>
                <select class="w-full px-3 py-2 border border-gray-300 rounded-lg text-sm" 
                        onchange="updateNodeData('${selectedNode}', 'triggerType', this.value)">
                    <option value="email_received" ${data.triggerType === 'email_received' ? 'selected' : ''}>Email Recibido</option>
                    <option value="email_read" ${data.triggerType === 'email_read' ? 'selected' : ''}>Email Leído</option>
                    <option value="time_based" ${data.triggerType === 'time_based' ? 'selected' : ''}>Basado en Tiempo</option>
                </select>
            </div>
            ${data.triggerType === 'time_based' ? `
                <div>
                    <label class="block text-xs font-medium text-gray-700 mb-1">Hora</label>
                    <input type="time" class="w-full px-3 py-2 border border-gray-300 rounded-lg text-sm"
                           value="${data.time || ''}" 
                           onchange="updateNodeData('${selectedNode}', 'time', this.value)">
                </div>
                <div>
                    <label class="block text-xs font-medium text-gray-700 mb-1">Frecuencia</label>
                    <select class="w-full px-3 py-2 border border-gray-300 rounded-lg text-sm"
                            onchange="updateNodeData('${selectedNode}', 'frequency', this.value)">
                        <option value="daily" ${data.frequency === 'daily' ? 'selected' : ''}>Diario</option>
                        <option value="weekly" ${data.frequency === 'weekly' ? 'selected' : ''}>Semanal</option>
                        <option value="monthly" ${data.frequency === 'monthly' ? 'selected' : ''}>Mensual</option>
                    </select>
                </div>
            ` : ''}
        </div>
    `;
}

function getConditionConfigHtml(data) {
    return `
        <div class="space-y-3">
            <div>
                <label class="block text-xs font-medium text-gray-700 mb-1">Campo</label>
                <select class="w-full px-3 py-2 border border-gray-300 rounded-lg text-sm"
                        onchange="updateNodeData('${selectedNode}', 'field', this.value)">
                    <option value="from" ${data.field === 'from' ? 'selected' : ''}>Remitente</option>
                    <option value="subject" ${data.field === 'subject' ? 'selected' : ''}>Asunto</option>
                    <option value="body" ${data.field === 'body' ? 'selected' : ''}>Cuerpo</option>
                    <option value="has_attachments" ${data.field === 'has_attachments' ? 'selected' : ''}>Tiene Adjuntos</option>
                    <option value="importance" ${data.field === 'importance' ? 'selected' : ''}>Importancia</option>
                </select>
            </div>
            <div>
                <label class="block text-xs font-medium text-gray-700 mb-1">Operador</label>
                <select class="w-full px-3 py-2 border border-gray-300 rounded-lg text-sm"
                        onchange="updateNodeData('${selectedNode}', 'operator', this.value)">
                    <option value="contains" ${data.operator === 'contains' ? 'selected' : ''}>Contiene</option>
                    <option value="equals" ${data.operator === 'equals' ? 'selected' : ''}>Igual a</option>
                    <option value="starts_with" ${data.operator === 'starts_with' ? 'selected' : ''}>Comienza con</option>
                    <option value="ends_with" ${data.operator === 'ends_with' ? 'selected' : ''}>Termina con</option>
                </select>
            </div>
            <div>
                <label class="block text-xs font-medium text-gray-700 mb-1">Valor</label>
                <input type="text" class="w-full px-3 py-2 border border-gray-300 rounded-lg text-sm"
                       value="${data.value || ''}"
                       onchange="updateNodeData('${selectedNode}', 'value', this.value)"
                       placeholder="Valor a comparar">
            </div>
        </div>
    `;
}

function getActionConfigHtml(data) {
    return `
        <div class="space-y-3">
            <div>
                <label class="block text-xs font-medium text-gray-700 mb-1">Tipo de Acción</label>
                <select class="w-full px-3 py-2 border border-gray-300 rounded-lg text-sm"
                        onchange="updateNodeData('${selectedNode}', 'actionType', this.value)">
                    <option value="reply" ${data.actionType === 'reply' ? 'selected' : ''}>Responder</option>
                    <option value="forward" ${data.actionType === 'forward' ? 'selected' : ''}>Reenviar</option>
                    <option value="mark_as_read" ${data.actionType === 'mark_as_read' ? 'selected' : ''}>Marcar Leído</option>
                    <option value="delete" ${data.actionType === 'delete' ? 'selected' : ''}>Eliminar</option>
                    <option value="add_label" ${data.actionType === 'add_label' ? 'selected' : ''}>Agregar Etiqueta</option>
                    <option value="send_notification" ${data.actionType === 'send_notification' ? 'selected' : ''}>Notificación</option>
                </select>
            </div>
            ${data.actionType === 'reply' ? `
                <div>
                    <label class="block text-xs font-medium text-gray-700 mb-1">Contenido de Respuesta</label>
                    <textarea class="w-full px-3 py-2 border border-gray-300 rounded-lg text-sm" rows="4"
                              onchange="updateNodeData('${selectedNode}', 'content', this.value)"
                              placeholder="Escribe la respuesta...">${data.content || ''}</textarea>
                </div>
            ` : ''}
            ${data.actionType === 'forward' ? `
                <div>
                    <label class="block text-xs font-medium text-gray-700 mb-1">Email Destino</label>
                    <input type="email" class="w-full px-3 py-2 border border-gray-300 rounded-lg text-sm"
                           value="${data.to || ''}"
                           onchange="updateNodeData('${selectedNode}', 'to', this.value)"
                           placeholder="correo@ejemplo.com">
                </div>
            ` : ''}
            ${data.actionType === 'add_label' ? `
                <div>
                    <label class="block text-xs font-medium text-gray-700 mb-1">Nombre de Etiqueta</label>
                    <input type="text" class="w-full px-3 py-2 border border-gray-300 rounded-lg text-sm"
                           value="${data.label || ''}"
                           onchange="updateNodeData('${selectedNode}', 'label', this.value)"
                           placeholder="Nombre de la etiqueta">
                </div>
            ` : ''}
        </div>
    `;
}

function updateNodeData(nodeId, key, value) {
    const node = document.getElementById(nodeId);
    if (!node) return;
    
    const data = JSON.parse(node.dataset.nodeData || '{}');
    data[key] = value;
    node.dataset.nodeData = JSON.stringify(data);
    
    // Actualizar visualización del nodo
    const title = node.querySelector('.node-title');
    if (title) {
        title.innerHTML = `<i class="fas ${NODE_TYPES[node.dataset.nodeType].icon} mr-2"></i>${getNodeLabel(node.dataset.nodeType, data)}`;
    }
    
    // Actualizar preview
    updatePreview();
    
    // Validar nodo
    validateNode(nodeId);
    
    saveState();
}

function setupPanAndZoom() {
    const canvas = document.getElementById('flowchartCanvas');
    
    // Zoom con rueda del mouse
    canvas.addEventListener('wheel', (e) => {
        e.preventDefault();
        const delta = e.deltaY > 0 ? 0.9 : 1.1;
        zoomAtPoint(e.clientX, e.clientY, delta);
    });
    
    // Pan con click derecho o espacio
    canvas.addEventListener('mousedown', (e) => {
        if (e.button === 2 || e.ctrlKey) {
            isPanning = true;
            panStart.x = e.clientX - panOffset.x;
            panStart.y = e.clientY - panOffset.y;
            canvas.classList.add('panning');
            e.preventDefault();
        }
    });
    
    canvas.addEventListener('mousemove', (e) => {
        if (isPanning) {
            panOffset.x = e.clientX - panStart.x;
            panOffset.y = e.clientY - panStart.y;
            updateCanvasTransform();
        }
    });
    
    canvas.addEventListener('mouseup', () => {
        isPanning = false;
        canvas.classList.remove('panning');
    });
    
    canvas.addEventListener('contextmenu', (e) => e.preventDefault());
}

function zoomAtPoint(clientX, clientY, delta) {
    const canvas = document.getElementById('flowchartCanvas');
    const rect = canvas.getBoundingClientRect();
    
    const x = clientX - rect.left;
    const y = clientY - rect.top;
    
    const zoomFactor = currentZoom * delta;
    currentZoom = Math.max(0.25, Math.min(2, zoomFactor));
    
    panOffset.x = x - (x - panOffset.x) * delta;
    panOffset.y = y - (y - panOffset.y) * delta;
    
    updateCanvasTransform();
    updateZoomDisplay();
}

function zoomIn() {
    const canvas = document.getElementById('flowchartCanvas');
    const rect = canvas.getBoundingClientRect();
    zoomAtPoint(rect.width / 2, rect.height / 2, 1.2);
}

function zoomOut() {
    const canvas = document.getElementById('flowchartCanvas');
    const rect = canvas.getBoundingClientRect();
    zoomAtPoint(rect.width / 2, rect.height / 2, 0.8);
}

function resetZoom() {
    currentZoom = 1;
    panOffset = { x: 0, y: 0 };
    updateCanvasTransform();
    updateZoomDisplay();
}

function updateCanvasTransform() {
    const container = document.getElementById('nodesContainer');
    container.style.transform = `translate(${panOffset.x}px, ${panOffset.y}px) scale(${currentZoom})`;
    container.style.transformOrigin = '0 0';
    
    // Actualizar conexiones
    if (ensureJsPlumbInstance()) {
        jsPlumbInstance.setZoom(currentZoom);
        jsPlumbInstance.repaintEverything();
    }
}

function updateZoomDisplay() {
    document.getElementById('zoomLevel').textContent = `${Math.round(currentZoom * 100)}%`;
}

function setupEventListeners() {
    // Conectar nodos manualmente
    if (ensureJsPlumbInstance()) {
        jsPlumbInstance.bind('connection', function(connection) {
            saveState();
            validateRule();
        });
        
        jsPlumbInstance.bind('connectionDetached', function() {
            saveState();
            validateRule();
        });
    }
}

function handleCanvasClick(e) {
    if (e.target.id === 'flowchartCanvas' || e.target.id === 'connectionsLayer') {
        deselectNode();
    }
}

function deselectNode() {
    if (selectedNode) {
        document.getElementById(selectedNode)?.classList.remove('selected');
        selectedNode = null;
        document.getElementById('configPanel').classList.add('hidden');
    }
}

function closeConfigPanel() {
    deselectNode();
}

function deleteNode(nodeId) {
    if (!confirm('¿Eliminar este nodo?')) return;
    
    // Eliminar conexiones
    if (jsPlumbInstance) {
        jsPlumbInstance.removeAllEndpoints(nodeId);
    }
    
    // Eliminar nodo
    document.getElementById(nodeId)?.remove();
    
    // Verificar si hay nodos
    const nodes = document.querySelectorAll('.flowchart-node');
    if (nodes.length === 0) {
        document.getElementById('emptyState').classList.remove('hidden');
    }
    
    saveState();
    validateRule();
}

function clearCanvas() {
    if (!confirm('¿Limpiar todo el canvas? Esta acción no se puede deshacer.')) return;
    
    document.querySelectorAll('.flowchart-node').forEach(node => node.remove());
    if (jsPlumbInstance) {
        jsPlumbInstance.deleteEveryConnection();
        jsPlumbInstance.deleteEveryEndpoint();
    }
    document.getElementById('emptyState').classList.remove('hidden');
    saveState();
}

// Undo/Redo
function saveState() {
    const state = {
        nodes: Array.from(document.querySelectorAll('.flowchart-node')).map(node => ({
            id: node.id,
            type: node.dataset.nodeType,
            data: JSON.parse(node.dataset.nodeData || '{}'),
            x: parseInt(node.style.left) || 0,
            y: parseInt(node.style.top) || 0
        })),
        connections: (jsPlumbInstance ? jsPlumbInstance.getAllConnections().map(conn => ({
            source: conn.sourceId,
            target: conn.targetId
        })) : [])
    };
    
    undoStack.push(JSON.stringify(state));
    if (undoStack.length > maxUndoSteps) {
        undoStack.shift();
    }
    
    redoStack = [];
    updateUndoRedoButtons();
}

function undoAction() {
    if (undoStack.length < 2) return;
    
    const currentState = undoStack.pop();
    redoStack.push(currentState);
    
    const previousState = JSON.parse(undoStack[undoStack.length - 1]);
    restoreState(previousState);
}

function redoAction() {
    if (redoStack.length === 0) return;
    
    const state = JSON.parse(redoStack.pop());
    undoStack.push(JSON.stringify(state));
    restoreState(state);
}

function restoreState(state) {
    // Limpiar canvas
    document.querySelectorAll('.flowchart-node').forEach(node => node.remove());
    
    if (jsPlumbInstance) {
        jsPlumbInstance.deleteEveryConnection();
        jsPlumbInstance.deleteEveryEndpoint();
    }
    
    // Restaurar nodos
    state.nodes.forEach(nodeData => {
        const node = createNode(nodeData.type, nodeData.x, nodeData.y, nodeData.data);
        // Restaurar posición
        const nodeEl = document.getElementById(node);
        if (nodeEl) {
            nodeEl.style.left = `${nodeData.x}px`;
            nodeEl.style.top = `${nodeData.y}px`;
        }
    });
    
    // Restaurar conexiones
    if (ensureJsPlumbInstance()) {
        state.connections.forEach(conn => {
            jsPlumbInstance.connect({
                source: conn.source,
                target: conn.target
            });
        });
    }
    
    updateUndoRedoButtons();
    validateRule();
}

function updateUndoRedoButtons() {
    document.getElementById('undoBtn').disabled = undoStack.length < 2;
    document.getElementById('redoBtn').disabled = redoStack.length === 0;
}

// Validación
function validateNode(nodeId) {
    const node = document.getElementById(nodeId);
    if (!node) return;
    
    const data = JSON.parse(node.dataset.nodeData || '{}');
    const nodeType = node.dataset.nodeType;
    
    let isValid = true;
    
    if (nodeType === 'condition') {
        isValid = !!(data.field && data.operator && data.value);
    } else if (nodeType === 'trigger') {
        isValid = !!data.triggerType;
    } else if (nodeType === 'action') {
        isValid = !!data.actionType;
        if (data.actionType === 'reply' && !data.content) {
            isValid = false;
        }
        if (data.actionType === 'forward' && !data.to) {
            isValid = false;
        }
    }
    
    if (isValid) {
        node.classList.remove('invalid');
    } else {
        node.classList.add('invalid');
    }
}

function validateRule() {
    const nodes = Array.from(document.querySelectorAll('.flowchart-node'));
    
    // Verificar que jsPlumbInstance esté inicializado
    if (!jsPlumbInstance) {
        return { isValid: false, errors: ['Editor de flowchart no está inicializado'] };
    }
    
    const connections = jsPlumbInstance.getAllConnections();
    
    let isValid = true;
    const errors = [];
    
    // Validar que haya al menos un trigger
    const triggers = nodes.filter(n => n.dataset.nodeType === 'trigger');
    if (triggers.length === 0) {
        isValid = false;
        errors.push('Debe haber al menos un trigger');
    }
    
    // Validar que haya al menos una acción
    const actions = nodes.filter(n => n.dataset.nodeType === 'action');
    if (actions.length === 0) {
        isValid = false;
        errors.push('Debe haber al menos una acción');
    }
    
    // Validar nodos individuales
    nodes.forEach(node => {
        validateNode(node.id);
        if (node.classList.contains('invalid')) {
            isValid = false;
        }
    });
    
    // Validar conexiones
    const triggerNodes = triggers.map(n => n.id);
    const actionNodes = actions.map(n => n.id);
    
    const hasTriggerConnection = connections.some(conn => 
        triggerNodes.includes(conn.sourceId)
    );
    
    if (!hasTriggerConnection && triggers.length > 0) {
        isValid = false;
        errors.push('Los triggers deben estar conectados');
    }
    
    return { isValid, errors };
}

function updatePreview() {
    const previewContent = document.getElementById('previewContent');
    if (!previewContent) return;
    
    const rule = buildRule();
    const preview = generatePreviewText(rule);
    previewContent.innerHTML = preview;
}

function generatePreviewText(rule) {
    let text = '<div class="space-y-2">';
    
    if (rule.triggers && rule.triggers.length > 0) {
        text += '<div><strong>Triggers:</strong></div><ul class="list-disc list-inside ml-2">';
        rule.triggers.forEach(t => {
            text += `<li>${getTriggerLabel(t)}</li>`;
        });
        text += '</ul>';
    }
    
    if (rule.conditions && rule.conditions.length > 0) {
        text += '<div class="mt-3"><strong>Condiciones:</strong></div><ul class="list-disc list-inside ml-2">';
        rule.conditions.forEach(c => {
            text += `<li>${c.field} ${c.operator} "${c.value}"</li>`;
        });
        text += '</ul>';
    }
    
    if (rule.actions && rule.actions.length > 0) {
        text += '<div class="mt-3"><strong>Acciones:</strong></div><ul class="list-disc list-inside ml-2">';
        rule.actions.forEach(a => {
            text += `<li>${getActionLabel(a)}</li>`;
        });
        text += '</ul>';
    }
    
    text += '</div>';
    return text;
}

function getTriggerLabel(trigger) {
    const labels = {
        'email_received': 'Email Recibido',
        'email_read': 'Email Leído',
        'time_based': 'Basado en Tiempo'
    };
    return labels[trigger.type] || trigger.type;
}

function getActionLabel(action) {
    const labels = {
        'reply': 'Responder',
        'forward': 'Reenviar',
        'mark_as_read': 'Marcar Leído',
        'delete': 'Eliminar',
        'add_label': 'Agregar Etiqueta',
        'send_notification': 'Enviar Notificación'
    };
    return labels[action.type] || action.type;
}

function buildRule() {
    const nodes = Array.from(document.querySelectorAll('.flowchart-node'));
    
    // Verificar que jsPlumbInstance esté inicializado
    if (!jsPlumbInstance) {
        console.warn('jsPlumbInstance no está inicializado. Retornando regla vacía.');
        return {
            name: document.getElementById('ruleName')?.value || 'Nueva Regla',
            description: document.getElementById('ruleDescription')?.value || '',
            priority: parseInt(document.getElementById('rulePriority')?.value) || 0,
            isActive: true,
            triggers: [],
            conditions: [],
            actions: []
        };
    }
    
    const connections = jsPlumbInstance.getAllConnections();
    
    // Construir estructura de regla desde el flowchart
    const triggers = [];
    const conditions = [];
    const actions = [];
    
    nodes.forEach(node => {
        const data = JSON.parse(node.dataset.nodeData || '{}');
        const nodeType = node.dataset.nodeType;
        
        if (nodeType === 'trigger') {
            triggers.push({
                type: data.triggerType || 'email_received',
                parameters: data,
                order: triggers.length
            });
        } else if (nodeType === 'condition') {
            conditions.push({
                field: data.field || 'subject',
                operator: data.operator || 'contains',
                value: data.value || '',
                logicalOperator: 'AND',
                order: conditions.length
            });
        } else if (nodeType === 'action') {
            actions.push({
                type: data.actionType || 'reply',
                parameters: data,
                order: actions.length
            });
        }
    });
    
    return {
        name: document.getElementById('ruleName').value || 'Nueva Regla',
        description: document.getElementById('ruleDescription').value || '',
        priority: parseInt(document.getElementById('rulePriority').value) || 0,
        isActive: true,
        triggers: triggers,
        conditions: conditions,
        actions: actions
    };
}

function togglePreview() {
    const panel = document.getElementById('configPanel');
    panel.classList.toggle('hidden');
    if (!panel.classList.contains('hidden')) {
        updatePreview();
    }
}

// Función para obtener los datos de la regla actual
function getRuleData() {
    const nodes = [];
    const connections = [];
    
    document.querySelectorAll('.flow-node').forEach(node => {
        const nodeId = node.id;
        const nodeData = {
            id: nodeId,
            type: node.dataset.nodeType,
            x: parseInt(node.style.left) || 0,
            y: parseInt(node.style.top) || 0,
            data: JSON.parse(node.dataset.nodeData || '{}')
        };
        nodes.push(nodeData);
    });
    
    // Obtener conexiones de jsPlumb
    if (jsPlumbInstance) {
        const allConnections = jsPlumbInstance.getAllConnections();
        allConnections.forEach(conn => {
            connections.push({
                source: conn.sourceId,
                target: conn.targetId
            });
        });
    }
    
    return {
        nodes: nodes,
        connections: connections,
        metadata: {
            version: '1.0',
            lastModified: new Date().toISOString()
        }
    };
}

function saveRule() {
    const validation = validateRule();
    if (!validation.isValid) {
        alert('La regla tiene errores:\n\n' + validation.errors.join('\n'));
        return;
    }
    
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

function loadRule(rule) {
    // Cargar información básica
    document.getElementById('ruleName').value = rule.name || '';
    document.getElementById('ruleDescription').value = rule.description || '';
    document.getElementById('rulePriority').value = rule.priority || 0;
    
    // Cargar nodos desde la regla
    // Por ahora, crear nodos básicos
    // En una implementación completa, se reconstruiría el flowchart completo
    
    saveState();
}

