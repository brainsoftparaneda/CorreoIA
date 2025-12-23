// Dashboard JavaScript
let activityChart = null;
let emailTypeChart = null;
let replyToneChart = null;
let currentPeriod = 'week';
let chartType = 'line'; // 'line' or 'bar'

// Inicializar dashboard
document.addEventListener('DOMContentLoaded', function() {
    initializeDashboard();
    
    // Event listener para filtro de período
    const periodFilter = document.getElementById('periodFilter');
    if (periodFilter) {
        periodFilter.addEventListener('change', function() {
            currentPeriod = this.value;
            loadMetrics();
        });
    }
});

function initializeDashboard() {
    loadMetrics();
}

async function loadMetrics() {
    try {
        showLoading();
        
        const response = await fetch(`/api/dashboard/metrics?period=${currentPeriod}`);
        if (!response.ok) {
            if (response.status === 401) {
                window.location.href = '/auth/login';
                return;
            }
            throw new Error('Error al cargar métricas');
        }
        
        const metrics = await response.json();
        updateMetrics(metrics);
        await loadCharts(metrics);
        
        hideLoading();
    } catch (error) {
        console.error('Error cargando métricas:', error);
        hideLoading();
        showError('Error al cargar las métricas. Por favor, intenta nuevamente.');
    }
}

function updateMetrics(metrics) {
    // Actualizar tarjetas de métricas
    document.getElementById('totalEmails').textContent = formatNumber(metrics.totalEmailsProcessed || 0);
    document.getElementById('totalReplies').textContent = formatNumber(metrics.totalRepliesGenerated || 0);
    document.getElementById('timeSaved').textContent = formatHours(metrics.totalTimeSavedHours || 0);
    document.getElementById('avgResponseTime').textContent = formatMinutes(metrics.averageResponseTimeMinutes || 0);
    
    document.getElementById('emailsToday').textContent = formatNumber(metrics.emailsToday || 0);
    document.getElementById('repliesToday').textContent = formatNumber(metrics.repliesToday || 0);
}

async function loadCharts(metrics) {
    // Cargar métricas diarias para el gráfico de actividad
    const dailyResponse = await fetch(`/api/dashboard/daily-metrics?days=${getDaysForPeriod(currentPeriod)}`);
    const dailyMetrics = dailyResponse.ok ? await dailyResponse.json() : [];
    
    // Cargar distribuciones
    const emailDistResponse = await fetch(`/api/dashboard/email-distribution?period=${currentPeriod}`);
    const emailDistribution = emailDistResponse.ok ? await emailDistResponse.json() : [];
    
    const replyDistResponse = await fetch(`/api/dashboard/reply-distribution?period=${currentPeriod}`);
    const replyDistribution = replyDistResponse.ok ? await replyDistResponse.json() : [];
    
    // Crear gráficos
    createActivityChart(dailyMetrics);
    createEmailTypeChart(emailDistribution);
    createReplyToneChart(replyDistribution);
}

function createActivityChart(data) {
    const ctx = document.getElementById('activityChart');
    if (!ctx) return;
    
    if (activityChart) {
        activityChart.destroy();
    }
    
    const labels = data.map(d => formatDate(d.date));
    const emailsData = data.map(d => d.emailsProcessed || 0);
    const repliesData = data.map(d => d.repliesGenerated || 0);
    
    activityChart = new Chart(ctx, {
        type: chartType,
        data: {
            labels: labels,
            datasets: [
                {
                    label: 'Emails Procesados',
                    data: emailsData,
                    borderColor: 'rgb(37, 99, 235)',
                    backgroundColor: 'rgba(37, 99, 235, 0.1)',
                    tension: 0.4,
                    fill: true
                },
                {
                    label: 'Respuestas Generadas',
                    data: repliesData,
                    borderColor: 'rgb(34, 197, 94)',
                    backgroundColor: 'rgba(34, 197, 94, 0.1)',
                    tension: 0.4,
                    fill: true
                }
            ]
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            plugins: {
                legend: {
                    position: 'top',
                },
                tooltip: {
                    mode: 'index',
                    intersect: false,
                }
            },
            scales: {
                y: {
                    beginAtZero: true,
                    ticks: {
                        stepSize: 1
                    }
                }
            }
        }
    });
}

