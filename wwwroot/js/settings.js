// Settings Page JavaScript
let currentSection = 'profile';

document.addEventListener('DOMContentLoaded', function() {
    // Mostrar sección inicial
    showSection('profile');
    
    // Configurar formularios
    setupFormValidation();
    setupFormSubmissions();
});

function showSection(section) {
    currentSection = section;
    
    // Ocultar todas las secciones
    document.querySelectorAll('.settings-section').forEach(sec => {
        sec.classList.add('hidden');
    });
    
    // Mostrar sección seleccionada
    const targetSection = document.getElementById(`section-${section}`);
    if (targetSection) {
        targetSection.classList.remove('hidden');
    }
    
    // Actualizar navegación
    document.querySelectorAll('.settings-nav-item').forEach(item => {
        item.classList.remove('active');
    });
    
    const navItem = document.querySelector(`[onclick="showSection('${section}')"]`);
    if (navItem) {
        navItem.classList.add('active');
    }
    
    // Scroll al inicio
    window.scrollTo({ top: 0, behavior: 'smooth' });
}

// Validación en Tiempo Real
function setupFormValidation() {
    // Validación de email
    document.getElementById('email')?.addEventListener('blur', function() {
        validateEmail('email');
    });
    
    // Validación de contraseña
    document.getElementById('newPassword')?.addEventListener('input', function() {
        validatePasswordStrength('newPassword');
    });
    
    document.getElementById('confirmPassword')?.addEventListener('blur', function() {
        validatePasswordMatch();
    });
}

function validateField(fieldId) {
    const field = document.getElementById(fieldId);
    const errorElement = document.getElementById(`${fieldId}Error`);
    
    if (!field.value.trim()) {
        showError(fieldId, 'Este campo es requerido');
        return false;
    }
    
    hideError(fieldId);
    return true;
}

function validateEmail(fieldId) {
    const field = document.getElementById(fieldId);
    const errorElement = document.getElementById(`${fieldId}Error`);
    const emailRegex = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
    
    if (!field.value.trim()) {
        showError(fieldId, 'El email es requerido');
        return false;
    }
    
    if (!emailRegex.test(field.value)) {
        showError(fieldId, 'Formato de email inválido');
        return false;
    }
    
    hideError(fieldId);
    return true;
}

function validatePassword(fieldId) {
    const field = document.getElementById(fieldId);
    
    if (!field.value.trim()) {
        showError(fieldId, 'La contraseña es requerida');
        return false;
    }
    
    if (field.value.length < 6) {
        showError(fieldId, 'La contraseña debe tener al menos 6 caracteres');
        return false;
    }
    
    hideError(fieldId);
    return true;
}

function validatePasswordStrength(fieldId) {
    const field = document.getElementById(fieldId);
    const strengthDiv = document.getElementById('passwordStrength');
    const strengthBar = document.getElementById('passwordStrengthBar');
    const strengthText = document.getElementById('passwordStrengthText');
    const requirements = document.getElementById('passwordRequirements');
    
    if (!field.value) {
        strengthDiv.classList.add('hidden');
        return;
    }
    
    strengthDiv.classList.remove('hidden');
    
    let strength = 0;
    const checks = {
        length: field.value.length >= 8,
        uppercase: /[A-Z]/.test(field.value),
        lowercase: /[a-z]/.test(field.value),
        number: /[0-9]/.test(field.value),
        special: /[^A-Za-z0-9]/.test(field.value)
    };
    
    strength = Object.values(checks).filter(Boolean).length;
    
    // Actualizar barra de fuerza
    const percentage = (strength / 5) * 100;
    strengthBar.style.width = `${percentage}%`;
    
    // Colores según fuerza
    if (strength <= 2) {
        strengthBar.className = 'h-full transition-all duration-300 bg-red-500';
        strengthText.textContent = 'Débil';
        strengthText.className = 'text-xs font-medium text-red-600';
    } else if (strength <= 3) {
        strengthBar.className = 'h-full transition-all duration-300 bg-yellow-500';
        strengthText.textContent = 'Media';
        strengthText.className = 'text-xs font-medium text-yellow-600';
    } else {
        strengthBar.className = 'h-full transition-all duration-300 bg-green-500';
        strengthText.textContent = 'Fuerte';
        strengthText.className = 'text-xs font-medium text-green-600';
    }
    
    // Mostrar requisitos
    requirements.innerHTML = `
        <li class="${checks.length ? 'text-green-600' : 'text-gray-600'}">
            <i class="fas ${checks.length ? 'fa-check' : 'fa-times'} mr-1"></i>
            Al menos 8 caracteres
        </li>
        <li class="${checks.uppercase ? 'text-green-600' : 'text-gray-600'}">
            <i class="fas ${checks.uppercase ? 'fa-check' : 'fa-times'} mr-1"></i>
            Una mayúscula
        </li>
        <li class="${checks.lowercase ? 'text-green-600' : 'text-gray-600'}">
            <i class="fas ${checks.lowercase ? 'fa-check' : 'fa-times'} mr-1"></i>
            Una minúscula
        </li>
        <li class="${checks.number ? 'text-green-600' : 'text-gray-600'}">
            <i class="fas ${checks.number ? 'fa-check' : 'fa-times'} mr-1"></i>
            Un número
        </li>
        <li class="${checks.special ? 'text-green-600' : 'text-gray-600'}">
            <i class="fas ${checks.special ? 'fa-check' : 'fa-times'} mr-1"></i>
            Un carácter especial
        </li>
    `;
}

