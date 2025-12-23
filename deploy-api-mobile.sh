#!/bin/bash

# Script para desplegar ApiMobile a Azure App Service
# Uso: ./deploy-api-mobile.sh

set -e

echo "🚀 Iniciando deployment de ApiMobile..."

# Verificar que estamos en la rama correcta
CURRENT_BRANCH=$(git branch --show-current)
if [ "$CURRENT_BRANCH" != "ApiMobile" ]; then
    echo "⚠️  Advertencia: No estás en la rama ApiMobile. Actual: $CURRENT_BRANCH"
    read -p "¿Continuar de todos modos? (y/n) " -n 1 -r
    echo
    if [[ ! $REPLY =~ ^[Yy]$ ]]; then
        exit 1
    fi
fi

# Verificar que Azure CLI está instalado
if ! command -v az &> /dev/null; then
    echo "❌ Azure CLI no está instalado. Por favor instálalo desde https://aka.ms/InstallAzureCLI"
    exit 1
fi

# Verificar que estás logueado en Azure
if ! az account show &> /dev/null; then
    echo "🔐 Iniciando sesión en Azure..."
    az login
fi

# Solicitar información
read -p "📝 Nombre del Resource Group: " RESOURCE_GROUP
read -p "📝 Nombre del App Service (ApiMobile): " APP_SERVICE_NAME

if [ -z "$APP_SERVICE_NAME" ]; then
    APP_SERVICE_NAME="ApiMobile"
fi

echo "📦 Compilando proyecto..."
cd EmailAIReplyAssistant.Api
dotnet publish -c Release -o ./publish

echo "📦 Creando paquete ZIP..."
cd publish
zip -r ../../apimobile-publish.zip . -q
cd ../..

echo "🚀 Desplegando a Azure App Service: $APP_SERVICE_NAME..."
az webapp deployment source config-zip \
    --resource-group "$RESOURCE_GROUP" \
    --name "$APP_SERVICE_NAME" \
    --src ./apimobile-publish.zip

echo "✅ Deployment completado!"
echo "🌐 URL: https://$APP_SERVICE_NAME.azurewebsites.net"
echo "📚 Swagger: https://$APP_SERVICE_NAME.azurewebsites.net/swagger"

# Limpiar
rm -f ./apimobile-publish.zip
rm -rf ./EmailAIReplyAssistant.Api/publish

echo "✨ Listo!"

