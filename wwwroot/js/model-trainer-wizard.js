// Model Trainer Wizard JavaScript
let currentStep = 1;
let totalSteps = 5;
let trainingData = [];
let selectedEmails = new Set();
let trainingProgress = null;
let progressInterval = null;
let isTrainingPaused = false;
let metricsChart = null;

document.addEventListener('DOMContentLoaded', function() {
    initializeWizard();
    loadTrainingData();
});

function initializeWizard() {
    updateStepIndicator();
    updateProgressBar();
}

function nextStep() {
    if (currentStep < totalSteps) {
        // Validar paso actual antes de avanzar
        if (validateCurrentStep()) {
            currentStep++;
            showStep(currentStep);
            updateStepIndicator();
            updateProgressBar();
        }
    }
}

function previousStep() {
    if (currentStep > 1) {
        currentStep--;
        showStep(currentStep);
        updateStepIndicator();
        updateProgressBar();
    }
}

function showStep(step) {
    // Ocultar todos los pasos
    document.querySelectorAll('.wizard-step').forEach(s => s.classList.add('hidden'));
    
    // Mostrar paso actual
    const stepElement = document.getElementById(`step${step}`);
    if (stepElement) {
        stepElement.classList.remove('hidden');
    }
    
    // Acciones específicas por paso
    if (step === 2) {
        loadTrainingData();
    } else if (step === 3) {
        updatePreprocessPreview();
    }
}

function updateStepIndicator() {
    document.querySelectorAll('.step-indicator').forEach((indicator, index) => {
        const stepNum = index + 1;
        indicator.classList.remove('active', 'completed');
        
        if (stepNum === currentStep) {
            indicator.classList.add('active');
        } else if (stepNum < currentStep) {
            indicator.classList.add('completed');
        }
    });
    
    // Actualizar conectores
    document.querySelectorAll('.step-connector').forEach((connector, index) => {
        if (index + 1 < currentStep) {
            connector.classList.add('completed');
        } else {
            connector.classList.remove('completed');
        }
    });
}

function updateProgressBar() {
    const progress = (currentStep / totalSteps) * 100;
    document.getElementById('progressBar').style.width = `${progress}%`;
}

function validateCurrentStep() {
    if (currentStep === 1) {
        const name = document.getElementById('modelName').value.trim();
        const type = document.getElementById('modelType').value;
        
        if (!name) {
            alert('Por favor, ingresa un nombre para el modelo');
            return false;
        }
        if (!type) {
            alert('Por favor, selecciona un tipo de modelo');
            return false;
        }
    } else if (currentStep === 2) {
        if (selectedEmails.size === 0) {
            alert('Por favor, selecciona al menos un email para entrenar');
            return false;
        }
    }
    return true;
}

// Step 2: Selección de Datos
async function loadTrainingData() {
    const tableBody = document.getElementById('trainingDataTable');
    tableBody.innerHTML = '<tr><td colspan="5" class="px-4 py-8 text-center"><div class="inline-block animate-spin rounded-full h-8 w-8 border-b-2 border-primary-600"></div><p class="mt-2 text-gray-600">Cargando emails...</p></td></tr>';
    
    try {
        // Simular carga de datos (en producción, llamar a API real)
        const mockData = generateMockEmailData();
        trainingData = mockData;
        renderTrainingDataTable();
        updateDatasetCounts();
    } catch (error) {
        console.error('Error cargando datos:', error);
        tableBody.innerHTML = '<tr><td colspan="5" class="px-4 py-8 text-center text-red-600">Error cargando datos</td></tr>';
    }
}

function generateMockEmailData() {
    const emails = [];
    const senders = ['juan@empresa.com', 'maria@cliente.com', 'pedro@proveedor.com', 'ana@colaborador.com'];
    const subjects = ['Reunión importante', 'Solicitud de información', 'Actualización de proyecto', 'Recordatorio'];
    
    for (let i = 0; i < 50; i++) {
        emails.push({
            id: `email_${i}`,
            from: senders[Math.floor(Math.random() * senders.length)],
            subject: `${subjects[Math.floor(Math.random() * subjects.length)]} ${i + 1}`,
            date: new Date(Date.now() - Math.random() * 30 * 24 * 60 * 60 * 1000).toLocaleDateString('es-ES'),
            dataset: i < 35 ? 'train' : i < 42 ? 'validation' : 'test'
        });
    }
    
    return emails;
}

