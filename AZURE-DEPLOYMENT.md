# Guía de Despliegue en Azure App Services

Esta guía explica cómo desplegar los dos proyectos en Azure App Services separados.

## Estructura de Proyectos

### 1. CorreoIA (Aplicación Web Principal)
- **Rama**: `master` o `main`
- **Proyecto**: `EmailAIReplyAssistant.csproj`
- **App Service**: `CorreoIA`
- **Tipo**: Aplicación Web MVC

### 2. ApiMobile (API REST para Móviles)
- **Rama**: `ApiMobile`
- **Proyecto**: `EmailAIReplyAssistant.Api/EmailAIReplyAssistant.Api.csproj`
- **App Service**: `ApiMobile`
- **Tipo**: API REST

## Configuración en Azure Portal

### Paso 1: Crear App Services

1. **App Service: CorreoIA**
   - Crear nuevo App Service en Azure Portal
   - Nombre: `CorreoIA`
   - Runtime Stack: `.NET 8`
   - Operating System: `Windows` o `Linux`
   - Plan: Crear o usar existente

2. **App Service: ApiMobile**
   - Crear nuevo App Service en Azure Portal
   - Nombre: `ApiMobile`
   - Runtime Stack: `.NET 8`
   - Operating System: `Windows` o `Linux`
   - Plan: Crear o usar existente

### Paso 2: Configurar Deployment Center

#### Para CorreoIA:
1. Ir a `CorreoIA` > Deployment Center
2. Seleccionar fuente: `GitHub` o `Local Git`
3. Si es GitHub:
   - Repositorio: Tu repositorio
   - Rama: `master` o `main`
   - Configurar el archivo `.deployment` en la raíz

#### Para ApiMobile:
1. Ir a `ApiMobile` > Deployment Center
2. Seleccionar fuente: `GitHub` o `Local Git`
3. Si es GitHub:
   - Repositorio: Tu repositorio
   - Rama: `ApiMobile`
   - Configurar el archivo `.deployment` en `EmailAIReplyAssistant.Api/.deployment`

### Paso 3: Configurar Application Settings

#### CorreoIA - Configuration > Application Settings:

```json
{
  "ConnectionStrings:DefaultConnection": "Server=...;Database=...;User=...;Password=...;",
  "AzureAd:ClientId": "...",
  "AzureAd:ClientSecret": "...",
  "AzureAd:TenantId": "...",
  "GoogleOAuth:ClientId": "...",
  "GoogleOAuth:ClientSecret": "...",
  "DeepSeek:ApiKey": "...",
  "JWT:SecretKey": "...",
  "JWT:Issuer": "CorreoIA",
  "JWT:Audience": "CorreoIA",
  "Flow:ApiKey": "...",
  "Flow:SecretKey": "...",
  "ASPNETCORE_ENVIRONMENT": "Production"
}
```

#### ApiMobile - Configuration > Application Settings:

```json
{
  "ConnectionStrings:DefaultConnection": "Server=...;Database=...;User=...;Password=...;",
  "AzureAd:ClientId": "...",
  "AzureAd:ClientSecret": "...",
  "AzureAd:TenantId": "...",
  "GoogleOAuth:ClientId": "...",
  "GoogleOAuth:ClientSecret": "...",
  "DeepSeek:ApiKey": "...",
  "JWT:SecretKey": "...",
  "JWT:Issuer": "CorreoIA",
  "JWT:Audience": "CorreoIA",
  "ASPNETCORE_ENVIRONMENT": "Production"
}
```

**IMPORTANTE**: `JWT:SecretKey`, `JWT:Issuer` y `JWT:Audience` deben ser **idénticos** en ambos App Services para que los tokens funcionen.

### Paso 4: Configurar CORS (Solo para ApiMobile)

En `ApiMobile` > CORS:
- Agregar orígenes permitidos:
  - `https://correoia.azurewebsites.net` (URL de CorreoIA)
  - `http://localhost:5001` (para desarrollo local)
  - Agregar otros orígenes según sea necesario

