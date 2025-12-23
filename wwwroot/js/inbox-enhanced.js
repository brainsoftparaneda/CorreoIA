// Inbox Enhanced JavaScript
let currentEmailId = null;
let selectedEmails = new Set();
let sortableInstance = null;

// Helper function para parsear JSON de forma segura
async function parseJsonResponse(response) {
    if (!response.ok) {
        throw new Error(`HTTP error! status: ${response.status}`);
    }
    
    const text = await response.text();
    if (!text || text.trim().length === 0) {
        throw new Error('Respuesta vacía del servidor');
    }
    
    try {
        return JSON.parse(text);
    } catch (parseError) {
        console.error('Error parseando JSON:', parseError, 'Respuesta:', text);
        throw new Error('Respuesta inválida del servidor');
    }
}

document.addEventListener('DOMContentLoaded', function() {
    initializeInbox();
    setupEventListeners();
    initializeDragAndDrop();
});

function initializeInbox() {
    // Configuración inicial
    const searchInput = document.getElementById('searchInput');
    if (searchInput) {
        searchInput.addEventListener('keypress', function(e) {
            if (e.key === 'Enter') {
                performSearch();
            }
        });
    }
    
    // Inicializar select all
    const selectAll = document.getElementById('selectAll');
    if (selectAll) {
        selectAll.addEventListener('change', function() {
            const checkboxes = document.querySelectorAll('.email-checkbox');
            checkboxes.forEach(cb => {
                cb.checked = this.checked;
                if (this.checked) {
                    selectedEmails.add(cb.value);
                } else {
                    selectedEmails.delete(cb.value);
                }
            });
            updateBulkActions();
        });
    }
    
    // Inicializar checkboxes individuales
    document.querySelectorAll('.email-checkbox').forEach(checkbox => {
        checkbox.addEventListener('change', function() {
            if (this.checked) {
                selectedEmails.add(this.value);
            } else {
                selectedEmails.delete(this.value);
            }
            updateSelectAllState();
            updateBulkActions();
        });
    });
}

function setupEventListeners() {
    // Sort select
    const sortSelect = document.getElementById('sortSelect');
    if (sortSelect) {
        sortSelect.addEventListener('change', function() {
            applySort(this.value);
        });
    }
}

function initializeDragAndDrop() {
    const emailList = document.getElementById('emailList');
    if (!emailList) return;
    
    // Crear zonas de drop para categorías
    const categories = ['important', 'archive', 'trash'];
    
    // Inicializar SortableJS para drag & drop
    sortableInstance = Sortable.create(emailList, {
        animation: 150,
        handle: '.email-row',
        ghostClass: 'dragging',
        chosenClass: 'selected',
        onEnd: function(evt) {
            const emailId = evt.item.dataset.id;
            const newIndex = evt.newIndex;
            
            // Aquí podrías implementar lógica para mover emails entre categorías
            console.log('Email movido:', emailId, 'a posición:', newIndex);
        }
    });
}

async function loadEmailPreview(emailId) {
    currentEmailId = emailId;
    
    // Marcar como leído visualmente
    const emailRow = document.querySelector(`[data-id="${emailId}"]`);
    if (emailRow) {
        emailRow.classList.remove('border-l-primary-500');
        emailRow.classList.add('border-l-transparent');
        emailRow.dataset.read = 'true';
    }
    
    // Ocultar empty state y mostrar contenido
    document.getElementById('previewEmptyState').classList.add('hidden');
    const previewContent = document.getElementById('previewContent');
    if (previewContent) {
        previewContent.classList.remove('hidden');
    }
    
    // Mostrar botones flotantes cuando el preview está visible
    const floatingButtons = document.getElementById('floatingActionButtons');
    if (floatingButtons && previewContent && !previewContent.classList.contains('hidden')) {
        floatingButtons.classList.remove('hidden');
    }
    
    // Mostrar loading
    const previewBody = document.getElementById('previewBody');
    if (previewBody) {
        previewBody.innerHTML = '<div class="text-center py-8"><div class="inline-block animate-spin rounded-full h-8 w-8 border-b-2 border-primary-600"></div><p class="mt-2 text-sm text-gray-600">Cargando correo...</p></div>';
    }
    
    // Cargar email completo desde API
    try {
        const response = await fetch(`/email/api/emails/${emailId}`);
        if (!response.ok) {
            throw new Error(`HTTP error! status: ${response.status}`);
        }
        
        const data = await parseJsonResponse(response);
        
        if (data.success && data.email) {
            updateEmailPreview(data.email);
            // NO cargar sugerencias automáticamente - solo cuando el usuario haga clic en "Respuestas IA"
        } else {
            // Si el primer endpoint falla, intentar con el endpoint alternativo
            await loadEmailPreviewAlternative(emailId);
        }
    } catch (error) {
        console.error('Error cargando email desde API:', error);
        // Intentar con el endpoint alternativo
        await loadEmailPreviewAlternative(emailId);
    }
}

