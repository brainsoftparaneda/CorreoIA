// Scripts del ChatBot Flotante
(function() {
    function openChatbotModal() {
        const modal = document.getElementById('chatbotModal');
        if (!modal) {
            console.error('Modal del chatbot no encontrado');
            return;
        }
        
        // Mostrar modal usando Tailwind (remover hidden, agregar flex)
        modal.classList.remove('hidden');
        modal.classList.add('flex');
        
        // Cargar contenido del chatbot si no está cargado
        const chatbotContent = document.getElementById('chatbotContent');
        if (!chatbotContent) {
            console.error('Contenido del chatbot no encontrado');
            return;
        }
        
        // Si no está cargado, cargar el contenido
        if (!chatbotContent.dataset.loaded || chatbotContent.dataset.loaded === 'false') {
            loadChatbotContent();
        }
    }

    function closeChatbotModal() {
        const modal = document.getElementById('chatbotModal');
        if (modal) {
            // Ocultar modal usando Tailwind (agregar hidden, remover flex)
            modal.classList.add('hidden');
            modal.classList.remove('flex');
        }
    }

    async function loadChatbotContent() {
        const chatbotContent = document.getElementById('chatbotContent');
        if (!chatbotContent) {
            console.error('Contenido del chatbot no encontrado');
            return;
        }
        
        // Mostrar loading
        chatbotContent.innerHTML = `
            <div class="flex items-center justify-center h-full py-12">
                <div class="animate-spin rounded-full h-12 w-12 border-b-2 border-primary-600"></div>
            </div>
        `;
        
        try {
            // Obtener API key de la URL o del contexto global
            const urlParams = new URLSearchParams(window.location.search);
            const apiKey = urlParams.get('apiKey') || (window.chatbotApiKey || '');
            const params = apiKey ? `?apiKey=${encodeURIComponent(apiKey)}` : '';
            
            console.log('Cargando chatbot con API key:', apiKey || 'sin API key');
            
            const response = await fetch(`/chatbot/partial${params}`);
            
            if (!response.ok) {
                throw new Error(`Error HTTP: ${response.status} ${response.statusText}`);
            }
            
            const html = await response.text();
            
            if (!html || html.trim() === '') {
                throw new Error('Respuesta vacía del servidor');
            }
            
            chatbotContent.innerHTML = html;
            chatbotContent.dataset.loaded = 'true';
            
            // Ejecutar scripts dentro del HTML cargado
            const scripts = chatbotContent.querySelectorAll('script');
            scripts.forEach(function(oldScript) {
                const newScript = document.createElement('script');
                Array.from(oldScript.attributes).forEach(attr => {
                    newScript.setAttribute(attr.name, attr.value);
                });
                newScript.appendChild(document.createTextNode(oldScript.innerHTML));
                oldScript.parentNode.replaceChild(newScript, oldScript);
            });
            
            // Inicializar el chatbot después de cargar
            setTimeout(function() {
                if (typeof window.initChatbot === 'function') {
                    window.initChatbot(apiKey);
                }
            }, 200);
        } catch (error) {
            console.error('Error cargando chatbot:', error);
            chatbotContent.innerHTML = `
                <div class="bg-red-50 border-l-4 border-red-400 p-4 m-4 rounded-r-lg">
                    <div class="flex items-center">
                        <i class="fas fa-exclamation-triangle text-red-600 mr-3"></i>
                        <div class="text-red-700">
                            <strong>Error cargando el chatbot</strong>
                            <p class="text-sm mt-1">${error.message || 'Por favor, recarga la página.'}</p>
                        </div>
                    </div>
                </div>
            `;
            chatbotContent.dataset.loaded = 'false';
        }
    }

    // Cerrar modal cuando se hace clic fuera
    document.getElementById('chatbotModal')?.addEventListener('click', function(e) {
        if (e.target === this) {
            closeChatbotModal();
        }
    });
    
    // Hacer funciones globales (sobrescribir cualquier función duplicada)
    window.openChatbotModal = openChatbotModal;
    window.closeChatbotModal = closeChatbotModal;
    
    // Inicializar cuando el DOM esté listo
    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', function() {
            // Asegurar que el modal esté oculto inicialmente
            const modal = document.getElementById('chatbotModal');
            if (modal) {
                modal.classList.add('hidden');
                modal.classList.remove('flex');
            }
        });
    } else {
        // DOM ya está listo
        const modal = document.getElementById('chatbotModal');
        if (modal) {
            modal.classList.add('hidden');
            modal.classList.remove('flex');
        }
    }
})();
