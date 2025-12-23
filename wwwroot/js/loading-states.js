// Loading States JavaScript
let loadingStack = [];
let progressiveLoaderInterval = null;

// Skeleton Screens
function showSkeleton(containerId, type = 'card') {
    const container = document.getElementById(containerId);
    if (!container) return;
    
    const skeleton = document.getElementById('skeletonContainer');
    if (!skeleton) return;
    
    const skeletonClone = skeleton.cloneNode(true);
    skeletonClone.id = `skeleton-${containerId}`;
    skeletonClone.classList.remove('hidden');
    
    container.innerHTML = '';
    container.appendChild(skeletonClone);
}

function hideSkeleton(containerId) {
    const skeleton = document.getElementById(`skeleton-${containerId}`);
    if (skeleton) {
        skeleton.remove();
    }
}

// Loading Spinner
function showLoadingSpinner(message = 'Cargando...') {
    const spinner = document.getElementById('loadingSpinner');
    const spinnerText = document.getElementById('loadingSpinnerText');
    
    if (spinner) {
        spinner.classList.remove('hidden');
        if (spinnerText) {
            spinnerText.textContent = message;
        }
        loadingStack.push('spinner');
    }
}

function hideLoadingSpinner() {
    const spinner = document.getElementById('loadingSpinner');
    if (spinner && loadingStack.includes('spinner')) {
        spinner.classList.add('hidden');
        loadingStack = loadingStack.filter(item => item !== 'spinner');
    }
}

// Inline Spinner
function showInlineSpinner(elementId, message = 'Cargando...') {
    const element = document.getElementById(elementId);
    if (!element) return;
    
    const spinner = document.getElementById('inlineSpinner');
    if (!spinner) return;
    
    const spinnerClone = spinner.cloneNode(true);
    spinnerClone.id = `inline-spinner-${elementId}`;
    spinnerClone.classList.remove('hidden');
    
    const spinnerText = spinnerClone.querySelector('#inlineSpinnerText');
    if (spinnerText) {
        spinnerText.textContent = message;
        spinnerText.id = `inline-spinner-text-${elementId}`;
    }
    
    element.innerHTML = '';
    element.appendChild(spinnerClone);
}

function hideInlineSpinner(elementId) {
    const spinner = document.getElementById(`inline-spinner-${elementId}`);
    if (spinner) {
        spinner.remove();
    }
}

// Button Loading State
function setButtonLoading(buttonId, loading = true) {
    const button = typeof buttonId === 'string' ? document.getElementById(buttonId) : buttonId;
    if (!button) return;
    
    if (loading) {
        const originalContent = button.innerHTML;
        button.dataset.originalContent = originalContent;
        button.disabled = true;
        
        const loadingTemplate = document.getElementById('buttonLoading');
        if (loadingTemplate) {
            button.innerHTML = loadingTemplate.innerHTML;
        } else {
            button.innerHTML = `
                <div class="flex items-center">
                    <div class="relative w-4 h-4 mr-2">
                        <div class="absolute inset-0 border-2 border-white border-opacity-30 rounded-full"></div>
                        <div class="absolute inset-0 border-2 border-white rounded-full border-t-transparent animate-spin"></div>
                    </div>
                    <span>Procesando...</span>
                </div>
            `;
        }
    } else {
        button.disabled = false;
        if (button.dataset.originalContent) {
            button.innerHTML = button.dataset.originalContent;
            delete button.dataset.originalContent;
        }
    }
}

// Error State
function showError(title, message, retryCallback = null) {
    const errorState = document.getElementById('errorState');
    const errorTitle = document.getElementById('errorTitle');
    const errorMessage = document.getElementById('errorMessage');
    
    if (!errorState) return;
    
    if (errorTitle) errorTitle.textContent = title;
    if (errorMessage) errorMessage.textContent = message;
    
    errorState.classList.remove('hidden');
    
    // Configurar callback de retry
    if (retryCallback) {
        window.retryAction = retryCallback;
    }
    
    // Auto-ocultar después de 10 segundos
    setTimeout(() => {
        if (errorState && !errorState.classList.contains('hidden')) {
            dismissError();
        }
    }, 10000);
}

function dismissError() {
    const errorState = document.getElementById('errorState');
    if (errorState) {
        errorState.classList.add('hidden');
    }
    window.retryAction = null;
}

function retryAction() {
    if (window.retryAction && typeof window.retryAction === 'function') {
        window.retryAction();
    }
    dismissError();
}

