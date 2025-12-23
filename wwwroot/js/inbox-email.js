// Funciones de gestión de emails (marcar como leído, eliminar, detalle, etc.)

// Funciones de marcar como leído/no leído
async function markAsRead(emailId, isRead) {
    try {
        const requestData = {
            emailId: emailId,
            isRead: isRead
        };
        
        const params = new URLSearchParams();
        addApiKeyToParams(params);
        
        const response = await fetch(`/email/mark-read?${params}`, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json'
            },
            body: JSON.stringify(requestData)
        });
        
        const data = await response.json();
        
        if (data.success) {
            showNotification(data.message, 'success');
            
            // Actualizar UI localmente
            const row = document.querySelector(`.email-row[data-id="${emailId}"]`);
            if (row) {
                row.dataset.read = isRead.toString();
                row.classList.toggle('bg-blue-50', !isRead);
                row.classList.toggle('bg-white', isRead);
                
                // Actualizar botón
                const btn = row.querySelector('.mark-read-btn');
                if (btn) {
                    btn.dataset.read = isRead.toString();
                    const icon = btn.querySelector('i');
                    if (icon) {
                        icon.className = `fas fa-${!isRead ? 'check-double' : 'envelope'}`;
                    }
                    btn.title = isRead ? 'Marcar como no leído' : 'Marcar como leído';
                }
                
                // Actualizar sender name
                const senderName = row.querySelector('.text-sm.font-medium');
                if (senderName) {
                    senderName.classList.toggle('font-bold', !isRead);
                }
            }
            
            // Actualizar estadísticas
            setTimeout(() => loadStats(), 500);
            
        } else {
            throw new Error(data.error || 'Error marcando correo');
        }
        
    } catch (error) {
        console.error('Error marking as read:', error);
        showNotification('Error: ' + error.message, 'danger');
    }
}

async function markSelectedAsRead() {
    const selectedIds = getSelectedEmailIds();
    if (selectedIds.length === 0) {
        showNotification('Selecciona al menos un correo', 'warning');
        return;
    }
    
    for (const emailId of selectedIds) {
        await markAsRead(emailId, true);
    }
}

async function markSelectedAsUnread() {
    const selectedIds = getSelectedEmailIds();
    if (selectedIds.length === 0) {
        showNotification('Selecciona al menos un correo', 'warning');
        return;
    }
    
    for (const emailId of selectedIds) {
        await markAsRead(emailId, false);
    }
}

// Funciones de eliminar correos
async function deleteEmail(emailId, subject) {
    if (!emailId) {
        showNotification('ID de correo no válido', 'warning');
        return;
    }
    
    // Confirmar eliminación
    if (!confirm(`¿Estás seguro de que deseas eliminar "${subject}"?\n\nEsta acción no se puede deshacer.`)) {
        return;
    }
    
    try {
        const params = new URLSearchParams();
        addApiKeyToParams(params);
        
        const response = await fetch(`/email/delete?${params}`, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json'
            },
            body: JSON.stringify({
                emailId: emailId
            })
        });
        
        const data = await response.json();
        
        if (data.success) {
            showNotification(data.message || 'Correo eliminado exitosamente', 'success');
            
            // Remover la fila de la tabla
            const row = document.querySelector(`.email-row[data-id="${emailId}"]`);
            if (row) {
                row.style.transition = 'opacity 0.3s ease';
                row.style.opacity = '0';
                setTimeout(() => {
                    row.remove();
                    
                    // Si no quedan correos, mostrar mensaje vacío
                    const tbody = document.querySelector('tbody');
                    if (tbody && tbody.children.length === 0) {
                        const container = document.getElementById('emailListContainer');
                        container.innerHTML = `
                            <div class="text-center py-12">
                                <div class="mb-6">
                                    <i class="fas fa-inbox text-6xl text-gray-400 mb-4"></i>
                                    <h3 class="text-xl font-semibold text-gray-600 mb-2">No hay correos en la bandeja</h3>
                                    <p class="text-gray-500 mb-6">No se encontraron correos con los filtros aplicados.</p>
                                    <button class="px-6 py-3 bg-primary-600 text-white rounded-lg hover:bg-primary-700 transition-colors font-medium reset-filters-btn">
                                        <i class="fas fa-redo mr-2"></i>Restablecer filtros
                                    </button>
                                </div>
                            </div>
                        `;
                        
                        const resetBtn = container.querySelector('.reset-filters-btn');
                        if (resetBtn) {
                            resetBtn.addEventListener('click', resetFilters);
                        }
                    }
                }, 300);
            }
            
            // Actualizar estadísticas
            setTimeout(() => {
                loadStats();
                refreshInbox();
            }, 500);
            
        } else {
            throw new Error(data.error || 'Error eliminando correo');
        }
        
    } catch (error) {
        console.error('Error deleting email:', error);
        showNotification('Error eliminando correo: ' + error.message, 'danger');
    }
}

async function deleteSelectedEmails() {
    const selectedIds = getSelectedEmailIds();
    if (selectedIds.length === 0) {
        showNotification('Selecciona al menos un correo para eliminar', 'warning');
        return;
    }
    
    // Confirmar eliminación
    if (!confirm(`¿Estás seguro de que deseas eliminar ${selectedIds.length} correo(s)?\n\nEsta acción no se puede deshacer.`)) {
        return;
    }
    
    let successCount = 0;
    let errorCount = 0;
    
    for (const emailId of selectedIds) {
        try {
            const params = new URLSearchParams();
            addApiKeyToParams(params);
            
            const response = await fetch(`/email/delete?${params}`, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json'
                },
                body: JSON.stringify({
                    emailId: emailId
                })
            });
            
            const data = await response.json();
            
            if (data.success) {
                successCount++;
                // Remover la fila
                const row = document.querySelector(`.email-row[data-id="${emailId}"]`);
                if (row) {
                    row.style.transition = 'opacity 0.3s ease';
                    row.style.opacity = '0';
                    setTimeout(() => row.remove(), 300);
                }
            } else {
                errorCount++;
            }
        } catch (error) {
            console.error(`Error deleting email ${emailId}:`, error);
            errorCount++;
        }
    }

    // Mostrar resultado
    if (successCount > 0) {
        showNotification(`${successCount} correo(s) eliminado(s) exitosamente`, 'success');
    }
    if (errorCount > 0) {
        showNotification(`${errorCount} correo(s) no se pudieron eliminar`, 'warning');
    }
    
    // Actualizar estadísticas y recargar inbox
    setTimeout(() => {
        loadStats();
        refreshInbox();
    }, 500);
}