async function loadEmailPreviewAlternative(emailId) {
    try {
        const apiKey = window.inboxConfig?.apiKey || '';
        const url = `/email/view/${emailId}${apiKey ? `?apiKey=${encodeURIComponent(apiKey)}&format=json` : '?format=json'}`;
        
        const response = await fetch(url);
        if (!response.ok) {
            throw new Error(`HTTP error! status: ${response.status}`);
        }
        
        const data = await parseJsonResponse(response);
        
        if (data.success) {
            updateEmailPreview({
                id: data.id,
                subject: data.subject,
                from: data.from,
                to: data.to,
                body: data.body,
                receivedDateTime: data.receivedDateTime,
                isRead: data.isRead,
                hasAttachments: data.hasAttachments,
                importance: data.importance
            });
            // NO cargar sugerencias automáticamente - solo cuando el usuario haga clic en "Respuestas IA"
        } else {
            showError(data.error || 'Error cargando el correo');
        }
    } catch (error) {
        console.error('Error cargando email alternativo:', error);
        showError('Error cargando el correo');
    }
}

function updateEmailPreview(email) {
    // Actualizar subject
    const previewSubject = document.getElementById('previewSubject');
    if (previewSubject) {
        previewSubject.textContent = email.subject || 'Sin asunto';
    }
    
    // Actualizar from
    const previewFrom = document.getElementById('previewFrom');
    if (previewFrom) {
        previewFrom.textContent = email.from || 'Desconocido';
    }
    
    // Actualizar date
    const previewDate = document.getElementById('previewDate');
    if (previewDate) {
        previewDate.textContent = formatDate(email.receivedDateTime);
    }
    
    // Actualizar body - procesar HTML correctamente
    const previewBody = document.getElementById('previewBody');
    if (previewBody) {
        if (email.body) {
            // Si el body contiene HTML, usar innerHTML directamente
            // Si es texto plano, convertir saltos de línea a <br>
            let bodyContent = email.body;
            
            // Verificar si ya es HTML (contiene tags)
            if (!/<[a-z][\s\S]*>/i.test(bodyContent)) {
                // Es texto plano, convertir saltos de línea
                bodyContent = bodyContent
                    .replace(/\n/g, '<br>')
                    .replace(/\r/g, '')
                    .replace(/  /g, '&nbsp;&nbsp;');
            }
            
            // Procesar referencias CID (Content-ID) en imágenes embebidas
            // Reemplazar las referencias cid: con URLs al endpoint de imágenes embebidas
            bodyContent = bodyContent.replace(
                /<img([^>]+)src=["']cid:([^"']+)["']([^>]*)>/gi,
                (match, beforeSrc, cid, afterSrc) => {
                    // Reemplazar con una URL al endpoint de imágenes embebidas
                    const encodedCid = encodeURIComponent(cid);
                    const imageUrl = `/email/api/emails/${currentEmailId}/embedded-image?cid=${encodedCid}`;
                    return `<img${beforeSrc}src="${imageUrl}"${afterSrc} onerror="this.style.display='none'; this.nextElementSibling?.style.display='block';" style="max-width: 100%; height: auto;"><div class="inline-block p-2 bg-gray-100 border border-gray-300 rounded text-xs text-gray-600" style="display:none;"><i class="fas fa-image mr-1"></i>Imagen embebida no disponible: ${cid}</div>`;
                }
            );
            
            // También manejar referencias CID en otros elementos (background, etc.)
            bodyContent = bodyContent.replace(
                /url\(["']?cid:([^"')]+)["']?\)/gi,
                (match, cid) => {
                    // Remover la referencia CID de URLs de fondo
                    return 'url(data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==)';
                }
            );
            
            // Procesar imágenes externas (que no sean CID) para usar proxy
            // Esto evita problemas de CORS/SameSite con imágenes de firmas de Gmail, etc.
            // Usar un regex más preciso que capture toda la etiqueta img completa
            bodyContent = bodyContent.replace(
                /<img\s+([^>]*?)src\s*=\s*["'](https?:\/\/[^"']+)["']([^>]*?)>/gi,
                (match, beforeSrc, imageUrl, afterSrc) => {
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
                    
                    // Construir el estilo final asegurando que las imágenes estén juntas
                    const styleParts = [];
                    
                    // Preservar max-width si existe, sino agregarlo
                    if (existingStyle.includes('max-width')) {
                        const maxWidthMatch = existingStyle.match(/max-width\s*:\s*[^;]+/i);
                        if (maxWidthMatch) styleParts.push(maxWidthMatch[0]);
                    } else {
                        styleParts.push('max-width: 100%');
                    }
                    
                    // Preservar height si existe, sino agregar auto
                    if (existingStyle.includes('height')) {
                        const heightMatch = existingStyle.match(/height\s*:\s*[^;]+/i);
                        if (heightMatch) styleParts.push(heightMatch[0]);
                    } else {
                        styleParts.push('height: auto');
                    }
                    
                    // Remover márgenes y padding para que las imágenes estén juntas
                    if (!existingStyle.includes('margin')) {
                        styleParts.push('margin: 0');
                    }
                    if (!existingStyle.includes('padding')) {
                        styleParts.push('padding: 0');
                    }
                    
                    // Asegurar display inline-block y vertical-align top
                    if (!existingStyle.includes('display')) {
                        styleParts.push('display: inline-block');
                    }
                    if (!existingStyle.includes('vertical-align')) {
                        styleParts.push('vertical-align: top');
                    }
                    
                    // Preservar otros estilos que no sean los que estamos modificando
                    let otherStyles = existingStyle
                        .replace(/max-width\s*:\s*[^;]+/gi, '')
                        .replace(/height\s*:\s*[^;]+/gi, '')
                        .replace(/margin\s*:\s*[^;]+/gi, '')
                        .replace(/padding\s*:\s*[^;]+/gi, '')
                        .replace(/display\s*:\s*[^;]+/gi, '')
                        .replace(/vertical-align\s*:\s*[^;]+/gi, '')
                        .replace(/;\s*;/g, ';')
                        .replace(/^\s*;\s*|\s*;\s*$/g, '')
                        .trim();
                    
                    if (otherStyles) {
                        styleParts.push(otherStyles);
                    }
                    
                    const finalStyle = styleParts.filter(s => s).join('; ');
                    
                    // Remover el atributo src original y el style si existe
                    allAttributes = allAttributes.replace(/\s*src\s*=\s*["'][^"']*["']/gi, '');
                    allAttributes = allAttributes.replace(/\s*style\s*=\s*["'][^"']*["']/gi, '');
                    
                    // Construir la nueva etiqueta preservando todos los atributos
                    // No usar loading="lazy" para imágenes en el contenido principal ya que están visibles
                    const safeImageUrl = imageUrl.replace(/'/g, "\\'");
                    return `<img ${allAttributes} src="${proxyUrl}" style="${finalStyle}" onerror="handleImageError(this, '${safeImageUrl}')">`;
                }
            );
            
            // También procesar imágenes en estilos CSS (background-image)
            bodyContent = bodyContent.replace(
                /url\(["']?(https?:\/\/[^"')]+)["']?\)/gi,
                (match, imageUrl) => {
                    // Si ya es una URL de nuestro proxy, no hacer nada
                    if (imageUrl.startsWith('/email/api/proxy-image')) {
                        return match;
                    }
                    // Si es una URL externa, usar nuestro proxy
                    const encodedUrl = encodeURIComponent(imageUrl);
                    const proxyUrl = `/email/api/proxy-image?url=${encodedUrl}`;
                    return `url('${proxyUrl}')`;
                }
            );
            
            // Sanitizar el HTML: remover scripts y eventos peligrosos
            // Remover etiquetas <script> y sus contenidos
            bodyContent = bodyContent.replace(/<script[\s\S]*?<\/script>/gi, '');
            
            // Remover atributos de eventos (onclick, onerror, etc.) pero preservar onerror de imágenes que agregamos nosotros
            bodyContent = bodyContent.replace(/\s(on\w+)\s*=\s*["'][^"']*["']/gi, (match, attr) => {
                // Preservar onerror que agregamos nosotros para imágenes
                if (attr === 'onerror' && match.includes('this.style.display')) {
                    return match;
                }
                return ''; // Remover otros eventos
            });
            
            // Extraer y preservar estilos de etiquetas <style> dentro del email
            let styleTags = '';
            const styleMatch = bodyContent.match(/<style[^>]*>([\s\S]*?)<\/style>/gi);
            if (styleMatch) {
                styleTags = styleMatch.join('');
                // Remover las etiquetas style del body para evitar conflictos
                bodyContent = bodyContent.replace(/<style[^>]*>[\s\S]*?<\/style>/gi, '');
            }
            
            // Función para manejar errores de carga de imágenes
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
            
            // Limpiar el contenedor y establecer el HTML preservando estilos
            previewBody.innerHTML = '';
            
            // Si hay estilos en el email, agregarlos primero
            if (styleTags) {
                previewBody.innerHTML = styleTags;
            }
            
            // Agregar el contenido directamente usando innerHTML para preservar la estructura original
            // Esto evita que DOMParser reorganice el contenido
            previewBody.innerHTML += bodyContent;
            
            // Procesar imágenes después de insertar el HTML para agregar atributos necesarios
            const allImages = previewBody.querySelectorAll('img');
            allImages.forEach(img => {
                const src = img.getAttribute('src') || '';
                
                // Remover loading="lazy" si existe, ya que las imágenes en el contenido principal deben cargarse inmediatamente
                // Esto evita que el navegador las reemplace con placeholders
                if (img.getAttribute('loading') === 'lazy') {
                    img.removeAttribute('loading');
                }
                
                // Si la imagen tiene un src que no es válido (CID), ocultarla
                if (src && (src.startsWith('cid:') || src.includes('cid:'))) {
                    img.style.display = 'none';
                    const placeholder = document.createElement('div');
                    placeholder.className = 'email-image-placeholder';
                    placeholder.style.cssText = 'display: inline-block; padding: 8px 12px; background-color: #f3f4f6; border: 1px solid #d1d5db; border-radius: 6px; font-size: 12px; color: #6b7280; margin: 4px 0;';
                    placeholder.innerHTML = `<i class="fas fa-image mr-1"></i><span>Imagen embebida</span>`;
                    if (img.parentNode) {
                        img.parentNode.insertBefore(placeholder, img.nextSibling);
                    }
                } else {
                    // Asegurar que las imágenes tengan max-width si no lo tienen en el estilo inline
                    const currentStyle = img.getAttribute('style') || '';
                    let newStyle = currentStyle;
                    
                    // Agregar estilos para que las imágenes estén juntas
                    if (!newStyle.includes('max-width')) {
                        newStyle = (newStyle ? newStyle + '; ' : '') + 'max-width: 100%;';
                    }
                    if (!newStyle.includes('height')) {
                        newStyle = (newStyle ? newStyle + '; ' : '') + 'height: auto;';
                    }
                    if (!newStyle.includes('margin')) {
                        newStyle = (newStyle ? newStyle + '; ' : '') + 'margin: 0;';
                    }
                    if (!newStyle.includes('padding')) {
                        newStyle = (newStyle ? newStyle + '; ' : '') + 'padding: 0;';
                    }
                    if (!newStyle.includes('display')) {
                        newStyle = (newStyle ? newStyle + '; ' : '') + 'display: inline-block;';
                    }
                    if (!newStyle.includes('vertical-align')) {
                        newStyle = (newStyle ? newStyle + '; ' : '') + 'vertical-align: top;';
                    }
                    
                    img.setAttribute('style', newStyle);
                    
                    // Si no tiene onerror y es una imagen externa, agregarlo
                    if (!img.getAttribute('onerror') && src && (src.startsWith('http') || src.startsWith('/email/api/proxy-image'))) {
                        const safeSrc = src.replace(/'/g, "\\'");
                        img.setAttribute('onerror', `handleImageError(this, '${safeSrc}')`);
                    }
                }
            });
        } else {
            previewBody.innerHTML = '<p class="text-gray-500 italic">Este correo no tiene contenido de texto.</p>';
        }
    }
}

// Variable global para almacenar las sugerencias actuales
let currentSuggestions = [];

function loadAISuggestions() {
    if (!currentEmailId) return;
    
    const container = document.getElementById('suggestionsContainer');
    const panel = document.getElementById('aiSuggestionsPanel');
    if (!container || !panel) return;
    
    // Mostrar el panel de sugerencias
    panel.classList.remove('hidden');
    
    container.innerHTML = '<div class="text-center py-4"><div class="inline-block animate-spin rounded-full h-8 w-8 border-b-2 border-primary-600"></div><p class="mt-2 text-sm text-gray-600">Generando sugerencias...</p></div>';
    
    // Usar el endpoint GET correcto
    const apiKey = window.inboxConfig?.apiKey || '';
    const url = `/email/api/ai/suggestions/${encodeURIComponent(currentEmailId)}${apiKey ? `?apiKey=${encodeURIComponent(apiKey)}` : ''}`;
    
    fetch(url)
        .then(async response => {
            // Verificar que la respuesta sea exitosa
            if (!response.ok) {
                throw new Error(`HTTP error! status: ${response.status}`);
            }
            
            // Verificar que la respuesta tenga contenido
            const text = await response.text();
            if (!text || text.trim().length === 0) {
                throw new Error('Respuesta vacía del servidor');
            }
            
            // Intentar parsear el JSON
            try {
                return JSON.parse(text);
            } catch (parseError) {
                console.error('Error parseando JSON:', parseError, 'Respuesta:', text);
                throw new Error('Respuesta inválida del servidor');
            }
        })
        .then(data => {
            if (data.error || !data.suggestions || data.suggestions.length === 0) {
                container.innerHTML = '<p class="text-sm text-gray-500 text-center py-4">No se pudieron generar sugerencias</p>';
                currentSuggestions = [];
                return;
            }
            
            // Guardar sugerencias en variable global
            currentSuggestions = data.suggestions;
            
            container.innerHTML = data.suggestions.map((suggestion, index) => `
                <div class="suggestion-card bg-white border border-gray-200 rounded-lg p-4">
                    <div class="flex items-start justify-between mb-3">
                        <div class="flex items-center gap-2">
                            <span class="px-2 py-1 bg-primary-100 text-primary-700 rounded text-xs font-semibold">Sugerencia ${index + 1}</span>
                            <span class="text-xs text-gray-500">${suggestion.tone || 'Profesional'}</span>
                        </div>
                    </div>
                    <p class="text-sm text-gray-700 mb-4 whitespace-pre-wrap">${suggestion.text || ''}</p>
                    <div class="flex items-center gap-2">
                        <button onclick="editSuggestion(${index})" 
                                class="flex-1 px-3 py-2 bg-yellow-500 text-white rounded-lg hover:bg-yellow-600 transition-colors text-sm font-medium flex items-center justify-center">
                            <i class="fas fa-edit mr-2"></i>Editar
                        </button>
                        <button onclick="sendSuggestionDirectly(${index})" 
                                class="flex-1 px-3 py-2 bg-green-600 text-white rounded-lg hover:bg-green-700 transition-colors text-sm font-medium flex items-center justify-center">
                            <i class="fas fa-paper-plane mr-2"></i>Enviar
                        </button>
                    </div>
                </div>
            `).join('');
        })
        .catch(error => {
            console.error('Error cargando sugerencias:', error);
            container.innerHTML = '<p class="text-sm text-red-600 text-center py-4">Error generando sugerencias: ' + (error.message || 'Error desconocido') + '</p>';
            currentSuggestions = [];
        });
}

function selectSuggestion(index) {
    document.querySelectorAll('.suggestion-card').forEach((card, i) => {
        if (i === index) {
            card.classList.add('selected');
        } else {
            card.classList.remove('selected');
        }
    });
}

function editSuggestion(index) {
    if (!currentSuggestions || !currentSuggestions[index]) {
        alert('Sugerencia no encontrada');
        return;
    }
    
    const suggestion = currentSuggestions[index];
    const suggestionText = suggestion.text || '';
    
    // Abrir el modal de respuesta con la sugerencia precargada
    openReplyModal(currentEmailId, suggestionText, `suggestion_${index}`);
}

async function sendSuggestionDirectly(index) {
    if (!currentSuggestions || !currentSuggestions[index]) {
        alert('Sugerencia no encontrada');
        return;
    }
    
    if (!currentEmailId) {
        alert('No hay email seleccionado');
        return;
    }
    
    const suggestion = currentSuggestions[index];
    const suggestionText = suggestion.text || '';
    
    // Confirmar antes de enviar
    if (!confirm('¿Estás seguro de enviar esta respuesta directamente al destinatario?')) {
        return;
    }
    
    try {
        const response = await fetch(`/email/api/emails/${currentEmailId}/reply`, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json'
            },
            body: JSON.stringify({
                content: suggestionText,
                useAI: false,
                suggestionId: `suggestion_${index}`
            })
        });

        if (!response.ok) {
            throw new Error(`HTTP error! status: ${response.status}`);
        }

        const data = await parseJsonResponse(response);
        
        if (data.success) {
            alert('✅ Respuesta enviada exitosamente');
            // Ocultar el panel de sugerencias después de enviar
            const panel = document.getElementById('aiSuggestionsPanel');
            if (panel) {
                panel.classList.add('hidden');
            }
            // Opcional: recargar el email para mostrar la respuesta
        } else {
            alert('❌ Error: ' + (data.error || 'Error desconocido'));
        }
    } catch (error) {
        console.error('Error enviando respuesta:', error);
        alert('❌ Error al enviar la respuesta: ' + (error.message || 'Error desconocido'));
    }
}

