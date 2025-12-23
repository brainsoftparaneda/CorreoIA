// Funciones helper para modales y UI (reemplazo de Bootstrap Modal)
function showModal(modalId) {
    const modal = document.getElementById(modalId);
    if (modal) {
        modal.classList.remove('hidden');
        modal.classList.add('flex');
    }
}

function hideModal(modalId) {
    const modal = document.getElementById(modalId);
    if (modal) {
        modal.classList.add('hidden');
        modal.classList.remove('flex');
    }
}

function getModalInstance(modalId) {
    return {
        show: () => showModal(modalId),
        hide: () => hideModal(modalId)
    };
}

// Funciones para dropdowns
function toggleFilterDropdown() {
    const dropdown = document.getElementById('filterDropdown');
    const sortDropdown = document.getElementById('sortDropdown');
    if (sortDropdown) sortDropdown.classList.add('hidden');
    if (dropdown) dropdown.classList.toggle('hidden');
}

function toggleSortDropdown() {
    const dropdown = document.getElementById('sortDropdown');
    const filterDropdown = document.getElementById('filterDropdown');
    if (filterDropdown) filterDropdown.classList.add('hidden');
    if (dropdown) dropdown.classList.toggle('hidden');
}

// Funciones para modales específicos
function openComposeModal() {
    const modal = document.getElementById('composeModal');
    if (modal) {
        modal.classList.remove('hidden');
        modal.classList.add('flex');
    }
}

function closeComposeModal() {
    const modal = document.getElementById('composeModal');
    if (modal) {
        modal.classList.add('hidden');
        modal.classList.remove('flex');
    }
}

function closeAIReplyModal() {
    const modal = document.getElementById('aiReplyModal');
    if (modal) {
        modal.classList.add('hidden');
        modal.classList.remove('flex');
    }
}

function openAIReplyModal() {
    const modal = document.getElementById('aiReplyModal');
    if (modal) {
        modal.classList.remove('hidden');
        modal.classList.add('flex');
    }
}

// Función para mostrar notificaciones
function showNotification(message, type = 'info') {
    const colorMap = {
        'success': { bg: 'bg-green-50', border: 'border-green-400', text: 'text-green-700', icon: 'text-green-600', iconName: 'check-circle' },
        'warning': { bg: 'bg-yellow-50', border: 'border-yellow-400', text: 'text-yellow-700', icon: 'text-yellow-600', iconName: 'exclamation-triangle' },
        'danger': { bg: 'bg-red-50', border: 'border-red-400', text: 'text-red-700', icon: 'text-red-600', iconName: 'times-circle' },
        'info': { bg: 'bg-blue-50', border: 'border-blue-400', text: 'text-blue-700', icon: 'text-blue-600', iconName: 'info-circle' }
    };
    
    const colors = colorMap[type] || colorMap['info'];
    
    const alert = document.createElement('div');
    alert.className = `fixed top-5 right-5 z-50 max-w-md ${colors.bg} ${colors.border} border-l-4 p-4 rounded-r-lg shadow-lg`;
    
    alert.innerHTML = `
        <div class="flex items-center">
            <i class="fas fa-${colors.iconName} ${colors.icon} mr-3 text-lg"></i>
            <div class="flex-1 ${colors.text}">${message}</div>
            <button type="button" class="ml-4 ${colors.text} hover:opacity-75 transition-opacity" onclick="this.parentElement.parentElement.remove()">
                <i class="fas fa-times"></i>
            </button>
        </div>
    `;
    
    document.body.appendChild(alert);
    
    setTimeout(() => {
        if (alert.parentNode) {
            alert.style.opacity = '0';
            alert.style.transition = 'opacity 0.3s';
            setTimeout(() => alert.remove(), 300);
        }
    }, 5000);
}

// Función para escapar HTML
function escapeHtml(text) {
    if (!text) return '';
    const map = {
        '&': '&amp;',
        '<': '&lt;',
        '>': '&gt;',
        '"': '&quot;',
        "'": '&#039;'
    };
    return text.replace(/[&<>"']/g, function(m) { return map[m]; });
}

// Función helper para obtener el API key de la configuración
function getApiKey() {
    return window.inboxConfig?.apiKey || '';
}

// Función helper para agregar API key a los parámetros
function addApiKeyToParams(params) {
    const apiKey = getApiKey();
    if (apiKey) {
        params.append('apiKey', apiKey);
    }
    return params;
}

// Cerrar dropdowns al hacer clic fuera
document.addEventListener('click', function(e) {
    const filterDropdown = document.getElementById('filterDropdown');
    const sortDropdown = document.getElementById('sortDropdown');
    if (filterDropdown && !filterDropdown.contains(e.target) && !e.target.closest('[onclick="toggleFilterDropdown()"]')) {
        filterDropdown.classList.add('hidden');
    }
    if (sortDropdown && !sortDropdown.contains(e.target) && !e.target.closest('[onclick="toggleSortDropdown()"]')) {
        sortDropdown.classList.add('hidden');
    }
});