// Funciones de nuevo correo
async function sendNewEmail() {
    try {
        const to = document.getElementById('composeTo').value;
        const cc = document.getElementById('composeCc').value;
        const bcc = document.getElementById('composeBcc').value;
        const subject = document.getElementById('composeSubject').value;
        const body = document.getElementById('composeBody').value;
        
        if (!to || !subject || !body) {
            showNotification('Completa todos los campos requeridos', 'warning');
            return;
        }
        
        // En una implementación real, aquí iría la llamada al servidor
        // Para demo, simulamos el envío
        
        showNotification('Correo enviado exitosamente (modo demo)', 'success');
        
        // Cerrar modal
        closeComposeModal();
        
        // Limpiar formulario
        document.getElementById('composeForm').reset();
        
    } catch (error) {
        console.error('Error sending new email:', error);
        showNotification('Error enviando correo: ' + error.message, 'danger');
    }
}

async function improveComposeWithAI() {
    const text = document.getElementById('composeBody').value;
    if (!text.trim()) {
        showNotification('Escribe algo primero para mejorar', 'warning');
        return;
    }
    
    try {
        showNotification('Mejorando texto con IA...', 'info');
        
        // Simulación - en realidad llamarías a tu servicio IA
        await new Promise(resolve => setTimeout(resolve, 1500));
        
        // En una implementación real, aquí llamarías a tu backend IA
        const improved = text + "\n\n[Texto mejorado con IA]";
        
        document.getElementById('composeBody').value = improved;
        showNotification('Texto mejorado con IA', 'success');
        
    } catch (error) {
        console.error('Error improving text:', error);
        showNotification('Error mejorando texto: ' + error.message, 'danger');
    }
}

async function generateCompleteEmail() {
    const subject = document.getElementById('composeSubject').value;
    
    if (!subject.trim()) {
        showNotification('Escribe un asunto primero', 'warning');
        return;
    }
    
    try {
        showNotification('Generando correo con IA...', 'info');

        // Simulación - en realidad llamarías a tu servicio IA
        await new Promise(resolve => setTimeout(resolve, 2000));
        
        // En una implementación real, aquí llamarías a tu backend IA
        const generatedBody = `Estimado/a,\n\nEn relación con "${subject}", me pongo en contacto con usted para [propósito del correo].\n\n[Contenido generado automáticamente con IA]\n\nQuedo a su disposición para cualquier consulta.\n\nSaludos cordiales,\n[Tu nombre]`;
        
        document.getElementById('composeBody').value = generatedBody;
        showNotification('Correo generado con IA', 'success');
        
    } catch (error) {
        console.error('Error generating email:', error);
        showNotification('Error generando correo: ' + error.message, 'danger');
    }
}

// Función para generar requerimiento
async function generateRequirement() {
    try {
        const selectedIds = getSelectedEmailIds();
        
        if (selectedIds.length === 0) {
            showNotification('Selecciona al menos un correo para generar el requerimiento', 'warning');
            return;
        }
        
        // Usar el primer email seleccionado
        const emailId = selectedIds[0];
        const emailData = await getEmailContent(emailId);
        
        if (!emailData) {
            showNotification('Error obteniendo el contenido del correo', 'danger');
            return;
        }
        
        // Mostrar modal de loading
        const loadingModal = showRequirementLoadingModal();
        let loadingInterval = null;
        let secondsElapsed = 0;
        
        try {
            // Iniciar contador
            loadingInterval = setInterval(() => {
                secondsElapsed++;
                updateLoadingCounter(loadingModal, secondsElapsed);
            }, 1000);
            
            const requestData = {
                emailContent: emailData.body || '',
                from: emailData.from || '',
                subject: emailData.subject || '',
                emailId: emailId
            };
            
            const params = new URLSearchParams();
            addApiKeyToParams(params);
            
            const response = await fetch(`/email/generate-requirement?${params}`, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json'
                },
                body: JSON.stringify(requestData)
            });
            
            const data = await response.json();
            
            // Detener contador
            if (loadingInterval) {
                clearInterval(loadingInterval);
            }
            
            // Ocultar modal de loading
            hideRequirementLoadingModal('requirementLoadingModal');
            
            if (!data.success) {
                throw new Error(data.error || 'Error generando requerimiento');
            }
            
            // Actualizar créditos si están disponibles en la respuesta
            if (data.creditsRemaining !== undefined && typeof updateCreditsDisplay === 'function') {
                updateCreditsDisplay(data.creditsRemaining);
            }
            
            // Pequeño delay para transición suave
            await new Promise(resolve => setTimeout(resolve, 300));
            
            // Mostrar el JSON en un modal
            showRequirementModal(data.requirementJson);
            
        } catch (fetchError) {
            // Detener contador en caso de error
            if (loadingInterval) {
                clearInterval(loadingInterval);
            }
            hideRequirementLoadingModal('requirementLoadingModal');
            throw fetchError;
        }
        
    } catch (error) {
        console.error('Error generating requirement:', error);
        
        // Asegurarse de cerrar el modal de loading si está abierto
        hideRequirementLoadingModal('requirementLoadingModal');
        
        showNotification('Error generando requerimiento: ' + error.message, 'danger');
    }
}

function showRequirementLoadingModal() {
    // Crear o obtener el modal de loading
    let modal = document.getElementById('requirementLoadingModal');
    if (!modal) {
        modal = document.createElement('div');
        modal.id = 'requirementLoadingModal';
        modal.className = 'fixed inset-0 bg-black bg-opacity-50 z-50 flex items-center justify-center p-4';
        modal.setAttribute('onclick', 'return false'); // Prevenir cierre al hacer clic fuera
        modal.innerHTML = `
            <div class="bg-white rounded-2xl shadow-2xl max-w-md w-full p-8">
                <div class="text-center">
                    <div class="mb-6">
                        <div class="animate-spin rounded-full h-16 w-16 border-b-2 border-primary-600 mx-auto"></div>
                    </div>
                    <h5 class="text-xl font-semibold text-gray-900 mb-3">Generando Requerimiento con IA</h5>
                    <p class="text-gray-600 mb-4" id="loadingStatusMessage">Analizando el correo y extrayendo requerimientos técnicos...</p>
                    <div class="mb-4">
                        <small class="text-gray-500 flex items-center justify-center">
                            <i class="fas fa-clock mr-1"></i>
                            <span id="loadingTimeCounter">0</span> segundos
                        </small>
                    </div>
                    <div class="w-full bg-gray-200 rounded-full h-1 overflow-hidden">
                        <div class="bg-primary-600 h-1 rounded-full animate-pulse" style="width: 100%; animation: progress 1.5s ease-in-out infinite;"></div>
                    </div>
                </div>
            </div>
        `;
        document.body.appendChild(modal);
    }
    
    // Mostrar el modal
    modal.classList.remove('hidden');
    modal.classList.add('flex');
    
    // Resetear contador y mensaje
    const counterElement = modal.querySelector('#loadingTimeCounter');
    const statusMessage = modal.querySelector('#loadingStatusMessage');
    if (counterElement) {
        counterElement.textContent = '0';
    }
    if (statusMessage) {
        statusMessage.textContent = 'Analizando el correo y extrayendo requerimientos técnicos...';
    }
    
    return modal;
}

