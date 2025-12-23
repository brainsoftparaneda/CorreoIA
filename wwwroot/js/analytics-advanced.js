// Advanced Analytics Dashboard JavaScript
let charts = {};
let globalFilters = {
    startDate: null,
    endDate: null,
    period: 'week',
    category: 'all'
};
let comparisonMode = false;
let comparisonData = null;

document.addEventListener('DOMContentLoaded', function() {
    initializeDashboard();
    setupEventListeners();
    loadSparklines();
});

function initializeDashboard() {
    if (!window.analyticsData) {
        loadDashboardData();
        return;
    }
    
    createAllCharts();
    updateMetrics();
    loadDetailedTable();
}

function setupEventListeners() {
    // Persistir filtros en localStorage
    loadFiltersFromStorage();
    
    // Auto-aplicar filtros cuando cambian
    document.getElementById('startDate')?.addEventListener('change', () => {
        saveFiltersToStorage();
        applyGlobalFilters();
    });
    
    document.getElementById('endDate')?.addEventListener('change', () => {
        saveFiltersToStorage();
        applyGlobalFilters();
    });
    
    document.getElementById('period')?.addEventListener('change', () => {
        saveFiltersToStorage();
        applyGlobalFilters();
    });
    
    document.getElementById('categoryFilter')?.addEventListener('change', () => {
        saveFiltersToStorage();
        applyGlobalFilters();
    });
    
    // Búsqueda en tabla
    document.getElementById('tableSearch')?.addEventListener('input', filterTable);
}

function loadFiltersFromStorage() {
    const saved = localStorage.getItem('analyticsFilters');
    if (saved) {
        const filters = JSON.parse(saved);
        if (filters.startDate) document.getElementById('startDate').value = filters.startDate;
        if (filters.endDate) document.getElementById('endDate').value = filters.endDate;
        if (filters.period) document.getElementById('period').value = filters.period;
        if (filters.category) document.getElementById('categoryFilter').value = filters.category;
    }
}

function saveFiltersToStorage() {
    const filters = {
        startDate: document.getElementById('startDate').value,
        endDate: document.getElementById('endDate').value,
        period: document.getElementById('period').value,
        category: document.getElementById('categoryFilter').value
    };
    localStorage.setItem('analyticsFilters', JSON.stringify(filters));
}

function applyGlobalFilters() {
    globalFilters = {
        startDate: document.getElementById('startDate').value,
        endDate: document.getElementById('endDate').value,
        period: document.getElementById('period').value,
        category: document.getElementById('categoryFilter').value
    };
    
    loadDashboardData();
}

function resetFilters() {
    const defaultStart = new Date();
    defaultStart.setDate(defaultStart.getDate() - 30);
    
    document.getElementById('startDate').value = defaultStart.toISOString().split('T')[0];
    document.getElementById('endDate').value = new Date().toISOString().split('T')[0];
    document.getElementById('period').value = 'week';
    document.getElementById('categoryFilter').value = 'all';
    
    localStorage.removeItem('analyticsFilters');
    applyGlobalFilters();
}

function loadDashboardData() {
    fetch('/analytics/api/dashboard', {
        method: 'POST',
        headers: {
            'Content-Type': 'application/json',
        },
        body: JSON.stringify(globalFilters)
    })
    .then(response => response.json())
    .then(data => {
        if (data.success) {
            window.analyticsData = data.data;
            destroyAllCharts();
            createAllCharts();
            updateMetrics();
            loadDetailedTable();
            loadSparklines();
        }
    })
    .catch(error => {
        console.error('Error:', error);
    });
}