function renderTrainingDataTable() {
    const tableBody = document.getElementById('trainingDataTable');
    const searchQuery = document.getElementById('dataSearch')?.value.toLowerCase() || '';
    const filter = document.getElementById('dataFilter')?.value || 'all';
    
    let filteredData = trainingData.filter(email => {
        const matchesSearch = !searchQuery || 
            email.from.toLowerCase().includes(searchQuery) ||
            email.subject.toLowerCase().includes(searchQuery);
        
        // Aplicar filtros adicionales si es necesario
        return matchesSearch;
    });
    
    if (filteredData.length === 0) {
        tableBody.innerHTML = '<tr><td colspan="5" class="px-4 py-8 text-center text-gray-500">No se encontraron emails</td></tr>';
        return;
    }
    
    tableBody.innerHTML = filteredData.map(email => `
        <tr class="hover:bg-gray-50 transition-colors">
            <td class="px-4 py-3">
                <input type="checkbox" 
                       class="email-data-checkbox w-4 h-4 text-primary-600 border-gray-300 rounded focus:ring-2 focus:ring-primary-500"
                       value="${email.id}"
                       data-dataset="${email.dataset}"
                       ${selectedEmails.has(email.id) ? 'checked' : ''}
                       onchange="toggleEmailSelection('${email.id}')">
            </td>
            <td class="px-4 py-3 text-sm text-gray-900">${email.from}</td>
            <td class="px-4 py-3 text-sm text-gray-700">${email.subject}</td>
            <td class="px-4 py-3 text-sm text-gray-500">${email.date}</td>
            <td class="px-4 py-3">
                <span class="px-2 py-1 text-xs font-semibold rounded-full ${getDatasetBadgeColor(email.dataset)}">
                    ${getDatasetLabel(email.dataset)}
                </span>
            </td>
        </tr>
    `).join('');
}

function getDatasetBadgeColor(dataset) {
    const colors = {
        'train': 'bg-blue-100 text-blue-800',
        'validation': 'bg-purple-100 text-purple-800',
        'test': 'bg-green-100 text-green-800'
    };
    return colors[dataset] || 'bg-gray-100 text-gray-800';
}

function getDatasetLabel(dataset) {
    const labels = {
        'train': 'Entrenamiento',
        'validation': 'Validación',
        'test': 'Prueba'
    };
    return labels[dataset] || dataset;
}

function toggleEmailSelection(emailId) {
    const checkbox = document.querySelector(`input[value="${emailId}"]`);
    if (checkbox.checked) {
        selectedEmails.add(emailId);
    } else {
        selectedEmails.delete(emailId);
    }
    updateSelectedCount();
}

function toggleSelectAll() {
    const selectAll = document.getElementById('selectAllData');
    const checkboxes = document.querySelectorAll('.email-data-checkbox');
    
    checkboxes.forEach(cb => {
        cb.checked = selectAll.checked;
        if (selectAll.checked) {
            selectedEmails.add(cb.value);
        } else {
            selectedEmails.delete(cb.value);
        }
    });
    
    updateSelectedCount();
}

function updateSelectedCount() {
    document.getElementById('selectedCountValue').textContent = selectedEmails.size;
}

function assignSelectedToDataset() {
    const datasetType = document.getElementById('datasetType').value;
    
    selectedEmails.forEach(emailId => {
        const email = trainingData.find(e => e.id === emailId);
        if (email) {
            email.dataset = datasetType;
        }
    });
    
    renderTrainingDataTable();
    updateDatasetCounts();
    selectedEmails.clear();
    document.getElementById('selectAllData').checked = false;
    updateSelectedCount();
}

function updateDatasetCounts() {
    const trainCount = trainingData.filter(e => e.dataset === 'train').length;
    const validationCount = trainingData.filter(e => e.dataset === 'validation').length;
    const testCount = trainingData.filter(e => e.dataset === 'test').length;
    
    document.getElementById('trainCount').textContent = trainCount;
    document.getElementById('validationCount').textContent = validationCount;
    document.getElementById('testCount').textContent = testCount;
}

