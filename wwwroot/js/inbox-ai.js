// Funciones de IA para respuestas, sugerencias y análisis

// Función para abrir el modal de respuesta IA
async function openAIReplyModal(subject, from) {
    // Primero, obtener el contenido del email
    try {
        showNotification('Cargando contenido del correo...', 'info');
        
        const emailData = await getEmailContent(currentEmailId);
        if (!emailData) {
            showNotification('Error cargando el correo', 'danger');
            return;
        }
        
        // Guardar datos del email para regeneración
        window.currentEmailData = emailData;
        
        // Verificar que el modal existe
        const modalElement = document.getElementById('aiReplyModal');
        if (!modalElement) {
            showNotification('Error: Modal no encontrado', 'danger');
            return;
        }
        
        // Mostrar modal
        showModal('aiReplyModal');
        const container = document.getElementById('aiReplyCarouselContainer');
        const loadingDiv = document.getElementById('aiReplyLoading');
        const contentDiv = document.getElementById('aiReplyContent');
        
        // Verificar que los elementos existen
        if (!container || !loadingDiv || !contentDiv) {
            console.error('Elementos del modal no encontrados:', {
                container: !!container,
                loadingDiv: !!loadingDiv,
                contentDiv: !!contentDiv
            });
            showNotification('Error: Elementos del modal no encontrados', 'danger');
            return;
        }
        
        // Mostrar loading
        loadingDiv.style.display = 'block';
        contentDiv.style.display = 'none';
        container.innerHTML = '';
        
        showModal('aiReplyModal');
        
        // Generar múltiples respuestas con diferentes tonos
        await generateMultipleAIReplies(emailData.body, subject || emailData.subject, from || emailData.from);
        
    } catch (error) {
        console.error('Error opening AI reply modal:', error);
        showNotification('Error: ' + error.message, 'danger');
    }
}

// Función para generar múltiples respuestas con diferentes tonos
async function generateMultipleAIReplies(emailContent, subject, from) {
    const container = document.getElementById('aiReplyCarouselContainer');
    const loadingDiv = document.getElementById('aiReplyLoading');
    const contentDiv = document.getElementById('aiReplyContent');
    
    // Verificar que los elementos existen
    if (!container || !loadingDiv || !contentDiv) {
        console.error('Elementos del modal no encontrados en generateMultipleAIReplies');
        showNotification('Error: Elementos del modal no encontrados', 'danger');
        return;
    }
    
    const tones = [
        { value: 'profesional', label: 'Profesional', icon: 'fas fa-briefcase' },
        { value: 'amigable', label: 'Amigable', icon: 'fas fa-handshake' },
        { value: 'conciso', label: 'Conciso', icon: 'fas fa-bolt' }
    ];
    
    try {
        // Generar todas las respuestas en paralelo
        const replyPromises = tones.map(tone => generateSingleAIReply(tone.value, emailContent, subject, from));
        const replies = await Promise.all(replyPromises);
        
        // Extraer créditos y respuestas
        let creditsToUpdate = null;
        const processedReplies = replies.map((reply, index) => {
            if (reply && typeof reply === 'object' && reply.creditsRemaining !== undefined) {
                if (creditsToUpdate === null) {
                    creditsToUpdate = reply.creditsRemaining;
                }
                return reply.reply || '';
            }
            return typeof reply === 'string' ? reply : '';
        });
        
        // Guardar las respuestas globalmente
        window.currentAIReplies = processedReplies.map((reply, index) => ({
            tone: tones[index].value,
            label: tones[index].label,
            icon: tones[index].icon,
            content: reply
        }));
        
        // Actualizar créditos si están disponibles
        if (creditsToUpdate !== null && typeof updateCreditsDisplay === 'function') {
            updateCreditsDisplay(creditsToUpdate);
        }
        
        // Ocultar loading y mostrar carrusel
        loadingDiv.style.display = 'none';
        contentDiv.style.display = 'block';
        
        // Crear el carrusel
        createAIRepliesCarousel(container);
        
        showNotification('Respuestas generadas exitosamente', 'success');
        
    } catch (error) {
        console.error('Error generating multiple replies:', error);
        loadingDiv.style.display = 'none';
        contentDiv.style.display = 'block';
        container.innerHTML = `
            <div class="bg-red-50 border-l-4 border-red-400 p-4 rounded-r-lg">
                <div class="flex items-center">
                    <i class="fas fa-exclamation-triangle text-red-600 mr-2"></i>
                    <span class="text-red-700">Error generando respuestas: ${error.message}</span>
                </div>
            </div>
        `;
        showNotification('Error generando respuestas: ' + error.message, 'danger');
    }
}

