// Responsive Navigation JavaScript
let tabletSidebarOpen = false;
let mobileDrawerOpen = false;

document.addEventListener('DOMContentLoaded', function() {
    initializeNavigation();
    setupResponsiveHandlers();
});

function initializeNavigation() {
    // Detectar tamaño de pantalla inicial
    handleResize();
    
    // Configurar navegación según tamaño
    window.addEventListener('resize', debounce(handleResize, 250));
}

function handleResize() {
    const width = window.innerWidth;
    
    if (width >= 1024) {
        // Desktop: Sidebar fija
        showDesktopNavigation();
    } else if (width >= 768) {
        // Tablet: Sidebar colapsable
        showTabletNavigation();
    } else {
        // Mobile: Bottom navigation
        showMobileNavigation();
    }
}

function showDesktopNavigation() {
    document.getElementById('desktopSidebar')?.classList.remove('hidden');
    document.getElementById('desktopSidebar')?.classList.add('flex');
    document.getElementById('tabletSidebar')?.classList.add('hidden');
    document.getElementById('tabletMenuButton')?.classList.add('hidden');
    document.getElementById('mobileBottomNav')?.classList.add('hidden');
    document.getElementById('mobileDrawer')?.classList.add('hidden');
    
    // Ajustar contenido principal
    adjustMainContent('desktop');
}

function showTabletNavigation() {
    document.getElementById('desktopSidebar')?.classList.add('hidden');
    document.getElementById('tabletSidebar')?.classList.remove('hidden');
    document.getElementById('tabletMenuButton')?.classList.remove('hidden');
    document.getElementById('mobileBottomNav')?.classList.add('hidden');
    document.getElementById('mobileDrawer')?.classList.add('hidden');
    
    // Cerrar sidebar si estaba abierto
    if (tabletSidebarOpen) {
        closeTabletSidebar();
    }
    
    adjustMainContent('tablet');
}

function showMobileNavigation() {
    document.getElementById('desktopSidebar')?.classList.add('hidden');
    document.getElementById('tabletSidebar')?.classList.add('hidden');
    document.getElementById('tabletMenuButton')?.classList.add('hidden');
    document.getElementById('mobileBottomNav')?.classList.remove('hidden');
    document.getElementById('mobileDrawer')?.classList.remove('hidden');
    
    // Cerrar drawer si estaba abierto
    if (mobileDrawerOpen) {
        closeMobileDrawer();
    }
    
    adjustMainContent('mobile');
}

function adjustMainContent(mode) {
    const mainContent = document.querySelector('main, .main-content, #mainContent');
    if (!mainContent) return;
    
    // Remover clases anteriores
    mainContent.classList.remove('ml-64', 'ml-0', 'pb-16', 'pb-20');
    
    if (mode === 'desktop') {
        mainContent.classList.add('ml-64');
    } else if (mode === 'tablet') {
        mainContent.classList.add('ml-0');
    } else if (mode === 'mobile') {
        mainContent.classList.add('pb-20'); // Espacio para bottom nav
    }
}

function toggleTabletSidebar() {
    const sidebar = document.getElementById('tabletSidebar');
    const overlay = document.getElementById('tabletOverlay');
    
    if (!sidebar || !overlay) return;
    
    tabletSidebarOpen = !tabletSidebarOpen;
    
    if (tabletSidebarOpen) {
        sidebar.classList.remove('-translate-x-full');
        overlay.classList.remove('opacity-0', 'pointer-events-none');
        overlay.classList.add('opacity-100');
        document.body.style.overflow = 'hidden';
    } else {
        sidebar.classList.add('-translate-x-full');
        overlay.classList.add('opacity-0', 'pointer-events-none');
        overlay.classList.remove('opacity-100');
        document.body.style.overflow = '';
    }
}

function openMobileDrawer() {
    const drawer = document.getElementById('mobileDrawer');
    const overlay = document.getElementById('mobileDrawerOverlay');
    
    if (!drawer || !overlay) return;
    
    mobileDrawerOpen = true;
    drawer.classList.remove('-translate-x-full');
    overlay.classList.remove('opacity-0', 'pointer-events-none');
    overlay.classList.add('opacity-100');
    document.body.style.overflow = 'hidden';
}

function closeMobileDrawer() {
    const drawer = document.getElementById('mobileDrawer');
    const overlay = document.getElementById('mobileDrawerOverlay');
    
    if (!drawer || !overlay) return;
    
    mobileDrawerOpen = false;
    drawer.classList.add('-translate-x-full');
    overlay.classList.add('opacity-0', 'pointer-events-none');
    overlay.classList.remove('opacity-100');
    document.body.style.overflow = '';
}

function setupResponsiveHandlers() {
    // Cerrar navegación al hacer click fuera (solo tablet/mobile)
    document.addEventListener('click', function(e) {
        if (window.innerWidth < 1024) {
            const sidebar = document.getElementById('tabletSidebar');
            const drawer = document.getElementById('mobileDrawer');
            
            if (sidebar && !sidebar.contains(e.target) && !e.target.closest('#tabletMenuButton')) {
                if (tabletSidebarOpen) {
                    closeTabletSidebar();
                }
            }
            
            if (drawer && !drawer.contains(e.target) && !e.target.closest('[onclick="openMobileDrawer()"]')) {
                if (mobileDrawerOpen) {
                    closeMobileDrawer();
                }
            }
        }
    });
    
    // Cerrar navegación con ESC
    document.addEventListener('keydown', function(e) {
        if (e.key === 'Escape') {
            if (tabletSidebarOpen) {
                closeTabletSidebar();
            }
            if (mobileDrawerOpen) {
                closeMobileDrawer();
            }
        }
    });
}

function closeTabletSidebar() {
    tabletSidebarOpen = false;
    const sidebar = document.getElementById('tabletSidebar');
    const overlay = document.getElementById('tabletOverlay');
    
    if (sidebar) sidebar.classList.add('-translate-x-full');
    if (overlay) {
        overlay.classList.add('opacity-0', 'pointer-events-none');
        overlay.classList.remove('opacity-100');
    }
    document.body.style.overflow = '';
}

function debounce(func, wait) {
    let timeout;
    return function executedFunction(...args) {
        const later = () => {
            clearTimeout(timeout);
            func(...args);
        };
        clearTimeout(timeout);
        timeout = setTimeout(later, wait);
    };
}

// Exportar funciones globales
window.toggleTabletSidebar = toggleTabletSidebar;
window.openMobileDrawer = openMobileDrawer;
window.closeMobileDrawer = closeMobileDrawer;