function createAllCharts() {
    if (!window.analyticsData) return;
    
    const data = window.analyticsData;
    
    // 1. Line Chart - Volumen de Emails (con tooltips interactivos)
    createLineChart('emailVolumeChart', {
        labels: data.emailVolume?.labels?.map(d => formatDate(d)) || [],
        datasets: [{
            label: 'Emails Procesados',
            data: data.emailVolume?.values || [],
            borderColor: 'rgb(59, 130, 246)',
            backgroundColor: 'rgba(59, 130, 246, 0.1)',
            tension: 0.4,
            fill: true,
            pointRadius: 4,
            pointHoverRadius: 6
        }]
    });
    
    // 2. Donut Chart - Distribución de Emails (con etiquetas inteligentes)
    createDonutChart('emailDistributionChart', {
        labels: data.emailDistribution?.labels || [],
        datasets: [{
            data: data.emailDistribution?.values || [],
            backgroundColor: [
                'rgba(59, 130, 246, 0.8)',
                'rgba(34, 197, 94, 0.8)',
                'rgba(168, 85, 247, 0.8)',
                'rgba(251, 146, 60, 0.8)',
                'rgba(239, 68, 68, 0.8)'
            ]
        }]
    });
    
    // 3. Bar Chart Horizontal - Top Reglas
    createHorizontalBarChart('topRulesChart', {
        labels: data.automation?.topRules?.map(r => r.ruleName) || [],
        datasets: [{
            label: 'Tasa de Éxito',
            data: data.automation?.topRules?.map(r => r.successRate) || [],
            backgroundColor: 'rgba(16, 185, 129, 0.8)'
        }]
    });
    
    // 4. Bar Chart Vertical - Generación de Respuestas
    createBarChart('replyGenerationChart', {
        labels: data.replyGeneration?.labels?.map(d => formatDate(d)) || [],
        datasets: [{
            label: 'Respuestas Generadas',
            data: data.replyGeneration?.values || [],
            backgroundColor: 'rgba(34, 197, 94, 0.8)'
        }]
    });
    
    // 5. Pie Chart - Tono de Respuestas (con etiquetas inteligentes)
    createPieChart('replyToneChart', {
        labels: data.replyToneDistribution?.labels || [],
        datasets: [{
            data: data.replyToneDistribution?.values || [],
            backgroundColor: [
                'rgba(59, 130, 246, 0.8)',
                'rgba(34, 197, 94, 0.8)',
                'rgba(168, 85, 247, 0.8)',
                'rgba(251, 146, 60, 0.8)'
            ]
        }]
    });
    
    // 6. Heatmap - Actividad Temporal
    createHeatmap('activityHeatmap', generateHeatmapData());
}

function createLineChart(canvasId, chartData) {
    const ctx = document.getElementById(canvasId);
    if (!ctx) return;
    
    charts[canvasId] = new Chart(ctx, {
        type: 'line',
        data: chartData,
        options: {
            responsive: true,
            maintainAspectRatio: false,
            plugins: {
                legend: {
                    display: true,
                    position: 'top'
                },
                tooltip: {
                    mode: 'index',
                    intersect: false,
                    backgroundColor: 'rgba(0, 0, 0, 0.8)',
                    padding: 12,
                    titleFont: {
                        size: 14,
                        weight: 'bold'
                    },
                    bodyFont: {
                        size: 12
                    },
                    callbacks: {
                        label: function(context) {
                            return `${context.dataset.label}: ${context.parsed.y.toLocaleString()}`;
                        }
                    }
                }
            },
            scales: {
                y: {
                    beginAtZero: true,
                    ticks: {
                        callback: function(value) {
                            return value.toLocaleString();
                        }
                    }
                },
                x: {
                    ticks: {
                        maxRotation: 45,
                        minRotation: 45
                    }
                }
            },
            interaction: {
                mode: 'nearest',
                axis: 'x',
                intersect: false
            }
        }
    });
}

function createBarChart(canvasId, chartData) {
    const ctx = document.getElementById(canvasId);
    if (!ctx) return;
    
    charts[canvasId] = new Chart(ctx, {
        type: 'bar',
        data: chartData,
        options: {
            responsive: true,
            maintainAspectRatio: false,
            plugins: {
                legend: {
                    display: false
                },
                tooltip: {
                    backgroundColor: 'rgba(0, 0, 0, 0.8)',
                    padding: 12,
                    callbacks: {
                        label: function(context) {
                            return `${context.dataset.label}: ${context.parsed.y.toLocaleString()}`;
                        }
                    }
                }
            },
            scales: {
                y: {
                    beginAtZero: true
                }
            }
        }
    });
}

