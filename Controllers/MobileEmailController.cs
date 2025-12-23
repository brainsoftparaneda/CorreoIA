using EmailAIReplyAssistant.Filters;
using EmailAIReplyAssistant.Models;
using EmailAIReplyAssistant.Models.Requests;
using EmailAIReplyAssistant.Models.Responses;
using EmailAIReplyAssistant.Core.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EmailAIReplyAssistant.Controllers
{
    /// <summary>
    /// Controlador API REST para aplicación móvil Flutter
    /// Proporciona endpoints CRUD para gestión de correos
    /// </summary>
    [Route("api/mobile/emails")]
    [ApiController]
    [Produces("application/json")]
    public class MobileEmailController : ControllerBase
    {
        private readonly ApiKeyService _apiKeyService;
        private readonly MobileEmailServiceHelper _emailServiceHelper;
        private readonly ILogger<MobileEmailController> _logger;

        public MobileEmailController(
            ApiKeyService apiKeyService,
            MobileEmailServiceHelper emailServiceHelper,
            ILogger<MobileEmailController> logger)
        {
            _apiKeyService = apiKeyService;
            _emailServiceHelper = emailServiceHelper;
            _logger = logger;
        }

        /// <summary>
        /// Obtiene la API Key del request (header, query o body)
        /// </summary>
        private string? GetApiKey()
        {
            return Request.Headers["X-API-Key"].FirstOrDefault()
                ?? Request.Query["apiKey"].FirstOrDefault()
                ?? Request.Cookies["ApiKey"];
        }

        /// <summary>
        /// Valida la API Key y retorna información de validación
        /// </summary>
        private async Task<(bool isValid, string? apiKey, string? error)> ValidateApiKeyAsync()
        {
            var apiKey = GetApiKey();
            
            if (string.IsNullOrEmpty(apiKey))
            {
                return (false, null, "API Key requerida. Proporcione X-API-Key header, query parameter 'apiKey' o cookie 'ApiKey'");
            }

            var validation = await _apiKeyService.ValidateApiKeyAsync(apiKey);
            
            if (!validation.IsValid)
            {
                return (false, apiKey, validation.Message ?? "API Key inválida");
            }

            return (true, apiKey, null);
        }

        /// <summary>
        /// GET /api/mobile/emails
        /// Lista correos con paginación y filtros
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetEmails([FromQuery] MobileEmailListRequest? request)
        {
            try
            {
                // Validar API Key
                var (isValid, apiKey, error) = await ValidateApiKeyAsync();
                if (!isValid)
                {
                    return StatusCode(401, new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = error,
                        StatusCode = 401
                    });
                }

                request ??= new MobileEmailListRequest();

                // Obtener servicio de email para la cuenta
                var (emailService, account) = await _emailServiceHelper.GetEmailServiceForAccountAsync(
                    apiKey!, 
                    request.AccountId, 
                    request.Provider);

                if (emailService == null || account == null)
                {
                    return StatusCode(404, new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = "No se encontró cuenta de email configurada. Por favor, configure una cuenta primero.",
                        StatusCode = 404
                    });
                }

                // Verificar autenticación del servicio
                if (!emailService.IsUserAuthenticated())
                {
                    return StatusCode(401, new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = "La cuenta de email no está autenticada. Por favor, reautentique la cuenta.",
                        StatusCode = 401
                    });
                }

                // Obtener correos
                List<EmailMessage> emails;
                
                if (!string.IsNullOrEmpty(request.Search))
                {
                    emails = await emailService.SearchEmailsAsync(request.Search);
                }
                else
                {
                    emails = await emailService.GetInboxEmailsAsync(request.PageSize * request.Page);
                }

                // Aplicar filtros
                if (request.Filter == "unread")
                {
                    emails = emails.Where(e => !e.IsRead).ToList();
                }
                else if (request.Filter == "read")
                {
                    emails = emails.Where(e => e.IsRead).ToList();
                }

                // Aplicar ordenamiento
                emails = request.Sort?.ToLower() switch
                {
                    "subject" => emails.OrderBy(e => e.Subject).ToList(),
                    "from" => emails.OrderBy(e => e.From).ToList(),
                    _ => emails.OrderByDescending(e => e.ReceivedDateTime).ToList()
                };

                // Paginación
                var totalCount = emails.Count;
                var totalPages = (int)Math.Ceiling(totalCount / (double)request.PageSize);
                var pagedEmails = emails
                    .Skip((request.Page - 1) * request.PageSize)
                    .Take(request.PageSize)
                    .ToList();

                return Ok(new MobileApiResponse<MobilePagedResponse<EmailMessage>>
                {
                    Success = true,
                    Data = new MobilePagedResponse<EmailMessage>
                    {
                        Items = pagedEmails,
                        Page = request.Page,
                        PageSize = request.PageSize,
                        TotalCount = totalCount,
                        TotalPages = totalPages,
                        HasNext = request.Page < totalPages,
                        HasPrevious = request.Page > 1
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo lista de correos");
                return StatusCode(500, new MobileApiResponse<object>
                {
                    Success = false,
                    Message = "Error interno del servidor",
                    Error = ex.Message,
                    StatusCode = 500
                });
            }
        }

        /// <summary>
        /// GET /api/mobile/emails/{id}
        /// Obtiene un correo específico por ID
        /// </summary>
        [HttpGet("{id}")]
        public async Task<IActionResult> GetEmailById(string id, [FromQuery] string? accountId, [FromQuery] string? provider)
        {
            try
            {
                // Validar API Key
                var (isValid, apiKey, error) = await ValidateApiKeyAsync();
                if (!isValid)
                {
                    return StatusCode(401, new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = error,
                        StatusCode = 401
                    });
                }

                // Obtener servicio de email
                var (emailService, account) = await _emailServiceHelper.GetEmailServiceForAccountAsync(
                    apiKey!, accountId, provider);

                if (emailService == null || account == null)
                {
                    return StatusCode(404, new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = "No se encontró cuenta de email configurada",
                        StatusCode = 404
                    });
                }

                // Obtener correo
                var email = await emailService.GetEmailByIdAsync(id);

                if (email == null)
                {
                    return StatusCode(404, new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = $"Correo con ID '{id}' no encontrado",
                        StatusCode = 404
                    });
                }

                return Ok(new MobileApiResponse<EmailMessage>
                {
                    Success = true,
                    Data = email
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo correo {EmailId}", id);
                return StatusCode(500, new MobileApiResponse<object>
                {
                    Success = false,
                    Message = "Error interno del servidor",
                    Error = ex.Message,
                    StatusCode = 500
                });
            }
        }

        /// <summary>
        /// POST /api/mobile/emails
        /// Envía un correo nuevo
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> SendEmail([FromBody] MobileSendEmailRequest request)
        {
            try
            {
                // Validar request
                if (string.IsNullOrEmpty(request.To) || string.IsNullOrEmpty(request.Body))
                {
                    return BadRequest(new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = "Los campos 'To' y 'Body' son requeridos",
                        StatusCode = 400
                    });
                }

                // Validar API Key
                var (isValid, apiKey, error) = await ValidateApiKeyAsync();
                if (!isValid)
                {
                    return StatusCode(401, new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = error,
                        StatusCode = 401
                    });
                }

                // Obtener servicio de email
                var (emailService, account) = await _emailServiceHelper.GetEmailServiceForAccountAsync(
                    apiKey!, request.AccountId, request.Provider);

                if (emailService == null || account == null)
                {
                    return StatusCode(404, new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = "No se encontró cuenta de email configurada",
                        StatusCode = 404
                    });
                }

                // Crear EmailReply para enviar (reutilizando la estructura existente)
                var reply = new EmailReply
                {
                    OriginalEmailId = "new", // Indicador de correo nuevo
                    ReplyContent = request.Body,
                    CcRecipients = request.Cc ?? new List<string>(),
                    BccRecipients = request.Bcc ?? new List<string>()
                };

                // Nota: El servicio actual solo tiene SendReplyAsync, necesitaríamos un SendEmailAsync
                // Por ahora, retornamos un error indicando que esta funcionalidad necesita implementación
                return StatusCode(501, new MobileApiResponse<object>
                {
                    Success = false,
                    Message = "Envío de correos nuevos no implementado aún. Use el endpoint de respuesta.",
                    StatusCode = 501
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error enviando correo");
                return StatusCode(500, new MobileApiResponse<object>
                {
                    Success = false,
                    Message = "Error interno del servidor",
                    Error = ex.Message,
                    StatusCode = 500
                });
            }
        }

        /// <summary>
        /// POST /api/mobile/emails/{id}/reply
        /// Responde a un correo
        /// </summary>
        [HttpPost("{id}/reply")]
        public async Task<IActionResult> ReplyToEmail(string id, [FromBody] MobileReplyEmailRequest request)
        {
            try
            {
                // Validar request
                if (string.IsNullOrEmpty(request.ReplyContent))
                {
                    return BadRequest(new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = "El campo 'ReplyContent' es requerido",
                        StatusCode = 400
                    });
                }

                // Validar API Key
                var (isValid, apiKey, error) = await ValidateApiKeyAsync();
                if (!isValid)
                {
                    return StatusCode(401, new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = error,
                        StatusCode = 401
                    });
                }

                // Obtener servicio de email
                var (emailService, account) = await _emailServiceHelper.GetEmailServiceForAccountAsync(
                    apiKey!, request.AccountId, request.Provider);

                if (emailService == null || account == null)
                {
                    return StatusCode(404, new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = "No se encontró cuenta de email configurada",
                        StatusCode = 404
                    });
                }

                // Crear EmailReply
                var reply = new EmailReply
                {
                    OriginalEmailId = id,
                    ReplyContent = request.ReplyContent,
                    CcRecipients = request.Cc ?? new List<string>(),
                    BccRecipients = request.Bcc ?? new List<string>()
                };

                // Enviar respuesta
                var success = await emailService.SendReplyAsync(reply);

                if (!success)
                {
                    return StatusCode(500, new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = "Error al enviar la respuesta",
                        StatusCode = 500
                    });
                }

                return Ok(new MobileApiResponse<object>
                {
                    Success = true,
                    Message = "Respuesta enviada exitosamente"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error respondiendo correo {EmailId}", id);
                return StatusCode(500, new MobileApiResponse<object>
                {
                    Success = false,
                    Message = "Error interno del servidor",
                    Error = ex.Message,
                    StatusCode = 500
                });
            }
        }

        /// <summary>
        /// PUT /api/mobile/emails/{id}/read
        /// Marca un correo como leído o no leído
        /// </summary>
        [HttpPut("{id}/read")]
        public async Task<IActionResult> MarkAsRead(string id, [FromBody] bool isRead = true)
        {
            try
            {
                // Validar API Key
                var (isValid, apiKey, error) = await ValidateApiKeyAsync();
                if (!isValid)
                {
                    return StatusCode(401, new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = error,
                        StatusCode = 401
                    });
                }

                // Nota: Esta funcionalidad requiere implementación en IEmailService
                // Por ahora, retornamos un error indicando que necesita implementación
                return StatusCode(501, new MobileApiResponse<object>
                {
                    Success = false,
                    Message = "Marcar como leído/no leído no implementado aún",
                    StatusCode = 501
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error marcando correo {EmailId} como leído", id);
                return StatusCode(500, new MobileApiResponse<object>
                {
                    Success = false,
                    Message = "Error interno del servidor",
                    Error = ex.Message,
                    StatusCode = 500
                });
            }
        }

        /// <summary>
        /// DELETE /api/mobile/emails/{id}
        /// Elimina un correo
        /// </summary>
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteEmail(string id, [FromQuery] string? accountId, [FromQuery] string? provider)
        {
            try
            {
                // Validar API Key
                var (isValid, apiKey, error) = await ValidateApiKeyAsync();
                if (!isValid)
                {
                    return StatusCode(401, new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = error,
                        StatusCode = 401
                    });
                }

                // Obtener servicio de email
                var (emailService, account) = await _emailServiceHelper.GetEmailServiceForAccountAsync(
                    apiKey!, accountId, provider);

                if (emailService == null || account == null)
                {
                    return StatusCode(404, new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = "No se encontró cuenta de email configurada",
                        StatusCode = 404
                    });
                }

                // Eliminar correo
                var success = await emailService.DeleteEmailAsync(id);

                if (!success)
                {
                    return StatusCode(500, new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = "Error al eliminar el correo",
                        StatusCode = 500
                    });
                }

                return Ok(new MobileApiResponse<object>
                {
                    Success = true,
                    Message = "Correo eliminado exitosamente"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando correo {EmailId}", id);
                return StatusCode(500, new MobileApiResponse<object>
                {
                    Success = false,
                    Message = "Error interno del servidor",
                    Error = ex.Message,
                    StatusCode = 500
                });
            }
        }

        /// <summary>
        /// GET /api/mobile/emails/search?q={query}
        /// Busca correos
        /// </summary>
        [HttpGet("search")]
        public async Task<IActionResult> SearchEmails([FromQuery] string q, [FromQuery] string? accountId, [FromQuery] string? provider)
        {
            try
            {
                if (string.IsNullOrEmpty(q))
                {
                    return BadRequest(new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = "El parámetro 'q' (query) es requerido",
                        StatusCode = 400
                    });
                }

                // Validar API Key
                var (isValid, apiKey, error) = await ValidateApiKeyAsync();
                if (!isValid)
                {
                    return StatusCode(401, new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = error,
                        StatusCode = 401
                    });
                }

                // Obtener servicio de email
                var (emailService, account) = await _emailServiceHelper.GetEmailServiceForAccountAsync(
                    apiKey!, accountId, provider);

                if (emailService == null || account == null)
                {
                    return StatusCode(404, new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = "No se encontró cuenta de email configurada",
                        StatusCode = 404
                    });
                }

                // Buscar correos
                var emails = await emailService.SearchEmailsAsync(q);

                return Ok(new MobileApiResponse<List<EmailMessage>>
                {
                    Success = true,
                    Data = emails
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error buscando correos con query: {Query}", q);
                return StatusCode(500, new MobileApiResponse<object>
                {
                    Success = false,
                    Message = "Error interno del servidor",
                    Error = ex.Message,
                    StatusCode = 500
                });
            }
        }
    }
}