// Step 3: Preprocesamiento
function toggleAdvancedConfig() {
    const content = document.getElementById('advancedConfigContent');
    const icon = document.getElementById('advancedConfigIcon');
    
    content.classList.toggle('hidden');
    icon.classList.toggle('rotate-180');
}

function updatePreprocessPreview() {
    const original = "Este es un ejemplo de email con <b>HTML</b> y MAYÚSCULAS que necesita preprocesamiento.";
    let processed = original;
    
    if (document.getElementById('preprocessRemoveHtml').checked) {
        processed = processed.replace(/<[^>]*>/g, '');
    }
    if (document.getElementById('preprocessLowercase').checked) {
        processed = processed.toLowerCase();
    }
    if (document.getElementById('preprocessRemoveStopwords').checked) {
        // Simulación de eliminación de stop words
        const stopWords = ['es', 'un', 'de', 'con', 'y', 'que', 'necesita'];
        processed = processed.split(' ').filter(word => !stopWords.includes(word.toLowerCase())).join(' ');
    }
    
    document.getElementById('preprocessOriginal').textContent = original;
    document.getElementById('preprocessResult').textContent = processed;
}

// Step 4: Entrenamiento
async function startTraining() {
    if (!validateCurrentStep()) return;
    
    // Avanzar al paso de progreso
    currentStep = 5;
    showStep(currentStep);
    updateStepIndicator();
    updateProgressBar();
    
    // Iniciar entrenamiento
    const trainingParams = {
        epochs: parseInt(document.getElementById('trainingEpochs').value) || 10,
        learningRate: parseFloat(document.getElementById('learningRate').value) || 0.001,
        batchSize: parseInt(document.getElementById('batchSize').value) || 32,
        algorithm: document.getElementById('trainingAlgorithm').value || 'multiclass_logistic_regression'
    };
    
    // Simular entrenamiento
    simulateTraining(trainingParams);
}

function simulateTraining(params) {
    const startTime = Date.now();
    let currentEpoch = 0;
    let preprocessProgress = 0;
    let trainingProgressValue = 0;
    let evaluationProgress = 0;
    
    trainingProgress = {
        status: 'preparing',
        currentEpoch: 0,
        totalEpochs: params.epochs,
        currentLoss: 1.0,
        currentAccuracy: 0,
        processedSamples: 0,
        totalSamples: trainingData.length
    };
    
    // Etapa 1: Preprocesamiento
    const preprocessInterval = setInterval(() => {
        preprocessProgress += 2;
        if (preprocessProgress >= 100) {
            preprocessProgress = 100;
            clearInterval(preprocessInterval);
            
            // Iniciar entrenamiento
            trainingProgress.status = 'training';
            document.getElementById('preprocessStatus').textContent = 'Completado';
            startTrainingStage(params, startTime);
        }
        
        document.getElementById('preprocessProgress').style.width = `${preprocessProgress}%`;
        document.getElementById('preprocessStatus').textContent = `Procesando... ${preprocessProgress}%`;
        updateOverallProgress();
    }, 100);
}