function updateLoadingCounter(modal, seconds) {
    const counterElement = modal.querySelector('#loadingTimeCounter');
    const statusMessage = modal.querySelector('#loadingStatusMessage');
    
    if (counterElement) {
        // Formatear tiempo: mostrar minutos y segundos si es necesario
        if (seconds >= 60) {
            const minutes = Math.floor(seconds / 60);
            const remainingSeconds = seconds % 60;
            counterElement.textContent = `${minutes}m ${remainingSeconds}s`;
        } else {
            counterElement.textContent = `${seconds}s`;
        }
    }
    
    // Actualizar mensaje según el tiempo transcurrido
    if (statusMessage) {
        if (seconds < 5) {
            statusMessage.textContent = 'Analizando el correo y extrayendo requerimientos técnicos...';
        } else if (seconds < 10) {
            statusMessage.textContent = 'Procesando contenido con inteligencia artificial...';
        } else if (seconds < 15) {
            statusMessage.textContent = 'Generando estructura de requerimientos...';
        } else if (seconds < 20) {
            statusMessage.textContent = 'Calculando prioridades y estados...';
        } else if (seconds < 30) {
            statusMessage.textContent = 'Finalizando generación de requerimientos...';
        } else {
            statusMessage.textContent = 'Procesando información, por favor espere...';
        }
    }
}

function hideRequirementLoadingModal(modalId) {
    if (modalId) {
        const modal = typeof modalId === 'string' ? document.getElementById(modalId) : modalId;
        if (modal) {
            modal.classList.add('hidden');
            modal.classList.remove('flex');
            // Remover el modal del DOM después de un momento
            setTimeout(() => {
                if (modal && modal.parentNode) {
                    modal.parentNode.removeChild(modal);
                }
            }, 300);
        }
    }
}

function showRequirementModal(jsonContent) {
    // Crear o actualizar el modal
    let modal = document.getElementById('requirementModal');
    if (!modal) {
        modal = document.createElement('div');
        modal.id = 'requirementModal';
        modal.className = 'hidden fixed inset-0 bg-black bg-opacity-50 z-50 flex items-center justify-center p-4';
        modal.setAttribute('onclick', 'if(event.target === this) hideModal(\'requirementModal\')');
        modal.innerHTML = `
            <div class="bg-white rounded-2xl shadow-2xl max-w-4xl w-full max-h-[90vh] flex flex-col">
                <div class="bg-gradient-to-r from-primary-600 to-primary-700 text-white px-6 py-4 rounded-t-2xl flex justify-between items-center">
                    <h5 class="text-lg font-semibold flex items-center">
                        <i class="fas fa-clipboard-list mr-2"></i>Requerimiento Generado
                    </h5>
                    <button type="button" class="text-white hover:text-gray-200 transition-colors close-requirement-modal-btn">
                        <i class="fas fa-times text-xl"></i>
                    </button>
                </div>
                <div class="flex-1 overflow-y-auto p-6">
                    <div class="mb-4">
                        <button class="px-4 py-2 bg-primary-600 text-white rounded-lg hover:bg-primary-700 transition-colors mr-2 text-sm copy-requirement-btn">
                            <i class="fas fa-copy mr-1"></i>Copiar JSON
                        </button>
                        <button class="px-4 py-2 bg-green-600 text-white rounded-lg hover:bg-green-700 transition-colors text-sm download-requirement-btn">
                            <i class="fas fa-download mr-1"></i>Descargar JSON
                        </button>
                    </div>
                    <pre id="requirementJsonContent" class="bg-gray-100 p-4 rounded-lg overflow-y-auto text-sm" style="max-height: 500px;"><code class="text-gray-800"></code></pre>
                </div>
                <div class="bg-gray-50 px-6 py-4 rounded-b-2xl flex justify-end border-t border-gray-200">
                    <button type="button" class="px-4 py-2 bg-gray-600 text-white rounded-lg hover:bg-gray-700 transition-colors close-requirement-modal-btn">Cerrar</button>
                </div>
            </div>
        `;
        document.body.appendChild(modal);
        
        // Agregar event listeners
        modal.querySelectorAll('.close-requirement-modal-btn').forEach(btn => {
            btn.addEventListener('click', function() {
                hideModal('requirementModal');
            });
        });
        
        modal.querySelector('.copy-requirement-btn')?.addEventListener('click', copyRequirementJson);
        modal.querySelector('.download-requirement-btn')?.addEventListener('click', downloadRequirementJson);
    }
    
    // Actualizar contenido
    const codeElement = modal.querySelector('#requirementJsonContent code');
    try {
        // Intentar formatear el JSON
        const jsonObj = JSON.parse(jsonContent);
        codeElement.textContent = JSON.stringify(jsonObj, null, 2);
    } catch (e) {
        // Si no es JSON válido, mostrar tal cual
        codeElement.textContent = jsonContent;
    }
    
    // Guardar el JSON en una variable global para copiar/descargar
    window.currentRequirementJson = jsonContent;
    
    // Mostrar el modal
    showModal('requirementModal');
}

function copyRequirementJson() {
    if (!window.currentRequirementJson) {
        showNotification('No hay JSON para copiar', 'warning');
        return;
    }
    
    navigator.clipboard.writeText(window.currentRequirementJson)
        .then(() => {
            showNotification('✅ JSON copiado al portapapeles', 'success');
        })
        .catch(err => {
            console.error('Error al copiar:', err);
            showNotification('❌ Error al copiar', 'danger');
        });
}

