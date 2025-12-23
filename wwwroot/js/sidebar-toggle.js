// Sidebar Toggle Functionality
// Replicado desde dashboard para todas las vistas

(function() {
    'use strict';
    
    let sidebarCollapsed = false;
    
    function initSidebarToggle() {
        const sidebarToggle = document.getElementById('desktopSidebarToggle');
        const sidebar = document.getElementById('desktopSidebar');
        const mainContent = document.querySelector('.main-content');
        
        if (!sidebarToggle || !sidebar) {
            return;
        }
        
        // Cargar estado desde localStorage
        const savedState = localStorage.getItem('sidebarCollapsed');
        if (savedState === 'true') {
            sidebarCollapsed = true;
            sidebar.classList.add('collapsed');
            if (mainContent) {
                mainContent.classList.add('sidebar-collapsed');
            }
        }
        
        // Event listener para el toggle
        sidebarToggle.addEventListener('click', () => {
            sidebarCollapsed = !sidebarCollapsed;
            
            if (sidebarCollapsed) {
                sidebar.classList.add('collapsed');
                if (mainContent) {
                    mainContent.classList.add('sidebar-collapsed');
                }
            } else {
                sidebar.classList.remove('collapsed');
                if (mainContent) {
                    mainContent.classList.remove('sidebar-collapsed');
                }
            }
            
            // Guardar estado en localStorage
            localStorage.setItem('sidebarCollapsed', sidebarCollapsed.toString());
        });
    }
    
    // Inicializar cuando el DOM esté listo
    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initSidebarToggle);
    } else {
        initSidebarToggle();
    }
})();

