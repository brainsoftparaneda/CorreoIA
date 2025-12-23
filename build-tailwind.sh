#!/bin/bash

# Script para compilar Tailwind CSS
# Ejecuta este script después de arreglar los permisos de npm si es necesario

echo "Instalando dependencias de Tailwind CSS..."
npm install

if [ $? -eq 0 ]; then
    echo "Compilando Tailwind CSS..."
    npm run build-css
    echo "✅ Tailwind CSS compilado exitosamente en wwwroot/css/tailwind.css"
else
    echo "❌ Error al instalar dependencias."
    echo "Si tienes problemas de permisos, ejecuta:"
    echo "  sudo chown -R $(whoami) ~/.npm"
    echo "Luego vuelve a ejecutar este script."
    exit 1
fi