function showAIReplies(emailId) {
    // Establecer el email actual si no está establecido
    if (!currentEmailId || currentEmailId !== emailId) {
        currentEmailId = emailId;
        // Cargar el preview del email si no está cargado
        const previewContent = document.getElementById('previewContent');
        if (previewContent && !previewContent.classList.contains('hidden')) {
            // El preview ya está visible, solo cargar sugerencias
            loadAISuggestions();
        } else {
            // Cargar el preview primero y luego las sugerencias
            loadEmailPreview(emailId).then(() => {
                loadAISuggestions();
            });
        }
    } else {
        // Ya tenemos el email cargado, solo cargar sugerencias
        loadAISuggestions();
    }
    
    // También intentar abrir modal si existe
    if (typeof openAIReplyModal === 'function') {
        openAIReplyModal(emailId);
    }
    
    // Scroll a sugerencias después de cargar
    setTimeout(() => {
        document.getElementById('aiSuggestionsPanel')?.scrollIntoView({ behavior: 'smooth' });
    }, 500);
}

function updateBulkActions() {
    const count = selectedEmails.size;
    const bulkBar = document.getElementById('bulkActionsBar');
    const countSpan = document.getElementById('selectedCount');
    
    if (count > 0) {
        bulkBar?.classList.remove('hidden');
        if (countSpan) countSpan.textContent = count;
    } else {
        bulkBar?.classList.add('hidden');
    }
}