function startTrainingStage(params, startTime) {
    let currentEpoch = 0;
    let trainingProgressValue = 0;
    
    progressInterval = setInterval(() => {
        currentEpoch++;
        trainingProgressValue = (currentEpoch / params.epochs) * 100;
        
        trainingProgress.currentEpoch = currentEpoch;
        trainingProgress.currentLoss = Math.max(0.1, 1.0 - (currentEpoch * 0.09));
        trainingProgress.currentAccuracy = Math.min(0.95, currentEpoch * 0.08);
        trainingProgress.processedSamples = Math.floor((currentEpoch / params.epochs) * trainingProgress.totalSamples);
        
        // Actualizar UI
        document.getElementById('currentStatus').textContent = `Entrenando época ${currentEpoch}/${params.epochs}`;
        document.getElementById('statusMessage').textContent = `Procesando muestras de entrenamiento...`;
        document.getElementById('trainingProgress').style.width = `${trainingProgressValue}%`;
        document.getElementById('trainingStatus').textContent = `Época ${currentEpoch} de ${params.epochs}`;
        document.getElementById('epochInfo').textContent = `Época ${currentEpoch} de ${params.epochs}`;
        
        document.getElementById('currentAccuracy').textContent = `${(trainingProgress.currentAccuracy * 100).toFixed(1)}%`;
        document.getElementById('currentLoss').textContent = trainingProgress.currentLoss.toFixed(4);
        document.getElementById('processedSamples').textContent = `${trainingProgress.processedSamples} / ${trainingProgress.totalSamples}`;
        
        // Calcular tiempo estimado
        const elapsed = (Date.now() - startTime) / 1000; // segundos
        const avgTimePerEpoch = elapsed / currentEpoch;
        const remainingEpochs = params.epochs - currentEpoch;
        const estimatedSeconds = Math.ceil(avgTimePerEpoch * remainingEpochs);
        document.getElementById('estimatedTime').textContent = formatTime(estimatedSeconds);
        
        // Preview de resultados
        updatePreviewResults(currentEpoch, trainingProgress.currentAccuracy, trainingProgress.currentLoss);
        
        updateOverallProgress();
        
        if (currentEpoch >= params.epochs) {
            clearInterval(progressInterval);
            startEvaluationStage(startTime);
        }
    }, 2000);
}

function startEvaluationStage(startTime) {
    trainingProgress.status = 'evaluating';
    document.getElementById('currentStatus').textContent = 'Evaluando modelo...';
    document.getElementById('statusMessage').textContent = 'Calculando métricas finales...';
    
    let evaluationProgress = 0;
    const evalInterval = setInterval(() => {
        evaluationProgress += 10;
        if (evaluationProgress >= 100) {
            evaluationProgress = 100;
            clearInterval(evalInterval);
            completeTraining();
        }
        
        document.getElementById('evaluationProgress').style.width = `${evaluationProgress}%`;
        document.getElementById('evaluationStatus').textContent = `Evaluando... ${evaluationProgress}%`;
        updateOverallProgress();
    }, 200);
}

function completeTraining() {
    trainingProgress.status = 'completed';
    
    // Ocultar botones de pausa/cancelar
    document.getElementById('pauseBtn').style.display = 'none';
    
    // Mostrar resultados finales
    const finalMetrics = {
        accuracy: 0.87,
        precision: 0.85,
        recall: 0.83,
        f1Score: 0.84
    };
    
    document.getElementById('finalAccuracy').textContent = `${(finalMetrics.accuracy * 100).toFixed(1)}%`;
    document.getElementById('finalPrecision').textContent = `${(finalMetrics.precision * 100).toFixed(1)}%`;
    document.getElementById('finalRecall').textContent = `${(finalMetrics.recall * 100).toFixed(1)}%`;
    document.getElementById('finalF1Score').textContent = `${(finalMetrics.f1Score * 100).toFixed(1)}%`;
    
    // Avanzar al paso de evaluación
    currentStep = 6;
    showStep(currentStep);
    updateStepIndicator();
    updateProgressBar();
    
    // Crear gráfico de métricas
    createMetricsChart();
}

function updateOverallProgress() {
    let overall = 0;
    
    if (trainingProgress.status === 'preparing') {
        overall = 10;
    } else if (trainingProgress.status === 'training') {
        const preprocessWeight = 0.1;
        const trainingWeight = 0.7;
        overall = 10 + (trainingProgress.currentEpoch / trainingProgress.totalEpochs) * 70;
    } else if (trainingProgress.status === 'evaluating') {
        overall = 80 + 10; // Evaluación
    } else if (trainingProgress.status === 'completed') {
        overall = 100;
    }
    
    document.getElementById('overallProgress').textContent = `${Math.round(overall)}%`;
    document.getElementById('overallProgressBar').style.width = `${overall}%`;
    document.getElementById('overallProgressText').textContent = `${Math.round(overall)}%`;
}

