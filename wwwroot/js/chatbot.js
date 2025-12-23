// Variables globales del chatbot
window.chatbotConversationHistory = window.chatbotConversationHistory || [];
window.chatbotApiKey = window.chatbotApiKey || '';

// Función para enviar mensaje - GLOBAL
window.sendChatbotMessage = async function(event) {
    if (event) {
        event.preventDefault();
        event.stopPropagation();
    }
    
    const messageInput = document.getElementById('messageInput');
    if (!messageInput) return false;
    
    const message = messageInput.value.trim();
    
    if (!message) return false;
    
    // Limpiar mensaje de bienvenida
    const welcomeMsg = document.querySelector('.welcome-message');
    if (welcomeMsg) {
        welcomeMsg.remove();
    }
    
    // Agregar mensaje del usuario
    window.addChatbotMessage('user', message);
    messageInput.value = '';
    
    // Deshabilitar el botón mientras se procesa
    const sendButton = document.getElementById('sendButton');
    if (sendButton) {
        sendButton.disabled = true;
    }
    
    // Mostrar indicador de escritura
    const typingId = window.showChatbotTypingIndicator();
    
    try {
        const params = new URLSearchParams();
        if (window.chatbotApiKey) {
            params.append('apiKey', window.chatbotApiKey);
        }
        
        const response = await fetch(`/chatbot/send-message?${params}`, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json'
            },
            body: JSON.stringify({
                message: message,
                conversationHistory: window.chatbotConversationHistory
            })
        });
        
        const data = await response.json();
        
        window.removeChatbotTypingIndicator(typingId);
        
        if (data.success) {
            window.addChatbotMessage('assistant', data.response);
            
            window.chatbotConversationHistory.push({
                role: 'user',
                content: message,
                timestamp: new Date().toISOString()
            });
            window.chatbotConversationHistory.push({
                role: 'assistant',
                content: data.response,
                timestamp: data.timestamp || new Date().toISOString()
            });
        } else {
            window.addChatbotMessage('assistant', `Error: ${data.error || 'No se pudo procesar el mensaje'}`);
        }
    } catch (error) {
        window.removeChatbotTypingIndicator(typingId);
        console.error('Error:', error);
        window.addChatbotMessage('assistant', 'Error de conexión. Por favor, intenta nuevamente.');
    } finally {
        // Rehabilitar el botón
        if (sendButton) {
            sendButton.disabled = false;
        }
        // Volver a enfocar el input
        if (messageInput) {
            messageInput.focus();
        }
    }
    
    return false;
};

// Función para agregar mensaje - GLOBAL (ACTUALIZADA para HTML)
window.addChatbotMessage = function(role, content) {
    const messagesContainer = document.getElementById('chatMessages');
    if (!messagesContainer) return;
    
    const messageDiv = document.createElement('div');
    messageDiv.className = `message ${role}`;
    
    const bubble = document.createElement('div');
    bubble.className = 'message-bubble';
    
    // Renderizar HTML en lugar de texto plano
    if (role === 'assistant') {
        // Para respuestas del asistente, renderizar HTML
        bubble.innerHTML = content;
    } else {
        // Para mensajes del usuario, usar texto plano (escapado)
        bubble.textContent = content;
    }
    
    const time = document.createElement('div');
    time.className = 'message-time';
    time.textContent = new Date().toLocaleTimeString('es-ES', { 
        hour: '2-digit', 
        minute: '2-digit' 
    });
    
    messageDiv.appendChild(bubble);
    messageDiv.appendChild(time);
    messagesContainer.appendChild(messageDiv);
    
    messagesContainer.scrollTop = messagesContainer.scrollHeight;
};

// Función para mostrar indicador de escritura - GLOBAL
window.showChatbotTypingIndicator = function() {
    const messagesContainer = document.getElementById('chatMessages');
    if (!messagesContainer) return null;
    
    const typingDiv = document.createElement('div');
    typingDiv.className = 'message assistant';
    typingDiv.id = 'chatbot-typing-indicator';
    
    const bubble = document.createElement('div');
    bubble.className = 'message-bubble';
    bubble.innerHTML = '<div class="typing-indicator"><span></span><span></span><span></span></div>';
    
    typingDiv.appendChild(bubble);
    messagesContainer.appendChild(typingDiv);
    messagesContainer.scrollTop = messagesContainer.scrollHeight;
    
    return 'chatbot-typing-indicator';
};

// Función para remover indicador - GLOBAL
window.removeChatbotTypingIndicator = function(id) {
    const indicator = document.getElementById(id);
    if (indicator) {
        indicator.remove();
    }
};

// Función para sugerencias - GLOBAL
window.sendSuggestedQuestion = function(button) {
    // Prevenir múltiples ejecuciones
    if (button.dataset.processing === 'true') {
        return;
    }
    
    button.dataset.processing = 'true';
    
    const question = button.textContent.trim() || button.dataset.question;
    const messageInput = document.getElementById('messageInput');
    
    if (messageInput && question) {
        messageInput.value = question;
        const fakeEvent = { 
            preventDefault: () => {}, 
            stopPropagation: () => {},
            target: messageInput
        };
        window.sendChatbotMessage(fakeEvent);
    }
    
    // Resetear después de un breve delay
    setTimeout(() => {
        button.dataset.processing = 'false';
    }, 1000);
};

// Función de inicialización - GLOBAL
window.initChatbot = function(apiKey) {
    if (apiKey) {
        window.chatbotApiKey = apiKey;
    }
    
    const messageInput = document.getElementById('messageInput');
    if (messageInput) {
        messageInput.focus();
        
        // Agregar listener para Enter
        messageInput.addEventListener('keypress', function(e) {
            if (e.key === 'Enter') {
                e.preventDefault();
                window.sendChatbotMessage(e);
            }
        });
    }
    
    // Usar event delegation para los botones de sugerencias
    const chatbotContainer = document.getElementById('chatbotContent');
    if (chatbotContainer) {
        // Remover listener anterior si existe
        if (window.handleSuggestedQuestionClick) {
            chatbotContainer.removeEventListener('click', window.handleSuggestedQuestionClick);
        }
        
        // Nuevo listener
        window.handleSuggestedQuestionClick = function(e) {
            const suggestedBtn = e.target.closest('.suggested-question-btn');
            if (suggestedBtn) {
                e.preventDefault();
                e.stopPropagation();
                e.stopImmediatePropagation();
                window.sendSuggestedQuestion(suggestedBtn);
                return false;
            }
        };
        
        chatbotContainer.addEventListener('click', window.handleSuggestedQuestionClick);
    }
};