function updateSelectAllState() {
    const checkboxes = document.querySelectorAll('.email-checkbox');
    const selectAll = document.getElementById('selectAll');
    if (!selectAll) return;
    
    const checkedCount = Array.from(checkboxes).filter(cb => cb.checked).length;
    selectAll.checked = checkedCount === checkboxes.length;
    selectAll.indeterminate = checkedCount > 0 && checkedCount < checkboxes.length;
}

function clearSelection() {
    selectedEmails.clear();
    document.querySelectorAll('.email-checkbox').forEach(cb => cb.checked = false);
    const selectAll = document.getElementById('selectAll');
    if (selectAll) selectAll.checked = false;
    updateBulkActions();
}

async function markSelectedAsRead() {
    if (selectedEmails.size === 0) return;
    
    const emailIds = Array.from(selectedEmails);
    await performBatchAction('mark_read', emailIds);
}

async function markSelectedAsUnread() {
    if (selectedEmails.size === 0) return;
    
    const emailIds = Array.from(selectedEmails);
    await performBatchAction('mark_unread', emailIds);
}

async function archiveSelectedEmails() {
    if (selectedEmails.size === 0) return;
    
    const emailIds = Array.from(selectedEmails);
    await performBatchAction('archive', emailIds);
}

async function addLabelToSelected() {
    if (selectedEmails.size === 0) return;
    
    const label = prompt('Ingresa el nombre de la etiqueta:');
    if (!label) return;
    
    const emailIds = Array.from(selectedEmails);
    await performBatchAction('add_label', emailIds, { label });
}