function updatePreviewResults(epoch, accuracy, loss) {
    const preview = document.getElementById('previewResults');
    preview.innerHTML = `
        <div class="space-y-2">
            <div class="flex items-center justify-between text-sm">
                <span class="text-gray-600">Época ${epoch}:</span>
                <span class="font-semibold text-gray-900">Precisión ${(accuracy * 100).toFixed(1)}%</span>
            </div>
            <div class="flex items-center justify-between text-sm">
                <span class="text-gray-600">Pérdida:</span>
                <span class="font-semibold text-gray-900">${loss.toFixed(4)}</span>
            </div>
            <div class="mt-2 pt-2 border-t border-gray-200">
                <p class="text-xs text-gray-500">El modelo está mejorando con cada época...</p>
            </div>
        </div>
    `;
}

function pauseTraining() {
    if (isTrainingPaused) {
        // Reanudar
        isTrainingPaused = false;
        document.getElementById('pauseBtn').innerHTML = '<i class="fas fa-pause mr-2"></i>Pausar';
        document.getElementById('currentStatus').textContent = 'Reanudando entrenamiento...';
        // Reanudar intervalo (simulado)
    } else {
        // Pausar
        isTrainingPaused = true;
        document.getElementById('pauseBtn').innerHTML = '<i class="fas fa-play mr-2"></i>Reanudar';
        document.getElementById('currentStatus').textContent = 'Entrenamiento pausado';
    }
}

function cancelTraining() {
    if (!confirm('¿Estás seguro de que deseas cancelar el entrenamiento?')) return;
    
    if (progressInterval) {
        clearInterval(progressInterval);
    }
    
    trainingProgress.status = 'cancelled';
    document.getElementById('currentStatus').textContent = 'Entrenamiento cancelado';
    alert('El entrenamiento ha sido cancelado');
}

function formatTime(seconds) {
    if (seconds < 60) {
        return `${seconds}s`;
    }
    const minutes = Math.floor(seconds / 60);
    const secs = seconds % 60;
    return `${minutes}m ${secs}s`;
}

function createMetricsChart() {
    const ctx = document.getElementById('metricsChart');
    if (!ctx) return;
    
    // Datos simulados de evolución de métricas
    const epochs = Array.from({ length: 10 }, (_, i) => i + 1);
    const accuracy = epochs.map(e => 0.5 + (e * 0.04));
    const loss = epochs.map(e => 1.0 - (e * 0.09));
    
    metricsChart = new Chart(ctx, {
        type: 'line',
        data: {
            labels: epochs.map(e => `Época ${e}`),
            datasets: [
                {
                    label: 'Precisión',
                    data: accuracy,
                    borderColor: 'rgb(16, 185, 129)',
                    backgroundColor: 'rgba(16, 185, 129, 0.1)',
                    tension: 0.4,
                    yAxisID: 'y'
                },
                {
                    label: 'Pérdida',
                    data: loss,
                    borderColor: 'rgb(239, 68, 68)',
                    backgroundColor: 'rgba(239, 68, 68, 0.1)',
                    tension: 0.4,
                    yAxisID: 'y1'
                }
            ]
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            plugins: {
                legend: {
                    position: 'top',
                }
            },
            scales: {
                y: {
                    type: 'linear',
                    display: true,
                    position: 'left',
                    title: {
                        display: true,
                        text: 'Precisión'
                    },
                    min: 0,
                    max: 1
                },
                y1: {
                    type: 'linear',
                    display: true,
                    position: 'right',
                    title: {
                        display: true,
                        text: 'Pérdida'
                    },
                    min: 0,
                    max: 1,
                    grid: {
                        drawOnChartArea: false
                    }
                }
            }
        }
    });
}

function viewModelDetails() {
    // Redirigir a detalles del modelo
    window.location.href = '/ai/models';
}

function startNewTraining() {
    if (confirm('¿Iniciar un nuevo entrenamiento? Esto creará una nueva versión del modelo.')) {
        currentStep = 4;
        showStep(currentStep);
        updateStepIndicator();
        updateProgressBar();
    }
}

// Event listeners
document.getElementById('dataSearch')?.addEventListener('input', () => {
    renderTrainingDataTable();
});

document.getElementById('dataFilter')?.addEventListener('change', () => {
    renderTrainingDataTable();
});

