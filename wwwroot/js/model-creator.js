// Model Creator JavaScript
document.addEventListener('DOMContentLoaded', function() {
    const modelTypeSelect = document.getElementById('modelType');
    const configSection = document.getElementById('configurationSection');
    
    modelTypeSelect.addEventListener('change', function() {
        updateConfigurationSection(this.value);
    });

    document.getElementById('modelForm').addEventListener('submit', function(e) {
        e.preventDefault();
        saveModel();
    });
});

function updateConfigurationSection(modelType) {
    const configSection = document.getElementById('configurationSection');
    
    let configHtml = '';
    
    switch(modelType) {
        case 'classification':
            configHtml = `
                <div class="space-y-4">
                    <div>
                        <label class="block text-sm font-medium text-gray-700 mb-2">
                            Número de Clases
                        </label>
                        <input type="number" id="numClasses" min="2" max="20" value="5"
                               class="w-full px-4 py-2 border border-gray-300 rounded-lg" />
                    </div>
                    <div>
                        <label class="block text-sm font-medium text-gray-700 mb-2">
                            Algoritmo
                        </label>
                        <select id="algorithm" class="w-full px-4 py-2 border border-gray-300 rounded-lg">
                            <option value="multiclass_logistic_regression">Regresión Logística Multiclase</option>
                            <option value="naive_bayes">Naive Bayes</option>
                            <option value="svm">SVM</option>
                        </select>
                    </div>
                </div>
            `;
            break;
            
        case 'reply_generation':
            configHtml = `
                <div class="space-y-4">
                    <div>
                        <label class="block text-sm font-medium text-gray-700 mb-2">
                            Longitud Máxima de Respuesta
                        </label>
                        <input type="number" id="maxLength" min="50" max="1000" value="200"
                               class="w-full px-4 py-2 border border-gray-300 rounded-lg" />
                    </div>
                    <div>
                        <label class="block text-sm font-medium text-gray-700 mb-2">
                            Tono
                        </label>
                        <select id="tone" class="w-full px-4 py-2 border border-gray-300 rounded-lg">
                            <option value="professional">Profesional</option>
                            <option value="casual">Casual</option>
                            <option value="friendly">Amigable</option>
                        </select>
                    </div>
                </div>
            `;
            break;
            
        case 'sentiment':
            configHtml = `
                <div class="space-y-4">
                    <div>
                        <label class="block text-sm font-medium text-gray-700 mb-2">
                            Escala de Sentimiento
                        </label>
                        <select id="sentimentScale" class="w-full px-4 py-2 border border-gray-300 rounded-lg">
                            <option value="3">3 (Negativo, Neutral, Positivo)</option>
                            <option value="5">5 (Muy Negativo, Negativo, Neutral, Positivo, Muy Positivo)</option>
                        </select>
                    </div>
                </div>
            `;
            break;
            
        case 'priority':
            configHtml = `
                <div class="space-y-4">
                    <div>
                        <label class="block text-sm font-medium text-gray-700 mb-2">
                            Niveles de Prioridad
                        </label>
                        <input type="number" id="priorityLevels" min="2" max="5" value="3"
                               class="w-full px-4 py-2 border border-gray-300 rounded-lg" />
                    </div>
                </div>
            `;
            break;
            
        default:
            configHtml = '<p class="text-sm text-gray-600">Selecciona un tipo de modelo para ver las opciones de configuración</p>';
    }
    
    configSection.innerHTML = configHtml;
}

function saveModel() {
    const modelType = document.getElementById('modelType').value;
    const config = {};
    
    // Recopilar configuración según el tipo
    switch(modelType) {
        case 'classification':
            config.numClasses = parseInt(document.getElementById('numClasses')?.value || 5);
            config.algorithm = document.getElementById('algorithm')?.value || 'multiclass_logistic_regression';
            break;
        case 'reply_generation':
            config.maxLength = parseInt(document.getElementById('maxLength')?.value || 200);
            config.tone = document.getElementById('tone')?.value || 'professional';
            break;
        case 'sentiment':
            config.sentimentScale = parseInt(document.getElementById('sentimentScale')?.value || 3);
            break;
        case 'priority':
            config.priorityLevels = parseInt(document.getElementById('priorityLevels')?.value || 3);
            break;
    }
    
    const modelData = {
        name: document.getElementById('modelName').value,
        description: document.getElementById('modelDescription').value,
        modelType: modelType,
        configuration: config
    };
    
    fetch('/ai/api/models', {
        method: 'POST',
        headers: {
            'Content-Type': 'application/json',
        },
        body: JSON.stringify(modelData)
    })
    .then(response => response.json())
    .then(data => {
        if (data.success) {
            window.location.href = `/ai/models/${data.model.id}`;
        } else {
            alert('Error al crear el modelo: ' + (data.error || 'Error desconocido'));
        }
    })
    .catch(error => {
        console.error('Error:', error);
        alert('Error al crear el modelo');
    });
}

