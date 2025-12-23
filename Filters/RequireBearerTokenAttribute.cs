using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using EmailAIReplyAssistant.Core.Services;
using Microsoft.Extensions.Logging;

namespace EmailAIReplyAssistant.Filters
{
    public class RequireBearerTokenAttribute : ActionFilterAttribute
    {
        public override void OnActionExecuting(ActionExecutingContext context)
        {
            var logger = context.HttpContext.RequestServices.GetService<ILogger<RequireBearerTokenAttribute>>();
            
            var tokenService = context.HttpContext.RequestServices.GetService<ISimpleTokenService>();
            if (tokenService == null)
            {
                logger?.LogError("ISimpleTokenService no está disponible en el contenedor de dependencias");
                context.Result = new UnauthorizedObjectResult(new { message = "Servicio de autenticación no disponible" });
                return;
            }

            // Obtener header Authorization
            var authHeader = context.HttpContext.Request.Headers["Authorization"].FirstOrDefault();
            logger?.LogDebug("Authorization header recibido: {Header}", authHeader?.Substring(0, Math.Min(50, authHeader?.Length ?? 0)) ?? "null");
            
            if (string.IsNullOrEmpty(authHeader))
            {
                logger?.LogWarning("Header Authorization vacío o no presente");
                context.Result = new UnauthorizedObjectResult(new { message = "Token de autorización requerido" });
                return;
            }

            // Intentar diferentes formatos
            string token = null;
            if (authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                token = authHeader.Substring("Bearer ".Length).Trim();
                logger?.LogDebug("Token extraído con formato Bearer (longitud: {Length})", token.Length);
            }
            else if (authHeader.StartsWith("Token ", StringComparison.OrdinalIgnoreCase))
            {
                token = authHeader.Substring("Token ".Length).Trim();
                logger?.LogDebug("Token extraído con formato Token (longitud: {Length})", token.Length);
            }
            else
            {
                // Intentar usar el header completo como token
                token = authHeader.Trim();
                logger?.LogDebug("Token extraído sin prefijo (longitud: {Length})", token.Length);
            }

            if (string.IsNullOrEmpty(token))
            {
                logger?.LogWarning("No se pudo extraer el token del header Authorization");
                context.Result = new UnauthorizedObjectResult(new { message = "Token de autorización requerido" });
                return;
            }

            logger?.LogDebug("Validando token (primeros 50 caracteres): {Token}", token.Substring(0, Math.Min(50, token.Length)));
            
            var (isValid, userId) = tokenService.ValidateToken(token);

            if (!isValid || !userId.HasValue)
            {
                logger?.LogWarning("Token inválido o expirado. IsValid: {IsValid}, UserId: {UserId}", isValid, userId);
                context.Result = new UnauthorizedObjectResult(new { message = "Token inválido o expirado" });
                return;
            }

            logger?.LogInformation("Token válido para usuario {UserId}", userId.Value);
            
            // Guardar userId en HttpContext.Items para uso en el controlador
            context.HttpContext.Items["UserId"] = userId.Value;
        }
    }
}