// Función para generar una sola respuesta
async function generateSingleAIReply(tone, emailContent, subject, from) {
    const params = new URLSearchParams();
    addApiKeyToParams(params);
    
    const response = await fetch(`/email/generate-reply?${params}`, {
        method: 'POST',
        headers: {
            'Content-Type': 'application/json'
        },
        body: JSON.stringify({
            emailContent: emailContent,
            tone: tone,
            from: from || '',
            subject: subject || ''
        })
    });
    
    const data = await response.json();
    
    if (!data.success) {
        throw new Error(data.error || 'Error generando respuesta');
    }
    
    // Actualizar créditos si están disponibles en la respuesta
    if (data.creditsRemaining !== undefined && typeof updateCreditsDisplay === 'function') {
        updateCreditsDisplay(data.creditsRemaining);
    }
    
    // Retornar reply y créditos para que generateMultipleAIReplies pueda usarlos
    return {
        reply: data.reply || '',
        creditsRemaining: data.creditsRemaining
    };
}

// Función para crear el carrusel de respuestas
function createAIRepliesCarousel(container) {
    if (!window.currentAIReplies || window.currentAIReplies.length === 0) {
        container.innerHTML = '<div class="bg-yellow-50 border-l-4 border-yellow-400 p-4 rounded-r-lg text-yellow-700">No se pudieron generar respuestas.</div>';
        return;
    }
    
    const carouselId = 'aiRepliesCarousel';
    let currentSlide = 0;
    window.currentAIReplyCarousel = {
        id: carouselId,
        currentSlide: 0,
        totalSlides: window.currentAIReplies.length
    };
    
    // Crear estructura del carrusel con Tailwind
    const carouselHTML = `
        <div id="${carouselId}" class="relative flex flex-col" style="height: 100%; max-height: 100%;">
            <div class="flex space-x-2 justify-center mb-3 flex-shrink-0" style="height: 24px; flex-shrink: 0;">
                ${window.currentAIReplies.map((_, index) => `
                    <button type="button" class="carousel-indicator-btn w-3 h-3 rounded-full transition-all ${index === 0 ? 'bg-primary-500' : 'bg-primary-200'}" 
                            data-slide-index="${index}"
                            id="aiIndicator${index}"
                            aria-label="Respuesta ${index + 1}"></button>
                `).join('')}
            </div>
            <div class="relative overflow-hidden rounded-lg flex-1 min-h-0" style="flex: 1 1 auto; min-height: 0; max-height: calc(100% - 80px);">
                <div class="flex transition-transform duration-300 ease-in-out" id="${carouselId}Slides" style="transform: translateX(0%); height: 100%;">
                ${window.currentAIReplies.map((reply, index) => {
                    const formattedText = formatSuggestionText(reply.content);
                    
                    return `
                        <div class="w-full flex-shrink-0 px-2" data-slide="${index}" style="height: 100%; display: flex; align-items: stretch;">
                            <div class="bg-white rounded-lg border border-gray-200 shadow-sm flex flex-col w-full" style="height: 100%; display: flex; flex-direction: column;">
                                <div class="flex items-center justify-between p-3 pb-2 border-b border-gray-200 flex-shrink-0" style="height: 48px; flex-shrink: 0;">
                                    <div class="flex items-center gap-2">
                                        <i class="${reply.icon || 'fas fa-envelope'} text-lg text-primary-600"></i>
                                        <h5 class="text-sm font-semibold text-gray-900">${reply.label}</h5>
                                    </div>
                                    <span class="inline-flex items-center px-2 py-0.5 rounded-full text-xs font-medium bg-primary-100 text-primary-800">
                                        ${index + 1} de ${window.currentAIReplies.length}
                                    </span>
                                </div>
                                <div class="bg-gray-50 rounded-lg p-4 mb-3 overflow-y-auto border border-gray-200" style="flex: 1 1 auto; min-height: 0; max-height: calc(100% - 110px); overflow-y: auto;">
                                    <div class="text-gray-800 leading-relaxed text-sm">${formattedText}</div>
                                </div>
                                <div class="flex gap-2 p-3 pt-0 flex-shrink-0" style="height: 50px; flex-shrink: 0; margin-top: auto;">
                                    <button class="flex-1 px-3 py-2 bg-primary-600 text-white rounded-lg hover:bg-primary-700 transition-colors font-medium text-sm edit-ai-reply-btn flex items-center justify-center min-w-0" data-index="${index}">
                                        <i class="fas fa-edit mr-1.5 flex-shrink-0"></i><span class="truncate">Editar</span>
                                    </button>
                                    <button class="flex-1 px-3 py-2 bg-green-600 text-white rounded-lg hover:bg-green-700 transition-colors font-medium text-sm send-ai-reply-btn flex items-center justify-center min-w-0" data-index="${index}">
                                        <i class="fas fa-paper-plane mr-1.5 flex-shrink-0"></i><span class="truncate">Enviar</span>
                                    </button>
                                </div>
                            </div>
                        </div>
                    `;
                }).join('')}
                </div>
            </div>
            <div class="flex justify-between items-center mt-3 flex-shrink-0" style="height: 44px; flex-shrink: 0;">
                <button class="carousel-prev-btn px-4 py-2 bg-gray-600 text-white rounded-lg hover:bg-gray-700 transition-colors flex items-center text-sm font-medium">
                    <i class="fas fa-chevron-left mr-2"></i> Anterior
                </button>
                <button class="carousel-next-btn px-4 py-2 bg-gray-600 text-white rounded-lg hover:bg-gray-700 transition-colors flex items-center text-sm font-medium">
                    Siguiente <i class="fas fa-chevron-right ml-2"></i>
                </button>
            </div>
        </div>
    `;
    
    container.innerHTML = carouselHTML;
    
    // Asegurar que todos los slides tengan la misma altura y que los botones sean visibles
    setTimeout(() => {
        const carouselWrapper = document.getElementById(carouselId);
        const slidesContainer = document.getElementById(carouselId + 'Slides');
        if (carouselWrapper && slidesContainer) {
            // Obtener altura del contenedor padre
            const container = carouselWrapper.parentElement;
            if (container) {
                const containerHeight = container.offsetHeight || container.clientHeight;
                
                // Calcular altura disponible: altura total menos indicadores (24px) y botones de navegación (44px) y márgenes (12px)
                const indicatorsHeight = 24;
                const navButtonsHeight = 44;
                const margins = 12;
                const availableHeight = containerHeight - indicatorsHeight - navButtonsHeight - margins;
                
                // Aplicar altura al contenedor de slides
                const slidesWrapper = slidesContainer.parentElement;
                if (slidesWrapper) {
                    slidesWrapper.style.height = availableHeight + 'px';
                    slidesWrapper.style.maxHeight = availableHeight + 'px';
                    slidesWrapper.style.minHeight = availableHeight + 'px';
                }
                slidesContainer.style.height = availableHeight + 'px';
                
                // Asegurar que cada slide tenga la misma altura
                const slides = slidesContainer.querySelectorAll('[data-slide]');
                slides.forEach(slide => {
                    slide.style.height = availableHeight + 'px';
                    const slideContent = slide.querySelector('.bg-white');
                    if (slideContent) {
                        slideContent.style.height = '100%';
                        slideContent.style.display = 'flex';
                        slideContent.style.flexDirection = 'column';
                        
                        // Asegurar que el área de contenido tenga scroll
                        const contentArea = slideContent.querySelector('.bg-gray-50');
                        if (contentArea) {
                            // Calcular altura del área de contenido: altura total menos header (48px) y botones (50px) y márgenes (12px)
                            const contentHeight = availableHeight - 48 - 50 - 12;
                            contentArea.style.maxHeight = contentHeight + 'px';
                            contentArea.style.minHeight = '150px';
                            contentArea.style.overflowY = 'auto';
                        }
                        
                        // Asegurar que los botones estén siempre visibles
                        const buttonsArea = slideContent.querySelector('.flex.gap-2.p-3');
                        if (buttonsArea) {
                            buttonsArea.style.marginTop = 'auto';
                            buttonsArea.style.flexShrink = '0';
                        }
                    }
                });
            }
        }
    }, 250);
    
    // Agregar event listeners
    container.querySelectorAll('.edit-ai-reply-btn').forEach(btn => {
        btn.addEventListener('click', function() {
            const index = parseInt(this.getAttribute('data-index'));
            editAIReply(index);
        });
    });
    
    container.querySelectorAll('.send-ai-reply-btn').forEach(btn => {
        btn.addEventListener('click', function() {
            const index = parseInt(this.getAttribute('data-index'));
            sendAIReplyDirectly(index);
        });
    });
    
    // Funciones para navegar el carrusel
    window.goToAIReplySlide = function(index) {
        const carousel = window.currentAIReplyCarousel;
        if (!carousel) return;
        
        carousel.currentSlide = index;
        const slidesContainer = document.getElementById(carousel.id + 'Slides');
        if (slidesContainer) {
            slidesContainer.style.transform = `translateX(-${index * 100}%)`;
        }
        
        // Actualizar indicadores
        for (let i = 0; i < carousel.totalSlides; i++) {
            const indicator = document.getElementById('aiIndicator' + i);
            if (indicator) {
                indicator.className = `carousel-indicator-btn w-3 h-3 rounded-full transition-all ${i === index ? 'bg-primary-500' : 'bg-primary-200'}`;
            }
        }
    };
    
    window.prevAIReplySlide = function() {
        const carousel = window.currentAIReplyCarousel;
        if (!carousel || carousel.currentSlide === 0) return;
        window.goToAIReplySlide(carousel.currentSlide - 1);
    };
    
    window.nextAIReplySlide = function() {
        const carousel = window.currentAIReplyCarousel;
        if (!carousel || carousel.currentSlide >= carousel.totalSlides - 1) return;
        window.goToAIReplySlide(carousel.currentSlide + 1);
    };
    
    // Agregar event listeners a los indicadores y botones de navegación
    container.querySelectorAll('.carousel-indicator-btn').forEach(btn => {
        btn.addEventListener('click', function() {
            const index = parseInt(this.getAttribute('data-slide-index'));
            window.goToAIReplySlide(index);
        });
    });
    
    const prevBtn = container.querySelector('.carousel-prev-btn');
    const nextBtn = container.querySelector('.carousel-next-btn');
    if (prevBtn) {
        prevBtn.addEventListener('click', function() {
            window.prevAIReplySlide();
        });
    }
    if (nextBtn) {
        nextBtn.addEventListener('click', function() {
            window.nextAIReplySlide();
        });
    }
}

