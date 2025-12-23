using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;

namespace EmailAIReplyAssistant.Filters
{
    public class ApiKeyAuthorizationFilter : IAsyncActionFilter
    {
        private readonly ApiKeyService _apiKeyService;

        public ApiKeyAuthorizationFilter(ApiKeyService apiKeyService)
        {
            _apiKeyService = apiKeyService;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            // Obtener API Key de múltiples fuentes
            var apiKey = context.HttpContext.Request.Headers["X-API-Key"].FirstOrDefault() 
                        ?? context.HttpContext.Request.Query["apiKey"].FirstOrDefault()
                        ?? context.HttpContext.Request.Cookies["ApiKey"]
                        ?? context.HttpContext.Session.GetString("ApiKey");

            // Para acciones de API/JSON
            if (context.HttpContext.Request.ContentType?.Contains("application/json") == true)
            {
                context.HttpContext.Request.EnableBuffering();
                var body = await new StreamReader(context.HttpContext.Request.Body).ReadToEndAsync();
                context.HttpContext.Request.Body.Position = 0;
                
                if (string.IsNullOrEmpty(apiKey))
                {
                    // Intentar extraer del cuerpo JSON
                    try
                    {
                        dynamic jsonBody = Newtonsoft.Json.JsonConvert.DeserializeObject(body);
                        apiKey = jsonBody?.apiKey?.ToString() ?? jsonBody?.ApiKey?.ToString();
                    }
                    catch { }
                }
            }

            if (string.IsNullOrEmpty(apiKey))
            {
                // Redirigir a la página principal con error
                context.Result = new RedirectToActionResult("Index", "Home", 
                    new { 
                        error = "API Key is required. Please enter your API key to continue.",
                        returnUrl = context.HttpContext.Request.Path
                    });
                return;
            }

            // Validar la API Key
            var validation = _apiKeyService.ValidateApiKey(apiKey);
            
            if (!validation.IsValid)
            {
                context.Result = new RedirectToActionResult("Index", "Home", 
                    new { 
                        error = validation.Message,
                        apiKey = apiKey
                    });
                return;
            }

            // API Key válida - almacenar información para esta solicitud
            context.HttpContext.Items["ApiKeyInfo"] = validation.ApiKeyInfo;
            context.HttpContext.Items["ApiKey"] = apiKey;
            
            // También almacenar en sesión para futuras solicitudes
            context.HttpContext.Session.SetString("ApiKey", apiKey);

            // Actualizar estadísticas de uso
            if (validation.ApiKeyInfo != null)
            {
                validation.ApiKeyInfo.CreditsUsed++;
                // Aquí podrías guardar en base de datos
            }

            await next();
        }
    }
}