function validatePasswordMatch() {
    const newPassword = document.getElementById('newPassword').value;
    const confirmPassword = document.getElementById('confirmPassword').value;
    
    if (!confirmPassword) {
        showError('confirmPassword', 'Confirma tu contraseña');
        return false;
    }
    
    if (newPassword !== confirmPassword) {
        showError('confirmPassword', 'Las contraseñas no coinciden');
        return false;
    }
    
    hideError('confirmPassword');
    return true;
}

function showError(fieldId, message) {
    const errorElement = document.getElementById(`${fieldId}Error`);
    const field = document.getElementById(fieldId);
    
    if (errorElement) {
        errorElement.textContent = message;
        errorElement.classList.remove('hidden');
    }
    
    if (field) {
        field.classList.add('border-red-500');
        field.classList.remove('border-gray-300');
    }
}

function hideError(fieldId) {
    const errorElement = document.getElementById(`${fieldId}Error`);
    const field = document.getElementById(fieldId);
    
    if (errorElement) {
        errorElement.classList.add('hidden');
    }
    
    if (field) {
        field.classList.remove('border-red-500');
        field.classList.add('border-gray-300');
    }
}

// Preview de Imagen
function previewImage(input, previewId) {
    const preview = document.getElementById(previewId);
    const file = input.files[0];
    
    if (file) {
        if (file.size > 2 * 1024 * 1024) {
            alert('El archivo es demasiado grande. Máximo 2MB.');
            input.value = '';
            return;
        }
        
        const reader = new FileReader();
        reader.onload = function(e) {
            preview.src = e.target.result;
        };
        reader.readAsDataURL(file);
    }
}

// Preview de URL
function previewUrl(inputId, previewId) {
    const input = document.getElementById(inputId);
    const preview = document.getElementById(previewId);
    const previewText = preview.querySelector('p:last-child');
    
    if (input.value) {
        preview.classList.remove('hidden');
        previewText.textContent = input.value;
        
        // Validar URL
        try {
            new URL(input.value);
            preview.classList.remove('border-red-200');
            preview.classList.add('border-green-200');
        } catch {
            preview.classList.remove('border-green-200');
            preview.classList.add('border-red-200');
        }
    } else {
        preview.classList.add('hidden');
    }
}

// Select con Búsqueda
function filterIntegrations(searchTerm) {
    const select = document.getElementById('integrationSelect');
    const dropdown = document.getElementById('integrationDropdown');
    const options = Array.from(select.options);
    
    if (!searchTerm) {
        dropdown.classList.add('hidden');
        return;
    }
    
    dropdown.classList.remove('hidden');
    
    const filtered = options.filter(opt => 
        opt.text.toLowerCase().includes(searchTerm.toLowerCase())
    );
    
    dropdown.innerHTML = filtered.map(opt => `
        <div class="px-4 py-2 hover:bg-gray-100 cursor-pointer" 
             onclick="selectIntegration('${opt.value}')">
            ${opt.text}
        </div>
    `).join('');
}

function selectIntegration(value) {
    document.getElementById('integrationSelect').value = value;
    document.getElementById('integrationSearch').value = '';
    document.getElementById('integrationDropdown').classList.add('hidden');
}

// Sliders
function updateSliderValue(sliderId, valueId, unit) {
    const slider = document.getElementById(sliderId);
    const valueDisplay = document.getElementById(valueId);
    
    if (slider && valueDisplay) {
        valueDisplay.textContent = slider.value + unit;
    }
}

// Formularios
function setupFormSubmissions() {
    document.querySelectorAll('form').forEach(form => {
        form.addEventListener('submit', function(e) {
            e.preventDefault();
            handleFormSubmit(form.id);
        });
    });
}