function createHorizontalBarChart(canvasId, chartData) {
    const ctx = document.getElementById(canvasId);
    if (!ctx) return;
    
    charts[canvasId] = new Chart(ctx, {
        type: 'bar',
        data: chartData,
        options: {
            indexAxis: 'y',
            responsive: true,
            maintainAspectRatio: false,
            plugins: {
                legend: {
                    display: false
                },
                tooltip: {
                    backgroundColor: 'rgba(0, 0, 0, 0.8)',
                    padding: 12,
                    callbacks: {
                        label: function(context) {
                            return `${context.dataset.label}: ${(context.parsed.x * 100).toFixed(1)}%`;
                        }
                    }
                }
            },
            scales: {
                x: {
                    beginAtZero: true,
                    max: 1,
                    ticks: {
                        callback: function(value) {
                            return (value * 100).toFixed(0) + '%';
                        }
                    }
                }
            }
        }
    });
}

function createDonutChart(canvasId, chartData) {
    const ctx = document.getElementById(canvasId);
    if (!ctx) return;
    
    const total = chartData.datasets[0].data.reduce((a, b) => a + b, 0);
    
    charts[canvasId] = new Chart(ctx, {
        type: 'doughnut',
        data: chartData,
        options: {
            responsive: true,
            maintainAspectRatio: false,
            plugins: {
                legend: {
                    position: 'bottom',
                    labels: {
                        padding: 15,
                        usePointStyle: true,
                        font: {
                            size: 12
                        }
                    }
                },
                tooltip: {
                    backgroundColor: 'rgba(0, 0, 0, 0.8)',
                    padding: 12,
                    callbacks: {
                        label: function(context) {
                            const label = context.label || '';
                            const value = context.parsed || 0;
                            const percentage = total > 0 ? ((value / total) * 100).toFixed(1) : 0;
                            return `${label}: ${value.toLocaleString()} (${percentage}%)`;
                        }
                    }
                }
            },
            cutout: '60%'
        }
    });
}

function createPieChart(canvasId, chartData) {
    const ctx = document.getElementById(canvasId);
    if (!ctx) return;
    
    const total = chartData.datasets[0].data.reduce((a, b) => a + b, 0);
    
    charts[canvasId] = new Chart(ctx, {
        type: 'pie',
        data: chartData,
        options: {
            responsive: true,
            maintainAspectRatio: false,
            plugins: {
                legend: {
                    position: 'bottom',
                    labels: {
                        padding: 15,
                        usePointStyle: true,
                        font: {
                            size: 12
                        }
                    }
                },
                tooltip: {
                    backgroundColor: 'rgba(0, 0, 0, 0.8)',
                    padding: 12,
                    callbacks: {
                        label: function(context) {
                            const label = context.label || '';
                            const value = context.parsed || 0;
                            const percentage = total > 0 ? ((value / total) * 100).toFixed(1) : 0;
                            return `${label}: ${value.toLocaleString()} (${percentage}%)`;
                        }
                    }
                }
            }
        }
    });
}

function createHeatmap(canvasId, heatmapData) {
    const ctx = document.getElementById(canvasId);
    if (!ctx) return;
    
    // Generar datos de ejemplo para el heatmap
    const days = ['Lun', 'Mar', 'Mié', 'Jue', 'Vie', 'Sáb', 'Dom'];
    const hours = Array.from({ length: 24 }, (_, i) => i);
    
    const data = {
        labels: days,
        datasets: hours.map((hour, hourIndex) => ({
            label: `${hour}:00`,
            data: days.map((day, dayIndex) => ({
                x: dayIndex,
                y: hourIndex,
                v: Math.floor(Math.random() * 100)
            }))
        }))
    };
    
    // Usar Chart.js con plugin de heatmap o implementación personalizada
    charts[canvasId] = new Chart(ctx, {
        type: 'bar',
        data: {
            labels: days,
            datasets: [{
                label: 'Actividad',
                data: days.map(() => Math.floor(Math.random() * 100)),
                backgroundColor: (context) => {
                    const value = context.parsed.y;
                    const alpha = value / 100;
                    return `rgba(59, 130, 246, ${alpha})`;
                }
            }]
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            plugins: {
                legend: {
                    display: false
                },
                tooltip: {
                    callbacks: {
                        label: function(context) {
                            return `Actividad: ${context.parsed.y}`;
                        }
                    }
                }
            },
            scales: {
                y: {
                    beginAtZero: true,
                    max: 100
                }
            }
        }
    });
}