function downloadRequirementJson() {
    if (!window.currentRequirementJson) {
        showNotification('No hay JSON para descargar', 'warning');
        return;
    }
    
    try {
        const blob = new Blob([window.currentRequirementJson], { type: 'application/json' });
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = `requerimiento_${new Date().toISOString().split('T')[0]}.json`;
        document.body.appendChild(a);
        a.click();
        document.body.removeChild(a);
        URL.revokeObjectURL(url);
        
        showNotification('✅ JSON descargado exitosamente', 'success');
    } catch (error) {
        console.error('Error descargando JSON:', error);
        showNotification('❌ Error al descargar', 'danger');
    }
}

// ============================================
// Funciones del modal de detalle del email
// ============================================

/**
 * Función helper para obtener el modo demo desde la configuración
 */
function isDemoMode() {
    return window.inboxConfig?.isDemoMode === true;
}

/**
 * Abre el modal de detalle del email
 * @param {string} emailId - ID del email a mostrar
 */
async function openEmailDetailModal(emailId) {
    try {
        showModal('emailDetailModal');
        const contentDiv = document.getElementById('emailDetailContent');
        
        // Mostrar loading
        contentDiv.innerHTML = `
            <div class="text-center py-12">
                <div class="animate-spin rounded-full h-12 w-12 border-b-2 border-primary-600 mx-auto"></div>
                <p class="mt-4 text-gray-600">Cargando correo...</p>
            </div>
        `;
        
        showModal('emailDetailModal');
        
        // Obtener datos del email
        const params = new URLSearchParams({ format: 'json' });
        addApiKeyToParams(params);
        
        const response = await fetch(`/email/view/${emailId}?${params}`);
        
        // Verificar que la respuesta sea JSON
        const contentType = response.headers.get("content-type");
        if (!contentType || !contentType.includes("application/json")) {
            const text = await response.text();
            console.error('Respuesta no es JSON:', text.substring(0, 200));
            throw new Error('Error cargando el correo: El servidor devolvió una respuesta no válida');
        }
        
        const emailData = await response.json();
        
        // Verificar si hay error en la respuesta
        if (!emailData.success && emailData.error) {
            throw new Error(emailData.error || 'Error cargando el correo');
        }
        
        if (!emailData || !emailData.id) {
            throw new Error(emailData.error || 'Error cargando el correo');
        }
        
        // Formatear fecha
        const receivedDate = new Date(emailData.receivedDateTime);
        const formattedDate = receivedDate.toLocaleDateString('es-ES', {
            weekday: 'long',
            year: 'numeric',
            month: 'long',
            day: 'numeric',
            hour: '2-digit',
            minute: '2-digit'
        });
        
        // Determinar el badge según el modo
        const demoBadge = isDemoMode() 
            ? '<span class="inline-flex items-center px-3 py-1 rounded-full text-sm font-medium bg-green-500 text-white"><i class="fas fa-vial mr-1"></i> Correo de Demostración</span>'
            : '<span class="inline-flex items-center px-3 py-1 rounded-full text-sm font-medium bg-primary-600 text-white"><i class="fas fa-check-circle mr-1"></i> Correo Real - ' + (window.inboxConfig?.provider === 'Gmail' ? 'Gmail' : 'Outlook 365') + '</span>';
        
        // Renderizar contenido del email
        contentDiv.innerHTML = `
            <!-- Encabezado del Correo -->
            <div class="mb-6">
            <div class="mb-4">
                    ${demoBadge}
                    </div>
                
                    <!-- Asunto e Importancia -->
                    <div class="flex justify-between items-start mb-6">
                        <div class="flex-1">
                            <h2 class="text-2xl font-bold mb-2 flex items-center gap-2">
                                ${emailData.importance === "High" ? '<span class="inline-flex items-center px-3 py-1 rounded-full text-sm font-medium bg-red-500 text-white"><i class="fas fa-exclamation-circle mr-1"></i> URGENTE</span>' : ''}
                                <span>${escapeHtml(emailData.subject)}</span>
                            </h2>
                            <p class="text-gray-600">
                                <i class="fas fa-envelope mr-1"></i> ID: ${emailData.id}
                            </p>
                        </div>
                        <div class="text-right ml-4">
                            <p class="text-gray-600 mb-2">
                                <i class="fas fa-clock mr-1"></i>
                                ${formattedDate}
                            </p>
                            <div class="flex gap-2">
                                <button class="px-3 py-1.5 text-sm font-medium text-gray-700 bg-white border border-gray-300 rounded-lg hover:bg-gray-50 transition-colors print-email-btn">
                                    <i class="fas fa-print mr-1"></i> Imprimir
                                </button>
                                <button class="px-3 py-1.5 text-sm font-medium text-blue-700 bg-white border border-blue-300 rounded-lg hover:bg-blue-50 transition-colors copy-email-btn">
                                    <i class="fas fa-copy mr-1"></i> Copiar
                                </button>
                            </div>
                        </div>
                    </div>
                    
                    <!-- Remitente y Destinatario -->
                    <div class="grid grid-cols-1 md:grid-cols-2 gap-4 mb-6">
                        <div class="border border-gray-200 rounded-lg p-4 bg-gray-50">
                            <h6 class="text-gray-600 mb-2 font-medium">
                                <i class="fas fa-user-circle mr-1"></i> De
                                </h6>
                            <p class="text-gray-900">
                                <i class="fas fa-user text-primary-600 mr-2"></i>
                                    ${escapeHtml(emailData.from)}
                                </p>
                            </div>
                        <div class="border border-gray-200 rounded-lg p-4 bg-gray-50">
                            <h6 class="text-gray-600 mb-2 font-medium">
                                <i class="fas fa-users mr-1"></i> Para
                                </h6>
                            <p class="text-gray-900">
                                <i class="fas fa-user-check text-green-600 mr-2"></i>
                                    ${escapeHtml(emailData.to)}
                                </p>
                        </div>
                    </div>
                    
                    <!-- Adjuntos (si los hay) -->
                    ${emailData.hasAttachments ? `
                        <div class="mb-6">
                            <h5 class="text-lg font-semibold mb-3">
                                <i class="fas fa-paperclip mr-2"></i>Archivos Adjuntos
                            </h5>
                            <div class="bg-white border border-gray-200 rounded-lg p-4">
                                <div class="flex items-center">
                                    <i class="fas fa-file-pdf text-red-600 text-3xl mr-4"></i>
                                    <div class="flex-1">
                                        <div class="font-semibold text-gray-900">documento.pdf</div>
                                        <div class="text-sm text-gray-600">2.5 MB • Documento PDF</div>
                                        </div>
                                    <button class="px-4 py-2 text-primary-700 bg-white border border-primary-300 rounded-lg hover:bg-primary-50 transition-colors">
                                        <i class="fas fa-download mr-1"></i> Descargar
                                        </button>
                                </div>
                            </div>
                        </div>
                                    ` : ''}
                    
                    <!-- Cuerpo del Correo -->
                    <div class="mb-6">
                        <div class="flex justify-between items-center mb-4">
                            <h5 class="text-lg font-semibold">
                                <i class="fas fa-file-alt mr-2"></i>Contenido del Mensaje
                            </h5>
                            <div>
                                <button class="px-3 py-1.5 text-sm font-medium text-gray-700 bg-white border border-gray-300 rounded-lg hover:bg-gray-50 transition-colors toggle-format-btn">
                                    <i class="fas fa-code mr-1"></i> Cambiar Formato
                                </button>
                            </div>
                        </div>
                        
                        <div class="border border-gray-200 rounded-lg p-6 bg-white" id="emailBodyContent">
                            <div class="text-gray-800 leading-relaxed email-body-container" id="emailText">
                                ${emailData.body ? (() => {
                                    let body = emailData.body;
                                    // Procesar referencias CID (Content-ID) en imágenes embebidas
                                    body = body.replace(/<img([^>]+)src=["']cid:([^"']+)["']([^>]*)>/gi, (match, beforeSrc, cid, afterSrc) => {
                                        const encodedCid = encodeURIComponent(cid);
                                        const imageUrl = `/email/api/emails/${emailId}/embedded-image?cid=${encodedCid}`;
                                        return `<img${beforeSrc}src="${imageUrl}"${afterSrc} onerror="this.style.display='none'; this.nextElementSibling?.style.display='block';" style="max-width: 100%; height: auto;"><div class="inline-block p-2 bg-gray-100 border border-gray-300 rounded text-xs text-gray-600" style="display:none;"><i class="fas fa-image mr-1"></i>Imagen embebida no disponible: ${cid}</div>`;
                                    });
                                    // Procesar imágenes externas (que no sean CID) para usar proxy
                                    // Usar un regex más preciso que capture toda la etiqueta img completa
                                    body = body.replace(/<img\s+([^>]*?)src\s*=\s*["'](https?:\/\/[^"']+)["']([^>]*?)>/gi, (match, beforeSrc, imageUrl, afterSrc) => {
                                        // Si ya es una URL de nuestro proxy o es una data URL, no hacer nada
                                        if (imageUrl.startsWith('/email/api/proxy-image') || imageUrl.startsWith('data:')) {
                                            return match;
                                        }
                                        // Si es una URL externa, usar nuestro proxy
                                        const encodedUrl = encodeURIComponent(imageUrl);
                                        const proxyUrl = `/email/api/proxy-image?url=${encodedUrl}`;
                                        
                                        // Preservar todos los atributos originales
                                        let allAttributes = (beforeSrc + ' ' + afterSrc).trim();
                                        
                                        // Extraer y preservar el estilo existente
                                        const styleMatch = allAttributes.match(/style\s*=\s*["']([^"']+)["']/i);
                                        let existingStyle = styleMatch ? styleMatch[1] : '';
                                        
                                        // Agregar max-width y height: auto solo si no están ya presentes
                                        if (existingStyle && !existingStyle.includes('max-width')) {
                                            existingStyle = `${existingStyle}; max-width: 100%; height: auto;`;
                                        } else if (!existingStyle) {
                                            existingStyle = 'max-width: 100%; height: auto;';
                                        }
                                        
                                        // Remover el atributo src original y el style si existe
                                        allAttributes = allAttributes.replace(/\s*src\s*=\s*["'][^"']*["']/gi, '');
                                        allAttributes = allAttributes.replace(/\s*style\s*=\s*["'][^"']*["']/gi, '');
                                        
                                        // Construir la nueva etiqueta preservando todos los atributos
                                        // No usar loading="lazy" para imágenes en el contenido principal ya que están visibles
                                        const safeImageUrl = imageUrl.replace(/'/g, "\\'");
                                        return `<img ${allAttributes} src="${proxyUrl}" style="${existingStyle}" onerror="handleImageError(this, '${safeImageUrl}')">`;
                                    });
                                    // Procesar referencias CID en URLs de fondo
                                    body = body.replace(/url\(["']?cid:([^"')]+)["']?\)/gi, () => {
                                        return 'url(data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==)';
                                    });
                                    // Procesar URLs externas en estilos CSS (background-image)
                                    body = body.replace(/url\(["']?(https?:\/\/[^"')]+)["']?\)/gi, (match, imageUrl) => {
                                        // Si ya es una URL de nuestro proxy, no hacer nada
                                        if (imageUrl.startsWith('/email/api/proxy-image')) {
                                            return match;
                                        }
                                        // Si es una URL externa, usar nuestro proxy
                                        const encodedUrl = encodeURIComponent(imageUrl);
                                        const proxyUrl = `/email/api/proxy-image?url=${encodedUrl}`;
                                        return `url('${proxyUrl}')`;
                                    });
                                    
                                    // Sanitizar el HTML: remover scripts y eventos peligrosos
                                    // Remover etiquetas <script> y sus contenidos
                                    body = body.replace(/<script[\s\S]*?<\/script>/gi, '');
                                    
                                    // Remover atributos de eventos (onclick, onerror, etc.) pero preservar onerror de imágenes que agregamos nosotros
                                    body = body.replace(/\s(on\w+)\s*=\s*["'][^"']*["']/gi, (match, attr) => {
                                        // Preservar onerror que agregamos nosotros para imágenes
                                        if (attr === 'onerror' && match.includes('this.style.display')) {
                                            return match;
                                        }
                                        return ''; // Remover otros eventos
                                    });
                                    
                                    // Extraer y preservar estilos de etiquetas <style>
                                    let styleTags = '';
                                    const styleMatch = body.match(/<style[^>]*>([\s\S]*?)<\/style>/gi);
                                    if (styleMatch) {
                                        styleTags = styleMatch.join('');
                                        // Remover las etiquetas style del body para evitar conflictos
                                        body = body.replace(/<style[^>]*>[\s\S]*?<\/style>/gi, '');
                                    }
                                    
                                    // Retornar con estilos preservados
                                    return styleTags + body.replace(/\n/g, '<br>');
                                })() : '<div class="text-center py-8 text-gray-500"><i class="fas fa-envelope-open-text text-4xl mb-3"></i><p>Este correo no tiene contenido de texto.</p></div>'}
                            </div>
                        </div>
                        
                        <div class="mt-3 text-right">
                            <small class="text-gray-500">
                                <i class="fas fa-ruler-combined mr-1"></i>
                                Caracteres: ${emailData.body?.length || 0} | 
                                <i class="fas fa-clock mr-1"></i>
                                Tiempo lectura: ${Math.ceil((emailData.body?.length || 0) / 1200)} min
                            </small>
                        </div>
                    </div>
                    
                    <!-- Acciones de IA -->
                    <div class="border-2 border-primary-500 rounded-lg overflow-hidden">
                        <div class="bg-gradient-to-r from-primary-600 to-primary-700 text-white px-6 py-4">
                            <h5 class="text-lg font-semibold flex items-center">
                                <i class="fas fa-robot mr-2"></i>Asistente de Inteligencia Artificial
                            </h5>
                        </div>
                        <div class="p-6 bg-white">
                            <p class="text-gray-700 mb-6">
                                Usa IA para generar respuestas inteligentes basadas en el contenido de este correo.
                            </p>
                            
                            <div class="grid grid-cols-1 md:grid-cols-3 gap-4">
                                <div class="bg-white border border-gray-200 rounded-lg p-6 text-center hover:shadow-md transition-shadow">
                                    <div class="mb-4">
                                        <i class="fas fa-reply text-4xl text-green-600"></i>
                                            </div>
                                    <h6 class="font-semibold text-gray-900 mb-2">Respuesta Rápida</h6>
                                    <p class="text-sm text-gray-600 mb-4">Genera una respuesta profesional en segundos</p>
                                    <button class="w-full px-4 py-2 bg-green-600 text-white rounded-lg hover:bg-green-700 transition-colors text-sm font-medium generate-quick-reply-btn" data-email-id="${emailData.id}">
                                        <i class="fas fa-bolt mr-1"></i> Generar
                                            </button>
                                </div>
                                
                                <div class="bg-white border border-gray-200 rounded-lg p-6 text-center hover:shadow-md transition-shadow">
                                    <div class="mb-4">
                                        <i class="fas fa-lightbulb text-4xl text-yellow-500"></i>
                                            </div>
                                    <h6 class="font-semibold text-gray-900 mb-2">Sugerencias</h6>
                                    <p class="text-sm text-gray-600 mb-4">Obtén múltiples opciones con diferentes tonos</p>
                                    <button class="w-full px-4 py-2 bg-yellow-500 text-white rounded-lg hover:bg-yellow-600 transition-colors text-sm font-medium show-suggestions-btn" data-email-id="${emailData.id}" data-from="${escapeHtml(emailData.from)}" data-subject="${escapeHtml(emailData.subject)}">
                                        <i class="fas fa-magic mr-1"></i> Sugerir
                                            </button>
                                </div>
                                
                                <div class="bg-white border border-gray-200 rounded-lg p-6 text-center hover:shadow-md transition-shadow">
                                    <div class="mb-4">
                                        <i class="fas fa-chart-bar text-4xl text-cyan-600"></i>
                                            </div>
                                    <h6 class="font-semibold text-gray-900 mb-2">Análisis</h6>
                                    <p class="text-sm text-gray-600 mb-4">Analiza el contenido y detecta puntos clave</p>
                                    <button class="w-full px-4 py-2 bg-cyan-600 text-white rounded-lg hover:bg-cyan-700 transition-colors text-sm font-medium analyze-email-btn" data-email-id="${emailData.id}" data-from="${escapeHtml(emailData.from)}" data-subject="${escapeHtml(emailData.subject)}">
                                        <i class="fas fa-search mr-1"></i> Analizar
                                            </button>
                                </div>
                            </div>
                        </div>
                    </div>
                    
                    <!-- Panel de Respuesta IA (oculto inicialmente) -->
                    <div class="border-2 border-green-500 rounded-lg mb-6 overflow-hidden" id="aiReplyPanelDetail" style="display: none;">
                        <div class="bg-gradient-to-r from-green-600 to-green-700 text-white px-6 py-4">
                            <h5 class="text-lg font-semibold flex items-center">
                                <i class="fas fa-robot mr-2"></i>Respuesta Generada por IA
                            </h5>
                        </div>
                        <div class="p-6 bg-white">
                            <div class="mb-4">
                                <label class="block text-sm font-medium text-gray-700 mb-2">Tono de respuesta:</label>
                                <select class="w-full px-4 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-green-500 focus:border-green-500" id="toneSelectDetail">
                                    <option value="professional">Profesional</option>
                                    <option value="friendly">Amigable</option>
                                    <option value="formal">Formal</option>
                                    <option value="casual">Casual</option>
                                </select>
                            </div>
                            
                            <div class="mb-4">
                                <label class="block text-sm font-medium text-gray-700 mb-2">Respuesta:</label>
                                <textarea class="w-full px-4 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-green-500 focus:border-green-500" id="aiReplyTextDetail" rows="8" 
                                          placeholder="La respuesta generada por IA aparecerá aquí..."></textarea>
                            </div>
                            
                            <div class="flex justify-between items-center">
                                <button class="px-4 py-2 text-gray-700 bg-white border border-gray-300 rounded-lg hover:bg-gray-50 transition-colors regenerate-reply-btn" data-email-id="${emailData.id}">
                                    <i class="fas fa-redo mr-1"></i> Regenerar
                                </button>
                                <div class="flex gap-2">
                                    <button class="px-4 py-2 text-red-700 bg-white border border-red-300 rounded-lg hover:bg-red-50 transition-colors hide-ai-reply-panel-btn">
                                        <i class="fas fa-times mr-1"></i> Cancelar
                                    </button>
                                    <button class="px-4 py-2 bg-green-600 text-white rounded-lg hover:bg-green-700 transition-colors send-reply-btn" data-email-id="${emailData.id}">
                                        <i class="fas fa-paper-plane mr-1"></i> Enviar Respuesta
                                    </button>
                                </div>
                                </div>
                        </div>
                    </div>
                </div>
        `;
        
        // Guardar datos del email para usar en las funciones de IA
        window.currentEmailDetail = emailData;
        
        // Agregar event listeners a los botones
        setTimeout(() => {
            // Botones de impresión y copia
            const printBtn = contentDiv.querySelector('.print-email-btn');
            if (printBtn) {
                printBtn.addEventListener('click', printEmailDetail);
            }
            
            const copyBtn = contentDiv.querySelector('.copy-email-btn');
            if (copyBtn) {
                copyBtn.addEventListener('click', copyEmailDetailContent);
            }
            
            const toggleFormatBtn = contentDiv.querySelector('.toggle-format-btn');
            if (toggleFormatBtn) {
                toggleFormatBtn.addEventListener('click', toggleEmailFormat);
            }
            
            // Botones de IA (las funciones están en inbox-ai.js)
            const generateBtn = contentDiv.querySelector('.generate-quick-reply-btn');
            if (generateBtn) {
                generateBtn.addEventListener('click', function() {
                    const emailId = this.getAttribute('data-email-id');
                    if (emailId && typeof generateQuickReplyFromDetail === 'function') {
                        generateQuickReplyFromDetail(emailId);
                    }
                });
            }
            
            const showSuggestionsBtn = contentDiv.querySelector('.show-suggestions-btn');
            if (showSuggestionsBtn) {
                showSuggestionsBtn.addEventListener('click', function() {
                    const emailId = this.getAttribute('data-email-id');
                    const from = this.getAttribute('data-from') || '';
                    const subject = this.getAttribute('data-subject') || '';
                    if (emailId && typeof showSuggestionsFromDetail === 'function') {
                        showSuggestionsFromDetail(emailId, from, subject);
                    }
                });
            }
            
            const analyzeBtn = contentDiv.querySelector('.analyze-email-btn');
            if (analyzeBtn) {
                analyzeBtn.addEventListener('click', function() {
                    const emailId = this.getAttribute('data-email-id');
                    const from = this.getAttribute('data-from') || '';
                    const subject = this.getAttribute('data-subject') || '';
                    if (emailId && typeof analyzeEmailFromDetail === 'function') {
                        analyzeEmailFromDetail(emailId, from, subject);
                    }
                });
            }
            
            const regenerateBtn = contentDiv.querySelector('.regenerate-reply-btn');
            if (regenerateBtn) {
                regenerateBtn.addEventListener('click', function() {
                    const emailId = this.getAttribute('data-email-id');
                    if (emailId && typeof regenerateReplyFromDetail === 'function') {
                        regenerateReplyFromDetail(emailId);
                    }
                });
            }
            
            const hidePanelBtn = contentDiv.querySelector('.hide-ai-reply-panel-btn');
            if (hidePanelBtn) {
                hidePanelBtn.addEventListener('click', function() {
                    if (typeof hideAIReplyPanelDetail === 'function') {
                        hideAIReplyPanelDetail();
                    }
                });
            }
            
            const sendReplyBtn = contentDiv.querySelector('.send-reply-btn');
            if (sendReplyBtn) {
                sendReplyBtn.addEventListener('click', function() {
                    const emailId = this.getAttribute('data-email-id');
                    if (emailId && typeof sendReplyFromDetail === 'function') {
                        sendReplyFromDetail(emailId);
                    }
                });
            }
        }, 100);
        
    } catch (error) {
        console.error('Error loading email detail:', error);
        const contentDiv = document.getElementById('emailDetailContent');
        if (contentDiv) {
            contentDiv.innerHTML = `
                <div class="bg-red-50 border-l-4 border-red-400 p-4 rounded-r-lg">
                    <div class="flex items-center">
                        <i class="fas fa-exclamation-triangle text-red-600 mr-2"></i>
                        <span class="text-red-700">Error cargando el correo: ${error.message}</span>
        </div>
            </div>
        `;
        }
    }
}

