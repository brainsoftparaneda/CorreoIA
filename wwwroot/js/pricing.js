// Pricing Page JavaScript
let isAnnual = false;
const plans = {
    free: {
        monthly: 0,
        annual: 0
    },
    basic: {
        monthly: 9.99,
        annual: 99.99
    },
    premium: {
        monthly: 29.99,
        annual: 299.99
    }
};

document.addEventListener('DOMContentLoaded', function() {
    initializeTooltips();
    calculateSavings();
    updatePrices();
});

function toggleBilling() {
    isAnnual = document.getElementById('billingToggle').checked;
    updatePrices();
    calculateSavings();
    
    // Mostrar/ocultar badge de ahorro
    const savingsBadge = document.getElementById('savingsBadge');
    if (isAnnual) {
        savingsBadge.classList.remove('hidden');
    } else {
        savingsBadge.classList.add('hidden');
    }
}

function updatePrices() {
    // Actualizar precio Free
    document.getElementById('freePrice').textContent = '$0';
    
    // Actualizar precio Basic
    const basicPrice = isAnnual ? plans.basic.annual : plans.basic.monthly;
    const basicDisplay = isAnnual ? `${basicPrice}/año` : `$${basicPrice}/mes`;
    document.getElementById('basicPrice').textContent = `$${basicPrice}`;
    document.getElementById('basicAnnualPrice').textContent = isAnnual ? '' : '$99.99/año';
    
    // Actualizar precio Premium
    const premiumPrice = isAnnual ? plans.premium.annual : plans.premium.monthly;
    document.getElementById('premiumPrice').textContent = `$${premiumPrice}`;
    document.getElementById('premiumAnnualPrice').textContent = isAnnual ? '' : '$299.99/año';
    
    // Actualizar texto de período
    const periodTexts = document.querySelectorAll('.text-gray-600');
    periodTexts.forEach(text => {
        if (text.textContent.includes('/mes')) {
            text.textContent = isAnnual ? '/año' : '/mes';
        }
    });
}

function calculateSavings() {
    const planSelect = document.getElementById('calculatorPlan');
    const selectedPlan = planSelect.value;
    const plan = plans[selectedPlan];
    
    const monthlyCost = plan.monthly * 12;
    const annualCost = plan.annual;
    const savings = monthlyCost - annualCost;
    const savingsPercentage = Math.round((savings / monthlyCost) * 100);
    
    // Actualizar calculadora
    document.getElementById('monthlyCost').textContent = `$${plan.monthly}/mes`;
    document.getElementById('annualCost').textContent = `$${plan.annual}/año`;
    document.getElementById('totalSavings').textContent = `$${savings.toFixed(2)}`;
    document.getElementById('savingsPercentage').textContent = `${savingsPercentage}%`;
    
    // Actualizar badge de ahorro
    const savingsAmount = document.getElementById('savingsAmount');
    if (savingsAmount) {
        savingsAmount.textContent = `${savingsPercentage}%`;
    }
}

function selectPlan(planId) {
    const billingCycle = isAnnual ? 'annual' : 'monthly';
    
    // Redirigir a registro o checkout
    if (planId === 'free') {
        window.location.href = '/auth/register?plan=free';
    } else {
        window.location.href = `/billing/subscribe?plan=${planId}&cycle=${billingCycle}`;
    }
}

function toggleFAQ(button) {
    const content = button.nextElementSibling;
    const icon = button.querySelector('i');
    
    // Cerrar otros FAQs
    document.querySelectorAll('.faq-content').forEach(item => {
        if (item !== content && !item.classList.contains('hidden')) {
            item.classList.add('hidden');
            const otherButton = item.previousElementSibling;
            otherButton.classList.remove('active');
            otherButton.querySelector('i').style.transform = 'rotate(0deg)';
        }
    });
    
    // Toggle actual
    content.classList.toggle('hidden');
    button.classList.toggle('active');
    
    if (content.classList.contains('hidden')) {
        icon.style.transform = 'rotate(0deg)';
    } else {
        icon.style.transform = 'rotate(180deg)';
    }
}

function initializeTooltips() {
    const tooltipElements = document.querySelectorAll('[data-tooltip]');
    const tooltip = document.getElementById('tooltip');
    
    tooltipElements.forEach(element => {
        element.addEventListener('mouseenter', function(e) {
            const text = this.getAttribute('data-tooltip');
            tooltip.textContent = text;
            tooltip.classList.remove('hidden');
            
            const rect = this.getBoundingClientRect();
            tooltip.style.left = `${rect.left + rect.width / 2 - tooltip.offsetWidth / 2}px`;
            tooltip.style.top = `${rect.top - tooltip.offsetHeight - 10}px`;
        });
        
        element.addEventListener('mouseleave', function() {
            tooltip.classList.add('hidden');
        });
        
        element.addEventListener('mousemove', function(e) {
            const rect = this.getBoundingClientRect();
            tooltip.style.left = `${e.clientX - tooltip.offsetWidth / 2}px`;
            tooltip.style.top = `${rect.top - tooltip.offsetHeight - 10}px`;
        });
    });
}

// Animación de entrada para las cards
document.addEventListener('DOMContentLoaded', function() {
    const cards = document.querySelectorAll('.bg-white.rounded-2xl');
    cards.forEach((card, index) => {
        card.style.opacity = '0';
        card.style.transform = 'translateY(20px)';
        
        setTimeout(() => {
            card.style.transition = 'opacity 0.5s ease, transform 0.5s ease';
            card.style.opacity = '1';
            card.style.transform = 'translateY(0)';
        }, index * 100);
    });
});

// Efecto parallax en scroll
window.addEventListener('scroll', function() {
    const scrolled = window.pageYOffset;
    const popularCard = document.querySelector('.popular-plan');
    
    if (popularCard) {
        const rate = scrolled * 0.1;
        popularCard.style.transform = `scale(1.05) translateY(${rate * 0.1}px)`;
    }
});

