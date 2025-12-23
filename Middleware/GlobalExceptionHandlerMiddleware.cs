using System.Net;
using System.Text.Json;

namespace EmailAIReplyAssistant.Api.Middleware
{
    public class GlobalExceptionHandlerMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<GlobalExceptionHandlerMiddleware> _logger;
        private readonly IWebHostEnvironment _environment;

        public GlobalExceptionHandlerMiddleware(
            RequestDelegate next,
            ILogger<GlobalExceptionHandlerMiddleware> logger,
            IWebHostEnvironment environment)
        {
            _next = next;
            _logger = logger;
            _environment = environment;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error no manejado en la API. Path: {Path}, Method: {Method}", 
                    context.Request.Path, context.Request.Method);
                
                await HandleExceptionAsync(context, ex);
            }
        }

        private async Task HandleExceptionAsync(HttpContext context, Exception exception)
        {
            context.Response.ContentType = "application/json";
            var response = context.Response;

            // Estructura base de respuesta de error
            object errorResponse;
            int statusCode = 500;

            // Determinar código de estado y mensaje según el tipo de excepción
            switch (exception)
            {
                case UnauthorizedAccessException:
                    statusCode = (int)HttpStatusCode.Unauthorized;
                    errorResponse = new
                    {
                        success = false,
                        message = "Token de autenticación expirado o inválido. Por favor, reconecta tu cuenta de email.",
                        error = "AuthenticationError",
                        errorType = "AuthenticationError",
                        retryable = false,
                        action = "reconnect_account",
                        timestamp = DateTime.UtcNow,
                        path = context.Request.Path,
                        method = context.Request.Method
                    };
                    break;

                // Microsoft.Graph no disponible en Web MVC - comentado
                /*
                case Microsoft.Graph.ServiceException graphEx:
                    statusCode = (int)graphEx.ResponseStatusCode;
                    var errorCode = graphEx.ResponseHeaders?.GetValues("x-ms-error-code")?.FirstOrDefault() 
                        ?? (graphEx.Message.Contains("InvalidAuthenticationToken") ? "InvalidAuthenticationToken"
                        : graphEx.Message.Contains("TokenExpired") ? "TokenExpired"
                        : graphEx.Message.Contains("ErrorTimeoutExpired") ? "ErrorTimeoutExpired"
                        : "GraphApiError");
                    
                    var isRetryable = errorCode == "ErrorTimeoutExpired" || 
                                     ((int)graphEx.ResponseStatusCode >= 500 && (int)graphEx.ResponseStatusCode < 600);
                    
                    errorResponse = new
                    {
                        success = false,
                        message = GetGraphErrorMessage(errorCode, graphEx.Message),
                        error = errorCode,
                        errorType = "GraphApiError",
                        retryable = isRetryable,
                        action = (errorCode == "InvalidAuthenticationToken" || errorCode == "TokenExpired") 
                            ? "reconnect_account" 
                            : (isRetryable ? "retry" : "contact_support"),
                        timestamp = DateTime.UtcNow,
                        path = context.Request.Path,
                        method = context.Request.Method
                    };
                    break;
                */

                case HttpRequestException httpEx:
                    statusCode = (int)HttpStatusCode.BadGateway;
                    errorResponse = new
                    {
                        success = false,
                        message = "Error al conectar con el proveedor de email. Por favor, intenta nuevamente.",
                        error = "ConnectionError",
                        errorType = "ConnectionError",
                        retryable = true,
                        action = "retry",
                        timestamp = DateTime.UtcNow,
                        path = context.Request.Path,
                        method = context.Request.Method
                    };
                    break;

                case TaskCanceledException:
                case TimeoutException:
                    statusCode = (int)HttpStatusCode.RequestTimeout;
                    errorResponse = new
                    {
                        success = false,
                        message = "La solicitud tardó demasiado tiempo. Por favor, intenta nuevamente.",
                        error = "Timeout",
                        errorType = "TimeoutError",
                        retryable = true,
                        action = "retry",
                        timestamp = DateTime.UtcNow,
                        path = context.Request.Path,
                        method = context.Request.Method
                    };
                    break;

                // DbUpdateException removido - no disponible en Web MVC sin EF Core

                default:
                    statusCode = (int)HttpStatusCode.InternalServerError;
                    errorResponse = new
                    {
                        success = false,
                        message = "Error interno del servidor",
                        error = exception.Message,
                        errorType = exception.GetType().Name,
                        retryable = false,
                        action = "contact_support",
                        details = _environment.IsDevelopment() ? exception.ToString() : null,
                        timestamp = DateTime.UtcNow,
                        path = context.Request.Path,
                        method = context.Request.Method
                    };
                    break;
            }

            response.StatusCode = statusCode;

            var jsonResponse = JsonSerializer.Serialize(errorResponse, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = false
            });

            await response.WriteAsync(jsonResponse);
        }

        private string GetGraphErrorMessage(string errorCode, string defaultMessage)
        {
            return errorCode switch
            {
                "InvalidAuthenticationToken" => "Token de autenticación inválido. Por favor, reconecta tu cuenta de Outlook.",
                "TokenExpired" => "El token de acceso ha expirado. Por favor, reconecta tu cuenta de Outlook.",
                "InvalidGrant" => "La autorización ha expirado. Por favor, reconecta tu cuenta de Outlook.",
                "Request_ResourceNotFound" => "El recurso solicitado no fue encontrado.",
                "MailboxNotEnabledForRESTAPI" => "El buzón no está habilitado para la API REST.",
                "ErrorItemNotFound" => "El elemento solicitado no fue encontrado.",
                "ErrorTimeoutExpired" => "La solicitud tardó demasiado tiempo. Por favor, intenta nuevamente.",
                _ => $"Error al conectar con Microsoft Graph: {defaultMessage}. Por favor, intenta nuevamente."
            };
        }
    }
}