async function deleteSelectedEmails() {
    if (selectedEmails.size === 0) return;
    
    if (!confirm(`¿Eliminar ${selectedEmails.size} correo(s)?`)) return;
    
    const emailIds = Array.from(selectedEmails);
    await performBatchAction('delete', emailIds);
}

async function performBatchAction(action, emailIds, extraParams = {}) {
    try {
        const response = await fetch('/email/api/emails/batch-action', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json'
            },
            body: JSON.stringify({
                action: action,
                emailIds: emailIds,
                ...extraParams
            })
        });

        const data = await parseJsonResponse(response);
        
        if (data.success) {
            // Mostrar mensaje de éxito
            const successCount = data.successful || 0;
            alert(`Acción completada: ${successCount} de ${data.totalProcessed} emails procesados`);
            // Recargar inbox
            refreshInbox();
            clearSelection();
        } else {
            alert('Error: ' + (data.error || 'Error desconocido'));
        }
    } catch (error) {
        console.error('Error en batch action:', error);
        alert('Error al realizar la acción');
    }
}

function applyFilter(filter) {
    // Actualizar UI de filtros
    document.querySelectorAll('.filter-btn').forEach(btn => {
        btn.classList.remove('bg-primary-600', 'text-white', 'bg-red-600');
        btn.classList.add('bg-gray-100', 'text-gray-700');
    });
    
    const activeBtn = document.querySelector(`[data-filter="${filter}"]`);
    if (activeBtn) {
        activeBtn.classList.remove('bg-gray-100', 'text-gray-700');
        activeBtn.classList.add(filter === 'important' ? 'bg-red-600' : 'bg-primary-600', 'text-white');
    }
    
    // Recargar inbox con filtro usando API
    loadEmailsFromAPI({ filter });
}