// Empty State
function showEmptyState(containerId, title, message, actionText = 'Crear Nuevo', actionCallback = null) {
    const container = document.getElementById(containerId);
    if (!container) return;
    
    const emptyState = document.getElementById('emptyState');
    if (!emptyState) return;
    
    const emptyClone = emptyState.cloneNode(true);
    emptyClone.id = `empty-${containerId}`;
    emptyClone.classList.remove('hidden');
    
    const emptyTitle = emptyClone.querySelector('#emptyTitle');
    const emptyMessage = emptyClone.querySelector('#emptyMessage');
    const emptyButton = emptyClone.querySelector('button');
    
    if (emptyTitle) emptyTitle.textContent = title;
    if (emptyMessage) emptyMessage.textContent = message;
    if (emptyButton) {
        emptyButton.innerHTML = `<i class="fas fa-plus mr-2"></i>${actionText}`;
        if (actionCallback) {
            emptyButton.onclick = actionCallback;
        }
    }
    
    container.innerHTML = '';
    container.appendChild(emptyClone);
}

function hideEmptyState(containerId) {
    const emptyState = document.getElementById(`empty-${containerId}`);
    if (emptyState) {
        emptyState.remove();
    }
}

// Progressive Loading
function startProgressiveLoader() {
    const loader = document.getElementById('progressiveLoader');
    const bar = document.getElementById('progressiveBar');
    
    if (!loader || !bar) return;
    
    loader.classList.remove('hidden');
    bar.style.width = '0%';
    
    let progress = 0;
    const interval = setInterval(() => {
        progress += Math.random() * 15;
        if (progress > 90) {
            progress = 90; // No completar hasta que se llame stopProgressiveLoader
        }
        bar.style.width = `${progress}%`;
    }, 200);
    
    progressiveLoaderInterval = interval;
}

function stopProgressiveLoader() {
    const loader = document.getElementById('progressiveLoader');
    const bar = document.getElementById('progressiveBar');
    
    if (progressiveLoaderInterval) {
        clearInterval(progressiveLoaderInterval);
        progressiveLoaderInterval = null;
    }
    
    if (bar) {
        bar.style.width = '100%';
        setTimeout(() => {
            if (loader) {
                loader.classList.add('hidden');
            }
            if (bar) {
                bar.style.width = '0%';
            }
        }, 300);
    }
}

// Progressive Loading de Componentes
function loadComponentProgressively(components, onComplete = null) {
    let loaded = 0;
    const total = components.length;
    
    components.forEach((component, index) => {
        setTimeout(() => {
            if (typeof component === 'function') {
                component();
            } else if (component.elementId) {
                showSkeleton(component.elementId, component.type || 'card');
                // Simular carga
                setTimeout(() => {
                    hideSkeleton(component.elementId);
                    if (component.onLoad) {
                        component.onLoad();
                    }
                    loaded++;
                    if (loaded === total && onComplete) {
                        onComplete();
                    }
                }, component.delay || 500);
            }
        }, index * 200);
    });
}

// Helper para fetch con loading states
async function fetchWithLoading(url, options = {}, loadingConfig = {}) {
    const {
        showSpinner = true,
        spinnerMessage = 'Cargando...',
        showProgressive = false,
        onProgress = null
    } = loadingConfig;
    
    try {
        if (showSpinner) {
            showLoadingSpinner(spinnerMessage);
        }
        
        if (showProgressive) {
            startProgressiveLoader();
        }
        
        const response = await fetch(url, options);
        
        if (showProgressive && onProgress) {
            onProgress(50);
        }
        
        const data = await response.json();
        
        if (showProgressive) {
            stopProgressiveLoader();
        }
        
        if (showSpinner) {
            hideLoadingSpinner();
        }
        
        return { success: true, data };
    } catch (error) {
        if (showProgressive) {
            stopProgressiveLoader();
        }
        if (showSpinner) {
            hideLoadingSpinner();
        }
        
        showError('Error de Conexión', 'No se pudo conectar con el servidor. Por favor, verifica tu conexión.', () => {
            fetchWithLoading(url, options, loadingConfig);
        });
        
        return { success: false, error: error.message };
    }
}

// Exportar funciones globales
window.showSkeleton = showSkeleton;
window.hideSkeleton = hideSkeleton;
window.showLoadingSpinner = showLoadingSpinner;
window.hideLoadingSpinner = hideLoadingSpinner;
window.showInlineSpinner = showInlineSpinner;
window.hideInlineSpinner = hideInlineSpinner;
window.setButtonLoading = setButtonLoading;
window.showError = showError;
window.dismissError = dismissError;
window.retryAction = retryAction;
window.showEmptyState = showEmptyState;
window.hideEmptyState = hideEmptyState;
window.startProgressiveLoader = startProgressiveLoader;
window.stopProgressiveLoader = stopProgressiveLoader;
window.loadComponentProgressively = loadComponentProgressively;
window.fetchWithLoading = fetchWithLoading;