/**
 * Funciones auxiliares para el modal de detalle
 */
// Función global para manejar errores de carga de imágenes
if (typeof handleImageError === 'undefined') {
    window.handleImageError = function(img, originalUrl) {
        // Ocultar la imagen
        if (img) {
            img.style.display = 'none';
            
            // Crear un placeholder más elegante
            const placeholder = document.createElement('div');
            placeholder.className = 'email-image-placeholder';
            placeholder.style.cssText = 'display: inline-block; padding: 8px 12px; background-color: #f3f4f6; border: 1px solid #d1d5db; border-radius: 6px; font-size: 12px; color: #6b7280; margin: 4px 0;';
            placeholder.innerHTML = `<i class="fas fa-image mr-1"></i><span>Imagen no disponible</span>`;
            
            // Insertar el placeholder después de la imagen
            if (img.parentNode) {
                img.parentNode.insertBefore(placeholder, img.nextSibling);
            }
        }
    };
}

function toggleEmailFormat() {
    const emailText = document.getElementById('emailText');
    const contentDiv = document.getElementById('emailBodyContent');
    
    if (emailText && contentDiv) {
        if (emailText.classList.contains('original-format')) {
            emailText.classList.remove('original-format');
            const emailData = window.currentEmailDetail;
            emailText.innerHTML = emailData.body ? emailData.body.replace(/\n/g, '<br>') : '';
            contentDiv.classList.remove('bg-gray-100');
        } else {
            emailText.classList.add('original-format');
            const emailData = window.currentEmailDetail;
            emailText.innerHTML = `<pre class="bg-gray-100 p-3 rounded">${escapeHtml(emailData.body || '')}</pre>`;
            contentDiv.classList.add('bg-gray-100');
        }
    }
}

