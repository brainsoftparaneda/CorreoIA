#!/bin/bash

# Script para ejecutar la aplicación localmente
echo "🚀 Iniciando EmailAIReplyAssistant localmente..."
echo ""

# Verificar que .NET está instalado
if ! command -v dotnet &> /dev/null; then
    echo "❌ .NET SDK no está instalado. Por favor instálalo desde https://dotnet.microsoft.com/download"
    exit 1
fi

echo "✅ .NET SDK encontrado: $(dotnet --version)"
echo ""

# Restaurar paquetes
echo "📦 Restaurando paquetes..."
dotnet restore EmailAIReplyAssistant.sln

if [ $? -ne 0 ]; then
    echo "❌ Error restaurando paquetes"
    exit 1
fi

echo ""

# Compilar
echo "🔨 Compilando proyecto..."
dotnet build EmailAIReplyAssistant.sln --configuration Debug

if [ $? -ne 0 ]; then
    echo "❌ Error compilando proyecto"
    exit 1
fi

echo ""

# Ejecutar
echo "🌐 Iniciando aplicación en http://localhost:5001"
echo "Presiona Ctrl+C para detener"
echo ""
dotnet run --project EmailAIReplyAssistant.csproj