// Función para editar una respuesta desde el carrusel
function editAIReply(index) {
    if (window.currentAIReplies && window.currentAIReplies[index]) {
        const reply = window.currentAIReplies[index];
        const tempDiv = document.createElement('div');
        tempDiv.innerHTML = formatSuggestionText(reply.content);
        const plainText = tempDiv.textContent || tempDiv.innerText || '';
        
        // Crear un modal de edición
        const editModal = document.createElement('div');
        editModal.className = 'hidden fixed inset-0 bg-black bg-opacity-50 z-50 flex items-center justify-center p-4';
        editModal.id = 'editAIReplyModal';
        editModal.setAttribute('onclick', 'if(event.target === this) hideModal(\'editAIReplyModal\')');
        editModal.innerHTML = `
            <div class="bg-white rounded-2xl shadow-2xl max-w-3xl w-full max-h-[90vh] flex flex-col">
                <div class="bg-gradient-to-r from-primary-600 to-primary-700 text-white px-6 py-4 rounded-t-2xl flex justify-between items-center">
                    <h5 class="text-lg font-semibold flex items-center">
                        <i class="fas fa-edit mr-2"></i>Editar Respuesta
                    </h5>
                    <button type="button" class="text-white hover:text-gray-200 transition-colors close-edit-modal-btn">
                        <i class="fas fa-times text-xl"></i>
                    </button>
                </div>
                <div class="flex-1 overflow-y-auto p-6">
                    <div class="mb-4">
                        <label class="block text-sm font-medium text-gray-700 mb-2">Respuesta:</label>
                        <textarea class="w-full px-4 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-primary-500 focus:border-primary-500" id="editAIReplyText" rows="10">${plainText.replace(/</g, '&lt;').replace(/>/g, '&gt;')}</textarea>
                    </div>
                    <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
                        <div>
                            <label class="block text-sm font-medium text-gray-700 mb-2">CC:</label>
                            <input type="text" class="w-full px-3 py-2 text-sm border border-gray-300 rounded-lg focus:ring-2 focus:ring-primary-500 focus:border-primary-500" id="editAIReplyCc" placeholder="correo1@ejemplo.com, correo2@ejemplo.com">
                        </div>
                        <div>
                            <label class="block text-sm font-medium text-gray-700 mb-2">BCC:</label>
                            <input type="text" class="w-full px-3 py-2 text-sm border border-gray-300 rounded-lg focus:ring-2 focus:ring-primary-500 focus:border-primary-500" id="editAIReplyBcc" placeholder="correo@ejemplo.com">
                        </div>
                    </div>
                </div>
                <div class="bg-gray-50 px-6 py-4 rounded-b-2xl flex justify-end gap-2 border-t border-gray-200">
                    <button type="button" class="px-4 py-2 bg-gray-600 text-white rounded-lg hover:bg-gray-700 transition-colors hide-edit-modal-btn">Cancelar</button>
                    <button type="button" class="px-4 py-2 bg-green-600 text-white rounded-lg hover:bg-green-700 transition-colors send-edited-reply-btn" data-index="${index}">
                        <i class="fas fa-paper-plane mr-2"></i>Enviar
                    </button>
                </div>
            </div>
        `;
        
        document.body.appendChild(editModal);
        showModal('editAIReplyModal');
        
        // Agregar event listeners
        const closeBtn = editModal.querySelector('.close-edit-modal-btn');
        if (closeBtn) {
            closeBtn.addEventListener('click', function() {
                hideModal('editAIReplyModal');
            });
        }
        
        const hideBtn = editModal.querySelector('.hide-edit-modal-btn');
        if (hideBtn) {
            hideBtn.addEventListener('click', function() {
                hideModal('editAIReplyModal');
            });
        }
        
        const sendBtn = editModal.querySelector('.send-edited-reply-btn');
        if (sendBtn) {
            sendBtn.addEventListener('click', function() {
                const idx = parseInt(this.getAttribute('data-index'));
                if (typeof sendEditedAIReply === 'function') {
                    sendEditedAIReply(idx);
                }
            });
        }
        
        // Limpiar cuando se cierre
        const closeHandler = function() {
            setTimeout(() => {
                if (editModal && editModal.parentNode) {
                    editModal.remove();
                }
            }, 300);
        };
        editModal.addEventListener('click', function(e) {
            if (e.target === editModal || e.target.closest('.close-edit-modal-btn') || e.target.closest('.hide-edit-modal-btn')) {
                closeHandler();
            }
        });
    }
}