function copyEmailDetailContent() {
    const emailData = window.currentEmailDetail;
    const emailBody = emailData.body || '';
    navigator.clipboard.writeText(emailBody)
        .then(() => {
            showNotification('✅ Contenido copiado al portapapeles', 'success');
        })
        .catch(err => {
            console.error('Error al copiar:', err);
            showNotification('❌ Error al copiar', 'danger');
        });
}

function printEmailDetail() {
    const printWindow = window.open('', '_blank');
    const emailData = window.currentEmailDetail;
    
    printWindow.document.write(`
        <html>
            <head>
                <title>${escapeHtml(emailData.subject)}</title>
                <style>
                    body { font-family: Arial, sans-serif; padding: 20px; }
                    h1 { color: #333; }
                    .meta { color: #666; margin-bottom: 20px; }
                    .content { line-height: 1.6; }
                </style>
            </head>
            <body>
                <h1>${escapeHtml(emailData.subject)}</h1>
                <div class="meta">
                    <p><strong>De:</strong> ${escapeHtml(emailData.from)}</p>
                    <p><strong>Para:</strong> ${escapeHtml(emailData.to)}</p>
                    <p><strong>Fecha:</strong> ${new Date(emailData.receivedDateTime).toLocaleString('es-ES')}</p>
                </div>
                <div class="content">${emailData.body ? emailData.body.replace(/\n/g, '<br>') : ''}</div>
            </body>
        </html>
    `);
    printWindow.document.close();
    printWindow.print();
}

