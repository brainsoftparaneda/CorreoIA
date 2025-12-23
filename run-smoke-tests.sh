#!/bin/bash

# Script de pruebas de humo para el frontend web
# Verifica que las páginas principales cargan correctamente

echo "🔥 Ejecutando pruebas de humo para el frontend web..."
echo ""

BASE_URL="${1:-http://localhost:5000}"
FAILED=0
PASSED=0

# Colores para output
GREEN='\033[0;32m'
RED='\033[0;31m'
YELLOW='\033[1;33m'
NC='\033[0m' # No Color

test_endpoint() {
    local url=$1
    local name=$2
    local expected_status=${3:-200}
    
    echo -n "Probando $name... "
    
    response=$(curl -s -o /dev/null -w "%{http_code}" "$BASE_URL$url" 2>/dev/null)
    
    if [ "$response" = "$expected_status" ] || [ "$response" = "302" ] || [ "$response" = "301" ]; then
        echo -e "${GREEN}✓${NC} (Status: $response)"
        ((PASSED++))
        return 0
    else
        echo -e "${RED}✗${NC} (Status: $response, esperado: $expected_status o redirect)"
        ((FAILED++))
        return 1
    fi
}

# Páginas públicas
echo "📄 Páginas Públicas:"
test_endpoint "/" "Home/Index"
test_endpoint "/Home/Landing" "Home/Landing"
test_endpoint "/Auth/Login" "Auth/Login"
test_endpoint "/Auth/Register" "Auth/Register"
test_endpoint "/Auth/ForgotPassword" "Auth/ForgotPassword"
test_endpoint "/Home/About" "Home/About"
test_endpoint "/Home/Privacy" "Home/Privacy"
test_endpoint "/Pricing" "Pricing/Index"
test_endpoint "/Home/AI" "Home/AI"
echo ""

# Páginas protegidas (deben redirigir si no autenticado)
echo "🔒 Páginas Protegidas (deben redirigir):"
test_endpoint "/Home/Dashboard" "Home/Dashboard" "302"
test_endpoint "/Email/Inbox" "Email/Inbox" "302"
test_endpoint "/Settings" "Settings/Index" "302"
test_endpoint "/Analytics" "Analytics/Index" "302"
echo ""

# Archivos estáticos
echo "📦 Archivos Estáticos:"
test_endpoint "/css/site.css" "CSS" "200"
test_endpoint "/js/site.js" "JavaScript" "200"
echo ""

# Rutas de API
echo "🔌 Rutas de API:"
test_endpoint "/Session/Check" "Session/Check" "200"
echo ""

# Manejo de errores
echo "❌ Manejo de Errores:"
response=$(curl -s -o /dev/null -w "%{http_code}" "$BASE_URL/NonExistentRoute/ThatDoesNotExist" 2>/dev/null)
if [ "$response" = "404" ] || [ "$response" = "302" ]; then
    echo -e "Ruta inexistente: ${GREEN}✓${NC} (Status: $response)"
    ((PASSED++))
else
    echo -e "Ruta inexistente: ${RED}✗${NC} (Status: $response, esperado: 404 o redirect)"
    ((FAILED++))
fi
echo ""

# Resumen
echo "━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━"
echo -e "${GREEN}Pruebas pasadas: $PASSED${NC}"
if [ $FAILED -gt 0 ]; then
    echo -e "${RED}Pruebas fallidas: $FAILED${NC}"
    exit 1
else
    echo -e "${GREEN}Pruebas fallidas: $FAILED${NC}"
    echo -e "${GREEN}✅ Todas las pruebas de humo pasaron!${NC}"
    exit 0
fi

