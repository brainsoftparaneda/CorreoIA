// Analytics JavaScript
let charts = {};

document.addEventListener('DOMContentLoaded', function() {
    initializeCharts();
    loadAlerts();
});

function showTab(tabName) {
    // Ocultar todos los tabs
    document.querySelectorAll('.tab-content').forEach(tab => {
        tab.classList.add('hidden');
    });
    
    // Mostrar el tab seleccionado
    document.getElementById(`tab-${tabName}`).classList.remove('hidden');
    
    // Actualizar botones de tabs
    document.querySelectorAll('.tab-button').forEach(btn => {
        btn.classList.remove('border-primary-500', 'text-primary-600');
        btn.classList.add('border-transparent', 'text-gray-500');
    });
    
    event.target.classList.remove('border-transparent', 'text-gray-500');
    event.target.classList.add('border-primary-500', 'text-primary-600');
    
    // Cargar datos si es necesario
    if (tabName === 'alerts') {
        loadAlerts();
    }
}

function initializeCharts() {
    if (!window.analyticsData) return;
    
    const data = window.analyticsData;
    
    // Email Volume Chart
    if (data.emailVolume && data.emailVolume.labels) {
        charts.emailVolume = new Chart(document.getElementById('emailVolumeChart'), {
            type: 'line',
            data: {
                labels: data.emailVolume.labels.map(d => new Date(d).toLocaleDateString()),
                datasets: [{
                    label: 'Emails Procesados',
                    data: data.emailVolume.values,
                    borderColor: 'rgb(59, 130, 246)',
                    backgroundColor: 'rgba(59, 130, 246, 0.1)',
                    tension: 0.4
                }]
            },
            options: {
                responsive: true,
                plugins: {
                    legend: {
                        display: false
                    }
                }
            }
        });
    }
    
    // Reply Generation Chart
    if (data.replyGeneration && data.replyGeneration.labels) {
        charts.replyGeneration = new Chart(document.getElementById('replyGenerationChart'), {
            type: 'bar',
            data: {
                labels: data.replyGeneration.labels.map(d => new Date(d).toLocaleDateString()),
                datasets: [{
                    label: 'Respuestas Generadas',
                    data: data.replyGeneration.values,
                    backgroundColor: 'rgba(34, 197, 94, 0.8)'
                }]
            },
            options: {
                responsive: true,
                plugins: {
                    legend: {
                        display: false
                    }
                }
            }
        });
    }
    
    // Email Distribution Chart
    if (data.emailDistribution && data.emailDistribution.labels) {
        charts.emailDistribution = new Chart(document.getElementById('emailDistributionChart'), {
            type: 'doughnut',
            data: {
                labels: data.emailDistribution.labels,
                datasets: [{
                    data: data.emailDistribution.values,
                    backgroundColor: [
                        'rgba(59, 130, 246, 0.8)',
                        'rgba(34, 197, 94, 0.8)',
                        'rgba(168, 85, 247, 0.8)',
                        'rgba(251, 146, 60, 0.8)'
                    ]
                }]
            },
            options: {
                responsive: true
            }
        });
    }
    
    // Reply Tone Chart
    if (data.replyToneDistribution && data.replyToneDistribution.labels) {
        charts.replyTone = new Chart(document.getElementById('replyToneChart'), {
            type: 'pie',
            data: {
                labels: data.replyToneDistribution.labels,
                datasets: [{
                    data: data.replyToneDistribution.values,
                    backgroundColor: [
                        'rgba(59, 130, 246, 0.8)',
                        'rgba(34, 197, 94, 0.8)',
                        'rgba(168, 85, 247, 0.8)'
                    ]
                }]
            },
            options: {
                responsive: true
            }
        });
    }
}

function applyFilters() {
    const filter = {
        startDate: document.getElementById('startDate').value,
        endDate: document.getElementById('endDate').value,
        period: document.getElementById('period').value
    };
    
    fetch('/analytics/api/dashboard', {
        method: 'POST',
        headers: {
            'Content-Type': 'application/json',
        },
        body: JSON.stringify(filter)
    })
    .then(response => response.json())
    .then(data => {
        if (data.success) {
            window.analyticsData = data.data;
            // Destruir charts existentes
            Object.values(charts).forEach(chart => chart.destroy());
            charts = {};
            // Recrear charts
            initializeCharts();
            // Actualizar métricas
            updateMetrics(data.data);
        }
    })
    .catch(error => {
        console.error('Error:', error);
        alert('Error al aplicar filtros');
    });
}

function updateMetrics(data) {
    if (data.productivity) {
        document.getElementById('totalEmails').textContent = data.productivity.totalEmailsProcessed || 0;
        document.getElementById('totalReplies').textContent = data.productivity.totalRepliesGenerated || 0;
        document.getElementById('timeSaved').textContent = formatTimeSpan(data.productivity.totalTimeSaved);
        document.getElementById('productivityScore').textContent = (data.productivity.productivityScore || 0).toFixed(1);
    }
    
    if (data.automation) {
        document.getElementById('activeRules').textContent = data.automation.totalRulesActive || 0;
        document.getElementById('successfulExecutions').textContent = data.automation.successfulExecutions || 0;
        document.getElementById('successRate').textContent = (data.automation.successRate || 0).toFixed(1) + '%';
    }
    
    if (data.ai) {
        document.getElementById('modelsTrained').textContent = data.ai.totalModelsTrained || 0;
        document.getElementById('totalPredictions').textContent = data.ai.totalPredictions || 0;
        document.getElementById('avgAccuracy').textContent = ((data.ai.averageAccuracy || 0) * 100).toFixed(1) + '%';
    }
}