function applyAdvancedFilters() {
    const category = document.getElementById('categoryFilter')?.value || '';
    const priority = document.getElementById('priorityFilter')?.value || '';
    const search = document.getElementById('searchInput')?.value || '';
    const filter = document.querySelector('.filter-btn.bg-primary-600, .filter-btn.bg-red-600')?.dataset.filter || 'all';
    
    loadEmailsFromAPI({ category, priority, search, filter });
}

async function loadEmailsFromAPI(params = {}) {
    try {
        const queryParams = new URLSearchParams({
            page: params.page || 1,
            pageSize: params.pageSize || 50,
            sort: params.sort || 'date_desc',
            ...(params.category && { category: params.category }),
            ...(params.priority && { priority: params.priority }),
            ...(params.search && { search: params.search }),
            ...(params.filter && { filter: params.filter })
        });

        const response = await fetch(`/email/api/emails?${queryParams}`);
        if (!response.ok) {
            throw new Error(`HTTP error! status: ${response.status}`);
        }
        
        const data = await parseJsonResponse(response);
        
        if (data.success && data.emails) {
            renderEmailList(data.emails);
            updatePagination(data.pagination);
        }
    } catch (error) {
        console.error('Error cargando emails:', error);
    }
}

function renderEmailList(emails) {
    const emailList = document.getElementById('emailList');
    if (!emailList) return;
    
    if (emails.length === 0) {
        emailList.innerHTML = `
            <div class="flex flex-col items-center justify-center h-full p-8 text-center">
                <div class="w-24 h-24 bg-gray-100 rounded-full flex items-center justify-center mb-4">
                    <i class="fas fa-inbox text-4xl text-gray-400"></i>
                </div>
                <h3 class="text-xl font-semibold text-gray-900 mb-2">No hay correos</h3>
                <p class="text-gray-600">No se encontraron emails con los filtros aplicados</p>
            </div>
        `;
        return;
    }
    
    emailList.innerHTML = emails.map(email => `
        <div class="email-row group relative border-l-4 ${email.isRead ? 'border-l-transparent' : 'border-l-primary-500'} bg-white hover:bg-gray-50 transition-all cursor-pointer"
             data-id="${email.id}"
             data-read="${email.isRead}"
             onclick="loadEmailPreview('${email.id}')">
            <div class="px-4 py-3 flex items-start gap-3">
                <div class="pt-1" onclick="event.stopPropagation()">
                    <input type="checkbox" 
                           class="email-checkbox w-4 h-4 text-primary-600 border-gray-300 rounded focus:ring-2 focus:ring-primary-500"
                           value="${email.id}"
                           onclick="event.stopPropagation(); updateBulkActions()">
                </div>
                <div class="flex-shrink-0">
                    <div class="w-10 h-10 rounded-full flex items-center justify-center text-white font-semibold text-sm ${email.importance === 'high' ? 'bg-red-500' : email.isRead ? 'bg-gray-400' : 'bg-primary-600'}">
                        ${email.from.charAt(0).toUpperCase()}
                    </div>
                </div>
                <div class="flex-1 min-w-0">
                    <div class="flex items-center justify-between mb-1">
                        <p class="text-sm ${email.isRead ? 'text-gray-700' : 'font-semibold text-gray-900'} truncate">
                            ${email.from}
                        </p>
                        <span class="text-xs text-gray-500 whitespace-nowrap ml-2">
                            ${formatDate(email.receivedAt || email.receivedDateTime)}
                        </span>
                    </div>
                    <p class="text-sm ${email.isRead ? 'text-gray-700' : 'font-semibold text-gray-900'} truncate mb-1">
                        ${email.subject || 'Sin asunto'}
                    </p>
                    <p class="text-xs text-gray-500 line-clamp-1">
                        ${email.body?.substring(0, 100) || 'Sin contenido'}...
                    </p>
                </div>
            </div>
        </div>
    `).join('');
    
    // Re-inicializar event listeners para checkboxes
    document.querySelectorAll('.email-checkbox').forEach(checkbox => {
        checkbox.addEventListener('change', function() {
            if (this.checked) {
                selectedEmails.add(this.value);
            } else {
                selectedEmails.delete(this.value);
            }
            updateSelectAllState();
            updateBulkActions();
        });
    });
}