// Función para enviar una respuesta editada
async function sendEditedAIReply(index) {
    const replyText = document.getElementById('editAIReplyText').value;
    const cc = document.getElementById('editAIReplyCc').value;
    const bcc = document.getElementById('editAIReplyBcc').value;
    
    if (!replyText.trim()) {
        showNotification('La respuesta no puede estar vacía', 'warning');
        return;
    }
    
    const requestData = {
        EmailId: currentEmailId,
        ReplyContent: replyText,
        CcRecipients: cc ? cc.split(',').map(s => s.trim()).filter(s => s) : [],
        BccRecipients: bcc ? bcc.split(',').map(s => s.trim()).filter(s => s) : []
    };
    
    const params = new URLSearchParams();
    addApiKeyToParams(params);
    
    try {
        const response = await fetch(`/email/send-reply?${params}`, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json'
            },
            body: JSON.stringify(requestData)
        });
        
        const data = await response.json();
        
        hideModal('editAIReplyModal');
        hideModal('aiReplyModal');
        
        if (data.success) {
            showNotification('✅ Respuesta enviada exitosamente', 'success');
        } else {
            showNotification('❌ Error al enviar: ' + (data.error || 'Error desconocido'), 'danger');
        }
    } catch (error) {
        console.error('Error:', error);
        showNotification('❌ Error de conexión al enviar respuesta', 'danger');
    }
}