function formatTimeSpan(seconds) {
    if (!seconds) return '0h';
    const hours = Math.floor(seconds / 3600);
    const minutes = Math.floor((seconds % 3600) / 60);
    return `${hours}h ${minutes}m`;
}

function comparePeriods() {
    const request = {
        period1Start: document.getElementById('period1Start').value,
        period1End: document.getElementById('period1End').value,
        period2Start: document.getElementById('period2Start').value,
        period2End: document.getElementById('period2End').value
    };
    
    fetch('/analytics/api/compare', {
        method: 'POST',
        headers: {
            'Content-Type': 'application/json',
        },
        body: JSON.stringify(request)
    })
    .then(response => response.json())
    .then(data => {
        if (data.success) {
            displayComparisonResults(data.results);
        }
    })
    .catch(error => {
        console.error('Error:', error);
        alert('Error al comparar períodos');
    });
}

function displayComparisonResults(results) {
    const container = document.getElementById('comparisonResults');
    container.innerHTML = results.map(r => `
        <div class="bg-white rounded-lg p-4 mb-3">
            <h4 class="font-semibold text-gray-900 mb-2">${r.metric}</h4>
            <div class="grid grid-cols-3 gap-4">
                <div>
                    <p class="text-sm text-gray-600">Período 1</p>
                    <p class="text-lg font-bold">${r.period1Value.toFixed(2)}</p>
                </div>
                <div>
                    <p class="text-sm text-gray-600">Período 2</p>
                    <p class="text-lg font-bold">${r.period2Value.toFixed(2)}</p>
                </div>
                <div>
                    <p class="text-sm text-gray-600">Cambio</p>
                    <p class="text-lg font-bold ${r.trend === 'up' ? 'text-green-600' : r.trend === 'down' ? 'text-red-600' : 'text-gray-600'}">
                        ${r.changePercent > 0 ? '+' : ''}${r.changePercent.toFixed(1)}%
                    </p>
                </div>
            </div>
        </div>
    `).join('');
}

function exportData(format) {
    const filter = {
        startDate: document.getElementById('startDate').value,
        endDate: document.getElementById('endDate').value,
        period: document.getElementById('period').value
    };
    
    fetch('/analytics/api/export', {
        method: 'POST',
        headers: {
            'Content-Type': 'application/json',
        },
        body: JSON.stringify({
            format: format,
            filter: filter
        })
    })
    .then(response => response.blob())
    .then(blob => {
        const url = window.URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = `analytics_${new Date().toISOString().split('T')[0]}.${format}`;
        document.body.appendChild(a);
        a.click();
        document.body.removeChild(a);
        window.URL.revokeObjectURL(url);
    })
    .catch(error => {
        console.error('Error:', error);
        alert('Error al exportar datos');
    });
}

function loadAlerts() {
    fetch('/analytics/api/alerts')
        .then(response => response.json())
        .then(data => {
            if (data.success) {
                displayAlerts(data.alerts);
            }
        })
        .catch(error => {
            console.error('Error:', error);
        });
}

function displayAlerts(alerts) {
    const container = document.getElementById('alertsList');
    if (alerts.length === 0) {
        container.innerHTML = '<p class="text-gray-600">No hay alertas configuradas</p>';
        return;
    }
    
    container.innerHTML = alerts.map(alert => `
        <div class="bg-white border border-gray-200 rounded-lg p-4">
            <div class="flex items-center justify-between">
                <div>
                    <h4 class="font-semibold text-gray-900">${alert.metricName}</h4>
                    <p class="text-sm text-gray-600">${alert.condition} ${alert.threshold}</p>
                    <p class="text-xs text-gray-500">Activada ${alert.triggerCount} veces</p>
                </div>
                <div class="flex items-center gap-2">
                    <span class="px-2 py-1 rounded text-xs ${alert.isActive ? 'bg-green-100 text-green-800' : 'bg-gray-100 text-gray-800'}">
                        ${alert.isActive ? 'Activa' : 'Inactiva'}
                    </span>
                    <button onclick="deleteAlert(${alert.id})" class="text-red-600 hover:text-red-800">
                        <i class="fas fa-trash"></i>
                    </button>
                </div>
            </div>
        </div>
    `).join('');
}

function showCreateAlertModal() {
    // Implementar modal para crear alerta
    alert('Funcionalidad de crear alerta próximamente');
}

function deleteAlert(alertId) {
    if (!confirm('¿Estás seguro de que deseas eliminar esta alerta?')) {
        return;
    }
    
    fetch(`/analytics/api/alerts/${alertId}`, {
        method: 'DELETE'
    })
    .then(response => response.json())
    .then(data => {
        if (data.success) {
            loadAlerts();
        }
    })
    .catch(error => {
        console.error('Error:', error);
        alert('Error al eliminar alerta');
    });
}

