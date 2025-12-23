# Despliegue de CorreoIA en Azure App Service

Este proyecto está configurado para desplegarse en Azure App Service como la aplicación web principal.

## Configuración de Azure App Service

### Nombre del App Service
- **CorreoIA**

### Configuración de Deployment

1. **Archivo `.deployment`**: Especifica que el proyecto a compilar es `EmailAIReplyAssistant.csproj`

2. **Archivo `web.config`**: Configuración para IIS/Azure App Service

### Variables de Entorno Requeridas

Configurar en Azure Portal > Configuration > Application Settings:

- `ConnectionStrings:DefaultConnection` - Cadena de conexión a la base de datos
- `AzureAd:ClientId` - Client ID de Azure AD
- `AzureAd:ClientSecret` - Client Secret de Azure AD
- `AzureAd:TenantId` - Tenant ID de Azure AD
- `GoogleOAuth:ClientId` - Client ID de Google OAuth
- `GoogleOAuth:ClientSecret` - Client Secret de Google OAuth
- `DeepSeek:ApiKey` - API Key de DeepSeek
- `JWT:SecretKey` - Clave secreta para JWT (debe ser la misma que en ApiMobile)
- `JWT:Issuer` - Emisor del token JWT
- `JWT:Audience` - Audiencia del token JWT
- `Flow:ApiKey` - API Key de Flow (pagos)
- `Flow:SecretKey` - Secret Key de Flow

### Puertos

El App Service debe estar configurado para escuchar en:
- HTTP: Puerto 80 (Azure lo maneja automáticamente)
- HTTPS: Puerto 443 (Azure lo maneja automáticamente)

### Endpoints Disponibles

- `/` - Página principal
- `/home/dashboard` - Dashboard principal
- `/email/inbox` - Bandeja de entrada
- `/api/*` - Endpoints de API (si se requieren)
- `/swagger` - Documentación Swagger (si está habilitada)

### Deployment desde GitHub Actions

El pipeline `azure-pipelines.yml` está configurado para:
- Compilar el proyecto web
- Publicar en la carpeta de artefactos
- Desplegar al App Service "CorreoIA"

### Deployment Manual

```bash
# Desde la rama master/main
dotnet publish -c Release -o ./publish
# Luego subir la carpeta publish al App Service
```

## Separación de Proyectos

- **CorreoIA** (master/main): Aplicación web MVC principal
- **ApiMobile** (rama ApiMobile): API REST para aplicaciones móviles

Ambos proyectos comparten:
- `EmailAIReplyAssistant.Core` - Lógica de negocio
- `EmailAIReplyAssistant.Data` - Acceso a datos
- `EmailAIReplyAssistant.Models` - Modelos de datos

Pero se despliegan en App Services separados para:
- Escalabilidad independiente
- Configuración separada
- Monitoreo independiente