// Función para enviar una respuesta directamente desde el carrusel
async function sendAIReplyDirectly(index) {
    if (window.currentAIReplies && window.currentAIReplies[index]) {
        const reply = window.currentAIReplies[index];
        const tempDiv = document.createElement('div');
        tempDiv.innerHTML = formatSuggestionText(reply.content);
        const plainText = tempDiv.textContent || tempDiv.innerText || '';
        
        if (confirm('¿Estás seguro de enviar esta respuesta directamente al destinatario?')) {
            const requestData = {
                EmailId: currentEmailId,
                ReplyContent: plainText,
                CcRecipients: [],
                BccRecipients: []
            };
            
            const params = new URLSearchParams();
            addApiKeyToParams(params);
            
            try {
                const response = await fetch(`/email/send-reply?${params}`, {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json'
                    },
                    body: JSON.stringify(requestData)
                });
                
                const data = await response.json();
                
                hideModal('aiReplyModal');
                
                if (data.success) {
                    showNotification('✅ Respuesta enviada exitosamente', 'success');
                } else {
                    showNotification('❌ Error al enviar: ' + (data.error || 'Error desconocido'), 'danger');
                }
            } catch (error) {
                console.error('Error:', error);
                showNotification('❌ Error de conexión al enviar respuesta', 'danger');
            }
        }
    }
}