function createEmailTypeChart(data) {
    const ctx = document.getElementById('emailTypeChart');
    if (!ctx) return;
    
    if (emailTypeChart) {
        emailTypeChart.destroy();
    }
    
    const labels = data.map(d => d.type);
    const values = data.map(d => d.count || 0);
    const colors = [
        'rgba(37, 99, 235, 0.8)',
        'rgba(34, 197, 94, 0.8)',
        'rgba(251, 191, 36, 0.8)',
        'rgba(239, 68, 68, 0.8)',
        'rgba(168, 85, 247, 0.8)'
    ];
    
    emailTypeChart = new Chart(ctx, {
        type: 'doughnut',
        data: {
            labels: labels,
            datasets: [{
                data: values,
                backgroundColor: colors.slice(0, labels.length),
                borderWidth: 2,
                borderColor: '#fff'
            }]
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            plugins: {
                legend: {
                    position: 'bottom',
                },
                tooltip: {
                    callbacks: {
                        label: function(context) {
                            const label = context.label || '';
                            const value = context.parsed || 0;
                            const total = context.dataset.data.reduce((a, b) => a + b, 0);
                            const percentage = total > 0 ? ((value / total) * 100).toFixed(1) : 0;
                            return `${label}: ${value} (${percentage}%)`;
                        }
                    }
                }
            }
        }
    });
}

function createReplyToneChart(data) {
    const ctx = document.getElementById('replyToneChart');
    if (!ctx) return;
    
    if (replyToneChart) {
        replyToneChart.destroy();
    }
    
    const labels = data.map(d => d.tone);
    const values = data.map(d => d.count || 0);
    const colors = [
        'rgba(37, 99, 235, 0.8)',
        'rgba(34, 197, 94, 0.8)',
        'rgba(251, 191, 36, 0.8)',
        'rgba(239, 68, 68, 0.8)'
    ];
    
    replyToneChart = new Chart(ctx, {
        type: 'bar',
        data: {
            labels: labels,
            datasets: [{
                label: 'Cantidad',
                data: values,
                backgroundColor: colors.slice(0, labels.length),
                borderColor: colors.slice(0, labels.length),
                borderWidth: 1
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
                            const value = context.parsed.y || 0;
                            const total = context.dataset.data.reduce((a, b) => a + b, 0);
                            const percentage = total > 0 ? ((value / total) * 100).toFixed(1) : 0;
                            return `Cantidad: ${value} (${percentage}%)`;
                        }
                    }
                }
            },
            scales: {
                y: {
                    beginAtZero: true,
                    ticks: {
                        stepSize: 1
                    }
                }
            }
        }
    });
}

function toggleChartType(chartName) {
    if (chartName === 'activity') {
        chartType = chartType === 'line' ? 'bar' : 'line';
        loadMetrics();
    }
}

function getDaysForPeriod(period) {
    switch(period) {
        case 'day': return 1;
        case 'week': return 7;
        case 'month': return 30;
        case 'year': return 365;
        default: return 7;
    }
}

function formatNumber(num) {
    return new Intl.NumberFormat('es-ES').format(num);
}

function formatHours(hours) {
    if (hours < 1) {
        return `${Math.round(hours * 60)}m`;
    }
    return `${hours}h`;
}

function formatMinutes(minutes) {
    if (minutes < 1) {
        return '<1m';
    }
    return `${Math.round(minutes)}m`;
}

function formatDate(dateString) {
    const date = new Date(dateString);
    return date.toLocaleDateString('es-ES', { 
        month: 'short', 
        day: 'numeric' 
    });
}

function showLoading() {
    document.getElementById('loadingState').classList.remove('hidden');
    document.getElementById('dashboardContent').classList.add('hidden');
}

function hideLoading() {
    document.getElementById('loadingState').classList.add('hidden');
    document.getElementById('dashboardContent').classList.remove('hidden');
}

function showError(message) {
    // Crear o actualizar mensaje de error
    let errorDiv = document.getElementById('errorMessage');
    if (!errorDiv) {
        errorDiv = document.createElement('div');
        errorDiv.id = 'errorMessage';
        errorDiv.className = 'mb-4 bg-red-50 border-l-4 border-red-400 p-4 rounded-r-lg';
        document.querySelector('.max-w-7xl').insertBefore(errorDiv, document.querySelector('.max-w-7xl').firstChild);
    }
    errorDiv.innerHTML = `
        <div class="flex items-center">
            <i class="fas fa-exclamation-triangle text-red-600 mr-3"></i>
            <p class="text-red-700">${message}</p>
        </div>
    `;
    errorDiv.classList.remove('hidden');
    
    // Ocultar después de 5 segundos
    setTimeout(() => {
        errorDiv.classList.add('hidden');
    }, 5000);
}

