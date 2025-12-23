# EmailAIReplyAssistant.Api

API REST independiente para aplicaciones móviles.

## Estructura del Proyecto

Este proyecto está separado de la solución principal y tiene su propia solución independiente (`EmailAIReplyAssistant.Api.sln`).

### Solución Independiente

- **Archivo**: `EmailAIReplyAssistant.Api/EmailAIReplyAssistant.Api.sln`
- **Proyecto Principal**: `EmailAIReplyAssistant.Api.csproj`

### Dependencias (Referencias de Proyecto)

El proyecto API tiene referencias a proyectos compartidos (definidas en `.csproj`):
- **EmailAIReplyAssistant.Core**: Lógica de negocio compartida
- **EmailAIReplyAssistant.Data**: Acceso a datos  
- **EmailAIReplyAssistant.Models**: Modelos de datos

**Nota**: Estos proyectos deben estar en el mismo repositorio en las rutas relativas:
- `../EmailAIReplyAssistant.Core/`
- `../EmailAIReplyAssistant.Data/`
- `../EmailAIReplyAssistant.Models/`

## Desarrollo Local

### Prerrequisitos

- .NET 8 SDK
- MySQL/MariaDB (o base de datos configurada)
- Variables de entorno configuradas (ver `appsettings.json`)

### Ejecutar el Proyecto

**Opción 1: Usando la solución independiente**
```bash
# Desde el directorio EmailAIReplyAssistant.Api
cd EmailAIReplyAssistant.Api
dotnet sln EmailAIReplyAssistant.Api.sln restore
dotnet sln EmailAIReplyAssistant.Api.sln build
dotnet run --project EmailAIReplyAssistant.Api.csproj
```

**Opción 2: Directamente desde el proyecto**
```bash
# Desde el directorio EmailAIReplyAssistant.Api
dotnet restore
dotnet build
dotnet run
```

La API estará disponible en: `http://localhost:5002` (configurado en `Properties/launchSettings.json`)

### Compilar

```bash
dotnet build
```

### Publicar

```bash
dotnet publish -c Release -o ./publish
```

## Deployment

### Azure App Service

- **App Service**: `apicorreoia`
- **Rama**: `ApiMobile`
- **Archivo de deployment**: `.deployment`

### Deployment Manual

Ver `README-AZURE.md` para instrucciones detalladas.

## Endpoints

- `/swagger` - Documentación Swagger/OpenAPI
- `/api/auth/*` - Autenticación
- `/api/emails/*` - Gestión de emails
- `/api/ai/*` - Funcionalidades de IA
- `/api/mobile/accounts/*` - Gestión de cuentas móviles

## Configuración

Ver `appsettings.json` para configuración de:
- Base de datos
- OAuth (Google, Microsoft)
- JWT tokens
- DeepSeek API
- Logging (NLog)

## Trabajo Independiente

### Ventajas de la Solución Independiente

- ✅ Puedes abrir solo el proyecto API en Visual Studio/VS Code
- ✅ Compilación más rápida (solo el proyecto API)
- ✅ Desarrollo independiente sin afectar la solución principal
- ✅ Deployment separado a Azure App Service `apicorreoia`

### Abrir en Visual Studio

```bash
# Abrir solo la solución API
cd EmailAIReplyAssistant.Api
start EmailAIReplyAssistant.Api.sln  # Windows
open EmailAIReplyAssistant.Api.sln    # macOS
```

### Abrir en VS Code

```bash
# Abrir solo el directorio API
cd EmailAIReplyAssistant.Api
code .
```

## Notas

- Este proyecto es independiente de la solución principal (`EmailAIReplyAssistant.sln`)
- Comparte los proyectos Core, Data y Models mediante referencias de proyecto
- Las referencias están definidas en `EmailAIReplyAssistant.Api.csproj`
- Para desarrollo completo, asegúrate de que los proyectos Core, Data y Models estén disponibles en las rutas relativas