async function getEmailContent(emailId) {
    try {
        const params = new URLSearchParams({ format: 'json' });
        addApiKeyToParams(params);
        
        const response = await fetch(`/email/view/${emailId}?${params}`);
        
        // Verificar que la respuesta sea JSON
        const contentType = response.headers.get("content-type");
        if (!contentType || !contentType.includes("application/json")) {
            const text = await response.text();
            console.error('Respuesta no es JSON:', text.substring(0, 200));
            return null;
        }
        
        const emailData = await response.json();
        
        // Verificar si hay error en la respuesta
        if (!emailData.success && emailData.error) {
            console.error('Error obteniendo contenido del email:', emailData.error);
            return null;
        }
        
        return emailData;
    } catch (error) {
        console.error('Error getting email content:', error);
        return null;
    }
}

// Función regenerar respuestas (regenerar todas)
function regenerateAIReply() {
    // Regenerar todas las respuestas
    if (window.currentEmailData) {
        generateMultipleAIReplies(
            window.currentEmailData.body,
            window.currentEmailData.subject,
            window.currentEmailData.from
        );
    } else {
        showNotification('No hay datos del correo para regenerar', 'warning');
    }
}

// Función para actualizar la visualización de créditos en la UI
function updateCreditsDisplay(creditsRemaining) {
    try {
        // Actualizar por ID (método preferido)
        const creditsCount = document.getElementById('creditsCount');
        const creditsDisplay = document.getElementById('creditsDisplay');
        
        if (creditsCount) {
            creditsCount.textContent = creditsRemaining;
        }
        
        if (creditsDisplay) {
            // Actualizar el color según los créditos restantes
            creditsDisplay.className = creditsDisplay.className.replace(/bg-(blue|red|yellow)-500/g, '');
            
            if (creditsRemaining === 0) {
                creditsDisplay.classList.add('bg-red-500');
            } else if (creditsRemaining < 5) {
                creditsDisplay.classList.add('bg-yellow-500');
            } else {
                creditsDisplay.classList.add('bg-blue-500');
            }
            
            // Agregar animación de actualización
            creditsDisplay.style.transition = 'all 0.3s ease';
            creditsDisplay.style.transform = 'scale(1.1)';
            setTimeout(() => {
                creditsDisplay.style.transform = 'scale(1)';
            }, 300);
            
            console.log('✅ Créditos actualizados en UI:', creditsRemaining);
        } else {
            // Fallback: buscar por texto que contenga "créditos"
            const headerElement = document.querySelector('.bg-gradient-to-r.from-primary-600');
            if (headerElement) {
                const creditsBadge = Array.from(headerElement.querySelectorAll('span')).find(span => 
                    span.textContent.includes('créditos') || span.textContent.includes('credits')
                );
                
                if (creditsBadge) {
                    const icon = creditsBadge.querySelector('i');
                    const iconHTML = icon ? icon.outerHTML : '<i class="fas fa-coins mr-1.5 text-xs"></i>';
                    creditsBadge.innerHTML = `${iconHTML}${creditsRemaining} créditos`;
                    
                    // Actualizar color
                    creditsBadge.className = creditsBadge.className.replace(/bg-(blue|red|yellow)-500/g, '');
                    if (creditsRemaining === 0) {
                        creditsBadge.classList.add('bg-red-500');
                    } else if (creditsRemaining < 5) {
                        creditsBadge.classList.add('bg-yellow-500');
                    } else {
                        creditsBadge.classList.add('bg-blue-500');
                    }
                    
                    // Animación
                    creditsBadge.style.transition = 'all 0.3s ease';
                    creditsBadge.style.transform = 'scale(1.1)';
                    setTimeout(() => {
                        creditsBadge.style.transform = 'scale(1)';
                    }, 300);
                }
            }
        }
    } catch (error) {
        console.error('Error actualizando créditos en UI:', error);
    }
}