### Paso 5: Configurar Custom Domains (Opcional)

#### CorreoIA:
- Agregar dominio personalizado: `correoia.tudominio.com`
- Configurar SSL/TLS

#### ApiMobile:
- Agregar dominio personalizado: `api.tudominio.com` o `api-mobile.tudominio.com`
- Configurar SSL/TLS

## Deployment Manual

### Opción 1: Desde Visual Studio / VS Code

#### Para CorreoIA:
1. Abrir `EmailAIReplyAssistant.sln`
2. Click derecho en `EmailAIReplyAssistant` > Publish
3. Seleccionar `Azure` > `Azure App Service (Windows)` o `Azure App Service (Linux)`
4. Seleccionar `CorreoIA`
5. Publicar

#### Para ApiMobile:
1. Abrir `EmailAIReplyAssistant.sln`
2. Click derecho en `EmailAIReplyAssistant.Api` > Publish
3. Seleccionar `Azure` > `Azure App Service (Windows)` o `Azure App Service (Linux)`
4. Seleccionar `ApiMobile`
5. Publicar

### Opción 2: Desde Azure CLI

#### Para CorreoIA:
```bash
# Desde la rama master
dotnet publish EmailAIReplyAssistant.csproj -c Release -o ./publish
cd publish
zip -r ../correoia.zip .
az webapp deployment source config-zip --resource-group <ResourceGroup> --name CorreoIA --src ../correoia.zip
```

#### Para ApiMobile:
```bash
# Desde la rama ApiMobile
cd EmailAIReplyAssistant.Api
dotnet publish EmailAIReplyAssistant.Api.csproj -c Release -o ./publish
cd publish
zip -r ../../apimobile.zip .
az webapp deployment source config-zip --resource-group <ResourceGroup> --name ApiMobile --src ../../apimobile.zip
```

### Opción 3: Desde GitHub Actions

Los archivos `azure-pipelines.yml` están configurados para:
- **CorreoIA**: Se despliega desde la rama `master` o `main`
- **ApiMobile**: Se despliega desde la rama `ApiMobile`

Configurar en GitHub:
1. Settings > Secrets and variables > Actions
2. Agregar secret: `AZURE_WEBAPP_PUBLISH_PROFILE` (descargar desde Azure Portal)
3. Los pipelines se ejecutarán automáticamente en cada push

## Verificación Post-Deployment

### CorreoIA:
- ✅ `https://correoia.azurewebsites.net` - Debe mostrar la página principal
- ✅ `https://correoia.azurewebsites.net/home/dashboard` - Debe mostrar el dashboard

### ApiMobile:
- ✅ `https://apimobile.azurewebsites.net/swagger` - Debe mostrar Swagger UI
- ✅ `https://apimobile.azurewebsites.net/api/auth/login` - Debe responder (POST)

## Troubleshooting

### Error: "No se puede encontrar el proyecto"
- Verificar que el archivo `.deployment` apunte al proyecto correcto
- Verificar que el proyecto esté en la rama correcta

### Error: "Token inválido"
- Verificar que `JWT:SecretKey` sea idéntico en ambos App Services
- Verificar que `JWT:Issuer` y `JWT:Audience` coincidan

### Error: CORS
- Verificar configuración de CORS en ApiMobile
- Agregar la URL de CorreoIA a los orígenes permitidos

### Error: Base de datos
- Verificar que la cadena de conexión sea correcta
- Verificar que el firewall de Azure Database permita conexiones desde los App Services

## URLs de Producción

- **CorreoIA**: `https://correoia.azurewebsites.net`
- **ApiMobile**: `https://apimobile.azurewebsites.net`

## Monitoreo

Configurar Application Insights en ambos App Services para:
- Logs de aplicación
- Métricas de rendimiento
- Errores y excepciones
- Trazabilidad de requests

