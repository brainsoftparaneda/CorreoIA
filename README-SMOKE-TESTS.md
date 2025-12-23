# Pruebas de Humo para Frontend Web

Este documento describe las pruebas de humo implementadas para el frontend web de EmailAIReplyAssistant.

## Descripción

Las pruebas de humo verifican que las funcionalidades básicas del frontend web funcionan correctamente. Son pruebas rápidas que validan:

- ✅ Páginas públicas cargan correctamente
- ✅ Páginas protegidas redirigen cuando no hay autenticación
- ✅ Archivos estáticos se sirven correctamente
- ✅ Manejo de errores funciona (404 para rutas inexistentes)
- ✅ Headers de seguridad están presentes

## Ejecutar Pruebas

### Opción 1: Script Bash (Recomendado)

```bash
# Ejecutar contra servidor local (puerto 5000 por defecto)
./run-smoke-tests.sh

# Ejecutar contra servidor específico
./run-smoke-tests.sh http://localhost:5005
```

### Opción 2: Pruebas xUnit (Requiere compilación)

```bash
# Compilar y ejecutar pruebas
dotnet test EmailAIReplyAssistant.SmokeTests/EmailAIReplyAssistant.SmokeTests.csproj
```

## Páginas Probadas

### Páginas Públicas
- `/` - Home/Index
- `/Home/Landing` - Landing page
- `/Auth/Login` - Página de login
- `/Auth/Register` - Página de registro
- `/Auth/ForgotPassword` - Recuperación de contraseña
- `/Home/About` - Acerca de
- `/Home/Privacy` - Privacidad
- `/Pricing` - Precios
- `/Home/AI` - Página de IA

### Páginas Protegidas
- `/Home/Dashboard` - Dashboard (debe redirigir si no autenticado)
- `/Email/Inbox` - Bandeja de entrada (debe redirigir si no autenticado)
- `/Settings` - Configuración (debe redirigir si no autenticado)
- `/Analytics` - Analytics (debe redirigir si no autenticado)

### Archivos Estáticos
- `/css/site.css` - CSS principal
- `/js/site.js` - JavaScript principal

### Rutas de API
- `/Session/Check` - Verificación de sesión

## Criterios de Éxito

Una prueba pasa si:
- ✅ La respuesta HTTP es 200 (OK)
- ✅ La respuesta HTTP es 302/301 (Redirect) - válido para páginas protegidas
- ✅ La respuesta HTTP es 404 (Not Found) - válido para rutas inexistentes
- ❌ La respuesta HTTP es 500 (Internal Server Error) - **FALLA**

## Integración CI/CD

Para integrar en pipelines de CI/CD:

```yaml
# Ejemplo para Azure Pipelines
- task: Bash@3
  displayName: 'Ejecutar pruebas de humo'
  inputs:
    targetType: 'inline'
    script: |
      ./run-smoke-tests.sh $(WebAppUrl)
```

## Notas

- Las pruebas asumen que el servidor está corriendo
- Las pruebas no requieren autenticación (solo verifican redirecciones)
- Para pruebas más exhaustivas, usar las pruebas de integración xUnit

