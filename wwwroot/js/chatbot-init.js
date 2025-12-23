// Inicializar chatbot cuando se carga el contenido
(function() {
    function initializeChatbot() {
        const chatbotContent = document.getElementById('chatbotContent');
        if (chatbotContent && chatbotContent.dataset.loaded === 'true') {
            setTimeout(function() {
                if (typeof window.initChatbot === 'function') {
                    // Obtener API key del contexto
                    const urlParams = new URLSearchParams(window.location.search);
                    const apiKey = urlParams.get('apiKey') || window.chatbotApiKey || '';
                    window.initChatbot(apiKey);
                }
            }, 100);
        }
    }
    
    // Ejecutar cuando el DOM esté listo
    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initializeChatbot);
    } else {
        initializeChatbot();
    }
})();