/**
 * Función para analizar email desde una fila (llamada desde inbox-main.js)
 */
async function analyzeEmailFromRow(emailId, from, subject) {
    try {
        // Obtener el contenido del email
        const emailData = await getEmailContent(emailId);
        
        if (!emailData) {
            showNotification('Error obteniendo el contenido del correo', 'danger');
            return;
        }
        
        // Guardar emailData en window para que analyzeEmailFromDetail lo use
        window.currentEmailDetail = emailData;
        
        // Usar la función existente de análisis
        await analyzeEmailFromDetail(emailId, from, subject);
    } catch (error) {
        console.error('Error analizando correo desde fila:', error);
        showNotification('Error al analizar el correo: ' + error.message, 'danger');
    }
}

/**
 * Función para analizar email desde el modal de detalle
 */
async function analyzeEmailFromDetail(emailId, from, subject) {
    showModal('analysisModal');
    const container = document.getElementById('analysisContent');
    const loadingDiv = document.getElementById('analysisLoading');
    const apiKey = getApiKey();
    const apiKeyParam = apiKey ? `?apiKey=${encodeURIComponent(apiKey)}` : '';
    
    if (loadingDiv) loadingDiv.style.display = 'block';
    if (container) container.style.display = 'none';
    showModal('analysisModal');
    
    try {
        const emailData = window.currentEmailDetail;
        const response = await fetch(`/email/analyze-email${apiKeyParam}`, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
            },
            body: JSON.stringify({
                emailContent: emailData.body || '',
                from: from,
                subject: subject
            })
        });
        
        const data = await response.json();
        
        // Actualizar créditos si están disponibles en la respuesta
        if (data.creditsRemaining !== undefined && typeof updateCreditsDisplay === 'function') {
            updateCreditsDisplay(data.creditsRemaining);
        }
        
        if (data.success && data.analysis) {
            const analysis = data.analysis;
            if (container) {
                container.innerHTML = `
                    <div class="mb-6">
                        <h6 class="text-sm font-semibold text-gray-700 mb-2 flex items-center"><i class="fas fa-file-alt mr-2 text-cyan-600"></i>Resumen</h6>
                        <p class="text-gray-800 leading-relaxed">${analysis.summary || 'No disponible'}</p>
                    </div>
                    <div class="mb-6">
                        <h6 class="text-sm font-semibold text-gray-700 mb-2 flex items-center"><i class="fas fa-comment mr-2 text-cyan-600"></i>Tono</h6>
                        <div>
                            <span class="inline-flex items-center px-3 py-1 rounded-full text-sm font-medium bg-cyan-100 text-cyan-800">${analysis.tone || 'No determinado'}</span>
                        </div>
                    </div>
                    <div class="mb-6">
                        <h6 class="text-sm font-semibold text-gray-700 mb-2 flex items-center"><i class="fas fa-bullseye mr-2 text-cyan-600"></i>Intención</h6>
                        <div>
                            <span class="inline-flex items-center px-3 py-1 rounded-full text-sm font-medium bg-primary-100 text-primary-800">${analysis.intent || 'No determinado'}</span>
                        </div>
                    </div>
                    <div class="mb-6">
                        <h6 class="text-sm font-semibold text-gray-700 mb-2 flex items-center"><i class="fas fa-clock mr-2 text-cyan-600"></i>Urgencia</h6>
                        <div>
                            <span class="inline-flex items-center px-3 py-1 rounded-full text-sm font-medium ${analysis.urgency === 'alta' ? 'bg-red-100 text-red-800' : analysis.urgency === 'media' ? 'bg-yellow-100 text-yellow-800' : 'bg-primary-100 text-primary-800'}">
                            ${analysis.urgency || 'Normal'}
                        </span>
                        </div>
                    </div>
                    <div class="mb-6">
                        <h6 class="text-sm font-semibold text-gray-700 mb-2 flex items-center"><i class="fas fa-tasks mr-2 text-cyan-600"></i>Acción Requerida</h6>
                        <p class="text-gray-800 leading-relaxed">${analysis.requiredAction || 'No especificada'}</p>
                    </div>
                    ${analysis.keyPoints && analysis.keyPoints.length > 0 ? `
                        <div class="mb-6">
                            <h6 class="text-sm font-semibold text-gray-700 mb-2 flex items-center"><i class="fas fa-key mr-2 text-cyan-600"></i>Puntos Clave</h6>
                            <ul class="list-disc list-inside text-gray-800 space-y-1">
                            ${analysis.keyPoints.map(point => `<li>${point}</li>`).join('')}
                        </ul>
                    </div>
                    ` : ''}
                    <div class="mb-6">
                        <h6 class="text-sm font-semibold text-gray-700 mb-2 flex items-center"><i class="fas fa-heart mr-2 text-cyan-600"></i>Sentimiento</h6>
                        <div>
                            <span class="inline-flex items-center px-3 py-1 rounded-full text-sm font-medium ${analysis.sentiment === 'positivo' ? 'bg-green-100 text-green-800' : analysis.sentiment === 'negativo' ? 'bg-red-100 text-red-800' : 'bg-gray-100 text-gray-800'}">
                            ${analysis.sentiment || 'Neutral'}
                        </span>
                        </div>
                    </div>
                `;
            }
            if (loadingDiv) loadingDiv.style.display = 'none';
            if (container) container.style.display = 'block';
        } else {
            if (container) {
                container.innerHTML = `
                    <div class="bg-red-50 border-l-4 border-red-400 p-4 rounded-r-lg">
                        <div class="flex items-center">
                            <i class="fas fa-exclamation-triangle text-red-600 mr-2"></i>
                            <span class="text-red-700">${data.error || 'Error analizando correo'}</span>
                        </div>
                    </div>
                `;
            }
            if (loadingDiv) loadingDiv.style.display = 'none';
            if (container) container.style.display = 'block';
        }
    } catch (error) {
        console.error('Error:', error);
        if (container) {
            container.innerHTML = `
                <div class="bg-red-50 border-l-4 border-red-400 p-4 rounded-r-lg">
                    <div class="flex items-center">
                        <i class="fas fa-exclamation-triangle text-red-600 mr-2"></i>
                        <span class="text-red-700">Error de conexión al analizar correo</span>
                    </div>
                </div>
            `;
        }
        if (loadingDiv) loadingDiv.style.display = 'none';
        if (container) container.style.display = 'block';
    }
}