function generateHeatmapData() {
    // Generar datos simulados para el heatmap
    const days = ['Lun', 'Mar', 'Mié', 'Jue', 'Vie', 'Sáb', 'Dom'];
    const hours = Array.from({ length: 24 }, (_, i) => i);
    
    return {
        labels: days,
        datasets: hours.map(hour => ({
            label: `${hour}:00`,
            data: days.map(() => Math.floor(Math.random() * 100))
        }))
    };
}

function loadSparklines() {
    if (typeof jQuery === 'undefined' || typeof jQuery.fn.sparkline === 'undefined') {
        console.warn('Sparkline library not loaded');
        return;
    }
    
    // Generar datos de tendencia para sparklines
    const generateTrendData = () => {
        return Array.from({ length: 7 }, () => Math.floor(Math.random() * 100));
    };
    
    $('#emailsSparkline').sparkline(generateTrendData(), {
        type: 'line',
        width: '80px',
        height: '30px',
        lineColor: '#3b82f6',
        fillColor: false,
        spotColor: '#3b82f6',
        minSpotColor: '#3b82f6',
        maxSpotColor: '#3b82f6'
    });
    
    $('#repliesSparkline').sparkline(generateTrendData(), {
        type: 'line',
        width: '80px',
        height: '30px',
        lineColor: '#22c55e',
        fillColor: false
    });
    
    $('#timeSavedSparkline').sparkline(generateTrendData(), {
        type: 'line',
        width: '80px',
        height: '30px',
        lineColor: '#a855f7',
        fillColor: false
    });
    
    $('#productivitySparkline').sparkline(generateTrendData(), {
        type: 'line',
        width: '80px',
        height: '30px',
        lineColor: '#f97316',
        fillColor: false
    });
}

function updateMetrics() {
    if (!window.analyticsData) return;
    
    const data = window.analyticsData;
    
    if (data.productivity) {
        document.getElementById('totalEmails').textContent = 
            (data.productivity.totalEmailsProcessed || 0).toLocaleString();
        document.getElementById('totalReplies').textContent = 
            (data.productivity.totalRepliesGenerated || 0).toLocaleString();
        document.getElementById('timeSaved').textContent = 
            formatTimeSpan(data.productivity.totalTimeSaved);
        document.getElementById('productivityScore').textContent = 
            (data.productivity.productivityScore || 0).toFixed(1);
        
        // Actualizar cambios porcentuales
        updateChangeIndicators(data.productivity.trends || []);
    }
}

function updateChangeIndicators(trends) {
    trends.forEach(trend => {
        const changeElement = document.getElementById(`${trend.metric.toLowerCase()}Change`);
        if (changeElement) {
            const sign = trend.changePercent >= 0 ? '+' : '';
            const color = trend.trend === 'up' ? 'text-green-600' : 
                         trend.trend === 'down' ? 'text-red-600' : 'text-gray-600';
            changeElement.textContent = `${sign}${trend.changePercent.toFixed(1)}%`;
            changeElement.className = `font-semibold ${color}`;
        }
    });
}

function loadDetailedTable() {
    if (!window.analyticsData) return;
    
    const data = window.analyticsData;
    const tableBody = document.getElementById('detailedTableBody');
    
    if (!data.emailVolume || !data.emailVolume.labels) {
        tableBody.innerHTML = '<tr><td colspan="5" class="px-4 py-8 text-center text-gray-500">No hay datos disponibles</td></tr>';
        return;
    }
    
    const rows = data.emailVolume.labels.map((date, index) => {
        const emails = data.emailVolume.values[index] || 0;
        const replies = data.replyGeneration?.values[index] || 0;
        const timeSaved = data.timeSaved?.values[index] || 0;
        
        return `
            <tr class="hover:bg-gray-50 transition-colors">
                <td class="px-4 py-3 text-sm text-gray-900">${formatDate(date)}</td>
                <td class="px-4 py-3 text-sm text-gray-700">${emails.toLocaleString()}</td>
                <td class="px-4 py-3 text-sm text-gray-700">${replies.toLocaleString()}</td>
                <td class="px-4 py-3 text-sm text-gray-700">${formatTimeSpan(timeSaved)}</td>
                <td class="px-4 py-3">
                    <div class="sparkline-mini" data-values="${[emails, replies, timeSaved].join(',')}"></div>
                </td>
            </tr>
        `;
    }).join('');
    
    tableBody.innerHTML = rows;
    
    // Inicializar sparklines en la tabla
    $('.sparkline-mini').each(function() {
        const values = $(this).data('values').split(',').map(v => parseFloat(v));
        $(this).sparkline(values, {
            type: 'line',
            width: '100px',
            height: '20px',
            lineColor: '#3b82f6',
            fillColor: false
        });
    });
}

