# Comunicación Web MVC con API Externa

## Arquitectura

La aplicación Web MVC se comunica con la API externa (App Service `apicorreoia`) mediante HTTP/REST para mantener redundancia y separación de proyectos.

## Configuración

### appsettings.json

```json
{
  "ApiSettings": {
    "BaseUrl": "https://apicorreoia.azurewebsites.net",
    "TimeoutSeconds": 30,
    "RetryAttempts": 3
  }
}
```

### Servicio IApiClientService

El servicio `IApiClientService` proporciona métodos para comunicarse con la API:

- `GetAsync<T>(endpoint, apiKey)` - GET request
- `PostAsync<T>(endpoint, data, apiKey)` - POST request
- `PutAsync<T>(endpoint, data, apiKey)` - PUT request
- `DeleteAsync(endpoint, apiKey)` - DELETE request
- `SendAsync(request, apiKey)` - Request personalizado

## Uso en Controladores

```csharp
public class EmailController : Controller
{
    private readonly IApiClientService _apiClient;
    
    public EmailController(IApiClientService apiClient)
    {
        _apiClient = apiClient;
    }
    
    public async Task<IActionResult> GetEmails()
    {
        var apiKey = HttpContext.Session.GetString("ApiKey");
        var emails = await _apiClient.GetAsync<List<EmailMessage>>(
            "/api/emails", 
            apiKey
        );
        return View(emails);
    }
}
```

## Endpoints de la API

La API expone los siguientes endpoints principales:

- `/api/mobile/accounts/connect` - Conectar cuenta de email
- `/api/emails` - Obtener emails
- `/api/ai/analyze-email` - Analizar email con IA
- `/api/ai/generate-requirement` - Generar requerimientos

## Ventajas

1. **Redundancia**: Web y API en App Services separados
2. **Escalabilidad**: Escalar independientemente
3. **Mantenibilidad**: Cambios en API no afectan directamente la web
4. **Reutilización**: La API puede ser usada por otras aplicaciones

## Desarrollo Local

Para desarrollo local, actualiza `appsettings.Development.json`:

```json
{
  "ApiSettings": {
    "BaseUrl": "https://localhost:7001"
  }
}
```