function updatePagination(pagination) {
    // Implementar actualización de controles de paginación
    console.log('Pagination:', pagination);
}

function applySort(sortValue) {
    // Recargar inbox con ordenamiento
    if (typeof loadInbox === 'function') {
        currentSort = sortValue;
        loadInbox(true);
    }
}

function performSearch() {
    const searchInput = document.getElementById('searchInput');
    const query = searchInput?.value || '';
    
    applyAdvancedFilters(); // Usar filtros avanzados que incluyen búsqueda
}

function refreshInbox() {
    if (typeof loadInbox === 'function') {
        loadInbox(true);
    }
}

function deleteEmail(emailId) {
    if (!confirm('¿Eliminar este correo?')) return;
    
    // Implementar llamada API
    console.log('Eliminar email:', emailId);
}

function replyToEmail() {
    if (!currentEmailId) return;
    openReplyModal(currentEmailId);
}

function openReplyModal(emailId, preloadedContent = null, suggestionId = null) {
    // Establecer el email actual
    currentEmailId = emailId;
    
    // Crear o mostrar modal de respuesta
    let modal = document.getElementById('replyModal');
    if (!modal) {
        modal = createReplyModal();
        document.body.appendChild(modal);
    }
    
    // Pre-cargar contenido si hay sugerencia
    if (preloadedContent) {
        const editor = modal.querySelector('#replyContent');
        if (editor) {
            editor.value = preloadedContent;
        }
    }
    
    // Guardar suggestionId si existe
    if (suggestionId) {
        modal.dataset.suggestionId = suggestionId;
        // También agregar como input hidden si no existe
        let suggestionIdInput = modal.querySelector('#suggestionId');
        if (!suggestionIdInput) {
            suggestionIdInput = document.createElement('input');
            suggestionIdInput.type = 'hidden';
            suggestionIdInput.id = 'suggestionId';
            modal.querySelector('form')?.appendChild(suggestionIdInput);
        }
        suggestionIdInput.value = suggestionId;
    }
    
    modal.classList.remove('hidden');
}