function filterTable() {
    const searchTerm = document.getElementById('tableSearch').value.toLowerCase();
    const rows = document.querySelectorAll('#detailedTableBody tr');
    
    rows.forEach(row => {
        const text = row.textContent.toLowerCase();
        row.style.display = text.includes(searchTerm) ? '' : 'none';
    });
}

function toggleComparisonMode() {
    comparisonMode = !comparisonMode;
    const btn = document.getElementById('comparisonModeBtn');
    const filters = document.getElementById('comparisonFilters');
    
    if (comparisonMode) {
        btn.classList.add('bg-primary-600', 'text-white');
        btn.classList.remove('border-gray-300');
        filters.classList.remove('hidden');
    } else {
        btn.classList.remove('bg-primary-600', 'text-white');
        btn.classList.add('border-gray-300');
        filters.classList.add('hidden');
        document.getElementById('comparisonCard').classList.add('hidden');
    }
}

function applyComparison() {
    const period1Start = document.getElementById('period1Start').value;
    const period1End = document.getElementById('period1End').value;
    const period2Start = document.getElementById('period2Start').value;
    const period2End = document.getElementById('period2End').value;
    
    if (!period1Start || !period1End || !period2Start || !period2End) {
        alert('Por favor, completa todos los campos de comparación');
        return;
    }
    
    fetch('/analytics/api/compare', {
        method: 'POST',
        headers: {
            'Content-Type': 'application/json',
        },
        body: JSON.stringify({
            period1Start,
            period1End,
            period2Start,
            period2End
        })
    })
    .then(response => response.json())
    .then(data => {
        if (data.success) {
            comparisonData = data.results;
            displayComparison();
        }
    })
    .catch(error => {
        console.error('Error:', error);
        alert('Error al comparar períodos');
    });
}

function displayComparison() {
    const card = document.getElementById('comparisonCard');
    card.classList.remove('hidden');
    
    // Crear gráficos de comparación
    // Implementar visualización lado a lado
}

function closeComparison() {
    document.getElementById('comparisonCard').classList.add('hidden');
}

function toggleChartType(canvasId) {
    const chart = charts[canvasId];
    if (!chart) return;
    
    const currentType = chart.config.type;
    const newType = currentType === 'line' ? 'bar' : 'line';
    
    chart.config.type = newType;
    chart.update();
}

function exportChart(canvasId) {
    const chart = charts[canvasId];
    if (!chart) return;
    
    const url = chart.toBase64Image();
    const a = document.createElement('a');
    a.href = url;
    a.download = `${canvasId}_${new Date().toISOString().split('T')[0]}.png`;
    a.click();
}

function exportTable() {
    // Implementar exportación de tabla
    alert('Exportación de tabla próximamente');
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

function destroyAllCharts() {
    Object.values(charts).forEach(chart => {
        if (chart && typeof chart.destroy === 'function') {
            chart.destroy();
        }
    });
    charts = {};
}

function formatDate(date) {
    if (!date) return '';
    const d = new Date(date);
    return d.toLocaleDateString('es-ES', { day: '2-digit', month: 'short' });
}

function formatTimeSpan(seconds) {
    if (!seconds) return '0h';
    const hours = Math.floor(seconds / 3600);
    const minutes = Math.floor((seconds % 3600) / 60);
    return `${hours}h ${minutes}m`;
}