// Función para obtener créditos actualizados del servidor
async function refreshCredits() {
    try {
        const apiKey = getApiKey();
        if (!apiKey) {
            return;
        }
        
        const params = new URLSearchParams();
        addApiKeyToParams(params);
        
        const response = await fetch(`/email/credits?${params}`);
        const data = await response.json();
        
        if (data.success && data.creditsRemaining !== undefined) {
            updateCreditsDisplay(data.creditsRemaining);
        }
    } catch (error) {
        console.error('Error refrescando créditos:', error);
    }
}

// Función para formatear texto de sugerencia
function formatSuggestionText(text) {
    if (!text) return '';
    
    // Remover prefijos numéricos como "1. **TONO PROFESIONAL**:"
    let cleaned = text.replace(/^\d+\.\s*\*\*[^*]+\*\*:\s*/i, '').trim();
    
    // Detectar si el texto ya contiene HTML válido (no escapado)
    let hasHTML = /<[a-z][\s\S]*>/i.test(cleaned);
    
    // Detectar si el HTML está escapado (como &lt;p&gt;)
    const hasEscapedHTML = /&lt;[a-z]/i.test(cleaned);
    
    if (hasEscapedHTML) {
        // Si el HTML está escapado, decodificarlo usando un elemento temporal
        const tempDiv = document.createElement('div');
        tempDiv.innerHTML = cleaned;
        // Obtener el HTML decodificado
        cleaned = tempDiv.innerHTML;
        
        // Verificar si ahora tiene HTML sin escapar
        if (/<[a-z][\s\S]*>/i.test(cleaned)) {
            hasHTML = true;
        }
    }
    
    if (hasHTML) {
        // Si ya tiene HTML, parsearlo para validarlo y limpiarlo
        const tempDiv = document.createElement('div');
        tempDiv.innerHTML = cleaned;
        
        // Obtener el contenido (esto preserva el HTML válido)
        cleaned = tempDiv.innerHTML;
        
        // Si el HTML está vacío después del parseo, usar el texto original
        if (!cleaned || cleaned.trim() === '') {
            cleaned = text.replace(/^\d+\.\s*\*\*[^*]+\*\*:\s*/i, '').trim();
            // Intentar parsear de nuevo
            const retryDiv = document.createElement('div');
            retryDiv.innerHTML = cleaned;
            cleaned = retryDiv.innerHTML;
        }
    } else {
        // Si no tiene HTML, escapar primero para seguridad
        const escapeDiv = document.createElement('div');
        escapeDiv.textContent = cleaned;
        cleaned = escapeDiv.innerHTML;
        
        // Convertir markdown básico a HTML
        cleaned = cleaned.replace(/\*\*(.*?)\*\*/g, '<strong>$1</strong>');
        cleaned = cleaned.replace(/\*(.*?)\*/g, '<em>$1</em>');
        
        // Convertir saltos de línea a <br>
        cleaned = cleaned.replace(/\n/g, '<br>');
        
        // Convertir dobles saltos de línea en párrafos
        cleaned = cleaned.replace(/(<br>\s*){2,}/g, '</p><p>');
        
        // Envolver en párrafo si no está ya envuelto
        if (!cleaned.startsWith('<p>') && !cleaned.startsWith('<div')) {
            cleaned = '<p>' + cleaned + '</p>';
        }
    }
    
    return cleaned;
}

// Función para extraer el título del tono de la sugerencia
function extractToneTitle(text) {
    const match = text.match(/\*\*([^*]+)\*\*/);
    if (match) {
        return match[1].replace(/TONO\s+/i, '').trim();
    }
    return null;
}