function createReplyModal() {
    const modal = document.createElement('div');
    modal.id = 'replyModal';
    modal.className = 'fixed inset-0 bg-black bg-opacity-50 z-50 flex items-center justify-center p-4 hidden';
    modal.innerHTML = `
        <div class="bg-white rounded-xl shadow-xl max-w-2xl w-full max-h-[90vh] flex flex-col">
            <div class="px-6 py-4 border-b border-gray-200 flex items-center justify-between">
                <h3 class="text-xl font-bold text-gray-900">Responder Email</h3>
                <button onclick="closeReplyModal()" class="text-gray-400 hover:text-gray-600">
                    <i class="fas fa-times text-xl"></i>
                </button>
            </div>
            <div class="flex-1 overflow-y-auto p-6">
                <div class="mb-4">
                    <label class="block text-sm font-medium text-gray-700 mb-2">Respuesta</label>
                    <textarea id="replyContent" rows="10" 
                              class="w-full px-4 py-3 border border-gray-300 rounded-lg focus:ring-2 focus:ring-primary-500 focus:border-transparent text-gray-900"
                              placeholder="Escribe tu respuesta aquí..."></textarea>
                </div>
                <div class="mb-4">
                    <label class="flex items-center">
                        <input type="checkbox" id="useAI" class="w-4 h-4 text-primary-600 border-gray-300 rounded">
                        <span class="ml-2 text-sm text-gray-700">Usar sugerencia de IA</span>
                    </label>
                </div>
            </div>
            <div class="px-6 py-4 border-t border-gray-200 flex items-center justify-end gap-3">
                <button onclick="closeReplyModal()" class="px-4 py-2 border border-gray-300 rounded-lg text-gray-700 hover:bg-gray-50">
                    Cancelar
                </button>
                <button onclick="sendReply()" class="px-4 py-2 bg-primary-600 text-white rounded-lg hover:bg-primary-700">
                    <i class="fas fa-paper-plane mr-2"></i>Enviar
                </button>
            </div>
        </div>
    `;
    return modal;
}

function closeReplyModal() {
    const modal = document.getElementById('replyModal');
    if (modal) {
        modal.classList.add('hidden');
        modal.querySelector('#replyContent').value = '';
    }
}

async function sendReply() {
    if (!currentEmailId) return;
    
    const modal = document.getElementById('replyModal');
    const content = modal.querySelector('#replyContent').value;
    const useAI = modal.querySelector('#useAI').checked;
    const suggestionId = modal.dataset.suggestionId || null;
    
    if (!content.trim()) {
        alert('Por favor, escribe una respuesta');
        return;
    }
    
    try {
        const response = await fetch(`/email/api/emails/${currentEmailId}/reply`, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json'
            },
            body: JSON.stringify({
                content: content,
                useAI: useAI,
                suggestionId: suggestionId
            })
        });

        if (!response.ok) {
            throw new Error(`HTTP error! status: ${response.status}`);
        }

        const data = await parseJsonResponse(response);
        
        if (data.success) {
            alert('✅ Respuesta enviada exitosamente');
            closeReplyModal();
            // Ocultar el panel de sugerencias después de enviar
            const panel = document.getElementById('aiSuggestionsPanel');
            if (panel) {
                panel.classList.add('hidden');
            }
            // Opcional: recargar el email para mostrar la respuesta
        } else {
            alert('❌ Error: ' + (data.error || 'Error desconocido'));
        }
    } catch (error) {
        console.error('Error enviando respuesta:', error);
        alert('❌ Error al enviar la respuesta: ' + (error.message || 'Error desconocido'));
    }
}

function showSuggestionModal(suggestion) {
    // Mostrar modal con sugerencia completa
    alert(suggestion.text); // Por ahora, mejorar con un modal más elegante
}

function openComposeModal() {
    // Implementar modal de composición
    console.log('Abrir modal de composición');
}

function formatDate(dateString) {
    if (!dateString) return '';
    const date = new Date(dateString);
    return date.toLocaleDateString('es-ES', { 
        day: 'numeric', 
        month: 'short', 
        year: 'numeric',
        hour: '2-digit',
        minute: '2-digit'
    });
}

function showError(message) {
    // Mostrar notificación de error
    console.error(message);
}

