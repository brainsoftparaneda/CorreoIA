#!/bin/bash

# Script para desplegar CorreoIA a Azure App Service
# Uso: ./deploy-correoia.sh

set -e

echo "🚀 Iniciando deployment de CorreoIA..."

# Verificar que estamos en la rama correcta
CURRENT_BRANCH=$(git branch --show-current)
if [ "$CURRENT_BRANCH" != "master" ] && [ "$CURRENT_BRANCH" != "main" ]; then
    echo "⚠️  Advertencia: No estás en la rama master/main. Actual: $CURRENT_BRANCH"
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
read -p "📝 Nombre del App Service (CorreoIA): " APP_SERVICE_NAME

if [ -z "$APP_SERVICE_NAME" ]; then
    APP_SERVICE_NAME="CorreoIA"
fi

echo "📦 Compilando proyecto..."
dotnet publish EmailAIReplyAssistant.csproj -c Release -o ./publish

echo "📦 Creando paquete ZIP..."
cd publish
zip -r ../correoia-publish.zip . -q
cd ..

echo "🚀 Desplegando a Azure App Service: $APP_SERVICE_NAME..."
az webapp deployment source config-zip \
    --resource-group "$RESOURCE_GROUP" \
    --name "$APP_SERVICE_NAME" \
    --src ./correoia-publish.zip

echo "✅ Deployment completado!"
echo "🌐 URL: https://$APP_SERVICE_NAME.azurewebsites.net"

# Limpiar
rm -f ./correoia-publish.zip
rm -rf ./publish

echo "✨ Listo!"