function handleFormSubmit(formId) {
    const form = document.getElementById(formId);
    
    // Validar formulario antes de enviar
    if (!validateForm(formId)) {
        return;
    }
    
    // Simular envío (en producción, hacer fetch real)
    const submitButton = form.querySelector('button[type="submit"]');
    const originalText = submitButton.innerHTML;
    
    submitButton.disabled = true;
    submitButton.innerHTML = '<i class="fas fa-spinner fa-spin mr-2"></i>Guardando...';
    
    setTimeout(() => {
        submitButton.disabled = false;
        submitButton.innerHTML = originalText;
        showSuccessMessage('Configuración guardada exitosamente');
    }, 1500);
}

function validateForm(formId) {
    const form = document.getElementById(formId);
    const requiredFields = form.querySelectorAll('[required]');
    let isValid = true;
    
    requiredFields.forEach(field => {
        if (!field.value.trim()) {
            showError(field.id, 'Este campo es requerido');
            isValid = false;
        }
    });
    
    // Validaciones específicas
    if (formId === 'accountForm') {
        if (document.getElementById('newPassword').value) {
            if (!validatePasswordMatch()) {
                isValid = false;
            }
        }
    }
    
    return isValid;
}

function resetForm(formId) {
    const form = document.getElementById(formId);
    form.reset();
    
    // Limpiar errores
    form.querySelectorAll('.border-red-500').forEach(field => {
        field.classList.remove('border-red-500');
        field.classList.add('border-gray-300');
    });
    
    form.querySelectorAll('[id$="Error"]').forEach(error => {
        error.classList.add('hidden');
    });
    
    // Resetear previews
    const previews = form.querySelectorAll('[id$="Preview"]');
    previews.forEach(preview => {
        if (preview.tagName === 'IMG') {
            preview.src = preview.dataset.default || '';
        } else {
            preview.classList.add('hidden');
        }
    });
}

function showSuccessMessage(message) {
    const toast = document.createElement('div');
    toast.className = 'fixed top-4 right-4 bg-green-600 text-white px-6 py-3 rounded-lg shadow-lg z-50 flex items-center gap-2';
    toast.innerHTML = `
        <i class="fas fa-check-circle"></i>
        <span>${message}</span>
    `;
    
    document.body.appendChild(toast);
    
    setTimeout(() => {
        toast.style.opacity = '0';
        toast.style.transition = 'opacity 0.3s';
        setTimeout(() => toast.remove(), 300);
    }, 3000);
}

// Danger Zone
function showDeleteAccountModal() {
    document.getElementById('deleteAccountModal').classList.remove('hidden');
    document.getElementById('deleteAccountModal').classList.add('flex');
}

function closeModal(modalId) {
    const modal = document.getElementById(modalId);
    modal.classList.add('hidden');
    modal.classList.remove('flex');
    document.getElementById('deleteConfirm').value = '';
}

function confirmDeleteAccount() {
    const confirm = document.getElementById('deleteConfirm').value;
    
    if (confirm !== 'ELIMINAR') {
        alert('Por favor, escribe "ELIMINAR" para confirmar');
        return;
    }
    
    // En producción, hacer fetch real
    if (window.confirm('¿Estás completamente seguro? Esta acción no se puede deshacer.')) {
        alert('Cuenta eliminada (simulado)');
        closeModal('deleteAccountModal');
    }
}

function showDisableIntegrationsModal() {
    if (confirm('¿Estás seguro de que deseas desactivar todas las integraciones?')) {
        alert('Integraciones desactivadas (simulado)');
    }
}

function showResetSettingsModal() {
    if (confirm('¿Estás seguro de que deseas resetear todas las configuraciones a sus valores predeterminados?')) {
        alert('Configuraciones reseteadas (simulado)');
    }
}

// Funciones auxiliares
function testWebhook() {
    const url = document.getElementById('webhookUrl').value;
    
    if (!url) {
        alert('Por favor, ingresa una URL');
        return;
    }
    
    // Simular prueba
    const button = event.target;
    const originalText = button.innerHTML;
    button.disabled = true;
    button.innerHTML = '<i class="fas fa-spinner fa-spin"></i>';
    
    setTimeout(() => {
        button.disabled = false;
        button.innerHTML = originalText;
        showSuccessMessage('Webhook probado exitosamente');
    }, 2000);
}

function exportUserData() {
    // Simular exportación
    const button = event.target;
    const originalText = button.innerHTML;
    button.disabled = true;
    button.innerHTML = '<i class="fas fa-spinner fa-spin mr-2"></i>Exportando...';
    
    setTimeout(() => {
        button.disabled = false;
        button.innerHTML = originalText;
        showSuccessMessage('Datos exportados exitosamente');
    }, 2000);
}

// Cerrar dropdown al hacer click fuera
document.addEventListener('click', function(e) {
    const dropdown = document.getElementById('integrationDropdown');
    const search = document.getElementById('integrationSearch');
    
    if (dropdown && search && !dropdown.contains(e.target) && !search.contains(e.target)) {
        dropdown.classList.add('hidden');
    }
});

