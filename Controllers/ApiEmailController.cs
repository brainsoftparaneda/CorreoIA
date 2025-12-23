using Microsoft.AspNetCore.Mvc;
using EmailAIReplyAssistant.Core.Services;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;
using EmailAIReplyAssistant.Models;
using EmailAIReplyAssistant.Models.Requests;
using EmailAIReplyAssistant.Filters;
using Microsoft.EntityFrameworkCore;
using System.Net.Http;

namespace EmailAIReplyAssistant.Controllers
{
    [Route("api/emails")]
    [ApiController]
    [Produces("application/json")]
    [RequireBearerToken]
    public class ApiEmailController : ControllerBase
    {
        private readonly IEmailAccountService _emailAccountService;
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<ApiEmailController> _logger;
        private readonly Outlook365AuthServiceWeb _outlookService;
        private readonly GmailAuthService _gmailService;
        private readonly EmailProviderService _providerService;
        private readonly MobileEmailServiceHelper? _mobileEmailServiceHelper;
        private readonly ApiKeyService? _apiKeyService;
        private readonly IHttpClientFactory _httpClientFactory;

        public ApiEmailController(
            IEmailAccountService emailAccountService,
            ApplicationDbContext dbContext,
            ILogger<ApiEmailController> logger,
            Outlook365AuthServiceWeb outlookService,
            GmailAuthService gmailService,
            EmailProviderService providerService,
            IHttpClientFactory httpClientFactory,
            IServiceProvider serviceProvider)
        {
            _emailAccountService = emailAccountService;
            _dbContext = dbContext;
            _logger = logger;
            _outlookService = outlookService;
            _gmailService = gmailService;
            _providerService = providerService;
            _httpClientFactory = httpClientFactory;
            
            // Obtener servicios opcionales para soporte de API Key
            try
            {
                _mobileEmailServiceHelper = serviceProvider.GetService<MobileEmailServiceHelper>();
                _apiKeyService = serviceProvider.GetService<ApiKeyService>();
            }
            catch
            {
                // Si no están disponibles, continuar sin ellos
            }
        }

        /// <summary>
        /// Obtiene la API Key del request (header, query o cookie)
        /// </summary>
        private string? GetApiKey()
        {
            return Request.Headers["X-API-Key"].FirstOrDefault()
                ?? Request.Query["apiKey"].FirstOrDefault()
                ?? Request.Cookies["ApiKey"];
        }

        private async Task<(IEmailService? service, Data.Models.EmailAccount? account)> GetEmailServiceAsync(string? accountId = null, string? accountEmail = null, string? provider = null)
        {
            // Intentar usar API Key si está disponible
            var apiKey = GetApiKey();
            if (!string.IsNullOrEmpty(apiKey) && _mobileEmailServiceHelper != null && _apiKeyService != null)
            {
                _logger.LogInformation("GetEmailServiceAsync - Usando API Key: {ApiKeyPrefix}...", apiKey.Substring(0, Math.Min(15, apiKey.Length)));
                
                // Validar API Key
                var validation = await _apiKeyService.ValidateApiKeyAsync(apiKey);
                if (validation.IsValid)
                {
                    _logger.LogInformation("GetEmailServiceAsync - API Key válida, buscando cuenta con accountId: {AccountId}, accountEmail: {AccountEmail}, provider: {Provider}", 
                        accountId, accountEmail, provider);
                    
                    // Usar MobileEmailServiceHelper para obtener el servicio
                    var (emailServiceResult, accountResult) = await _mobileEmailServiceHelper.GetEmailServiceForAccountAsync(
                        apiKey, accountId, provider);
                    
                    if (emailServiceResult != null && accountResult != null)
                    {
                        _logger.LogInformation("GetEmailServiceAsync - Cuenta encontrada: Id={AccountId}, Email={Email}, Provider={Provider}, IsActive={IsActive}", 
                            accountResult.Id, accountResult.Email, accountResult.Provider, accountResult.IsActive);
                        return (emailServiceResult, accountResult);
                    }
                    else
                    {
                        _logger.LogWarning("GetEmailServiceAsync - No se encontró cuenta con API Key. accountId: {AccountId}, accountEmail: {AccountEmail}", 
                            accountId, accountEmail);
                    }
                }
                else
                {
                    _logger.LogWarning("GetEmailServiceAsync - API Key inválida: {Message}", validation.Message);
                }
            }

            // Fallback: usar UserId del token JWT
            var userId = HttpContext.Items["UserId"] as int?;
            if (!userId.HasValue)
            {
                _logger.LogWarning("GetEmailServiceAsync - No hay UserId en el contexto");
                return (null, null);
            }

            _logger.LogInformation("GetEmailServiceAsync - Usando UserId del token: {UserId}", userId.Value);

            Data.Models.EmailAccount? account = null;

            // Si se proporciona accountId, buscar cuenta específica
            if (!string.IsNullOrEmpty(accountId) && int.TryParse(accountId, out int accountIdInt))
            {
                _logger.LogInformation("GetEmailServiceAsync - Buscando cuenta por ID: {AccountId} para UserId: {UserId}", accountIdInt, userId.Value);
                account = await _dbContext.EmailAccounts
                    .Include(ea => ea.ApiKey)
                    .Where(ea => ea.Id == accountIdInt && ea.ApiKey.UserId == userId.Value)
                    .FirstOrDefaultAsync();
            }
            // Si se proporciona accountEmail, buscar por email
            else if (!string.IsNullOrEmpty(accountEmail))
            {
                _logger.LogInformation("GetEmailServiceAsync - Buscando cuenta por Email: {AccountEmail} para UserId: {UserId}", accountEmail, userId.Value);
                account = await _dbContext.EmailAccounts
                    .Include(ea => ea.ApiKey)
                    .Where(ea => ea.Email == accountEmail && ea.ApiKey.UserId == userId.Value)
                    .FirstOrDefaultAsync();
            }
            // Si se proporciona provider, buscar cuenta activa del proveedor
            else if (!string.IsNullOrEmpty(provider))
            {
                _logger.LogInformation("GetEmailServiceAsync - Buscando cuenta activa del proveedor: {Provider} para UserId: {UserId}", provider, userId.Value);
                account = await _dbContext.EmailAccounts
                    .Include(ea => ea.ApiKey)
                    .Where(ea => ea.ApiKey.UserId == userId.Value && ea.Provider == provider && ea.IsActive)
                    .OrderByDescending(ea => ea.LastUsedAt ?? ea.CreatedAt)
                    .FirstOrDefaultAsync();
            }
            // Por defecto, buscar cuenta activa
            else
            {
                _logger.LogInformation("GetEmailServiceAsync - Buscando cuenta activa para UserId: {UserId}", userId.Value);
                account = await _dbContext.EmailAccounts
                    .Include(ea => ea.ApiKey)
                    .Where(ea => ea.ApiKey.UserId == userId.Value && ea.IsActive)
                    .OrderByDescending(ea => ea.LastUsedAt ?? ea.CreatedAt)
                    .FirstOrDefaultAsync();
            }

            if (account == null)
            {
                _logger.LogWarning("GetEmailServiceAsync - No se encontró cuenta. accountId: {AccountId}, accountEmail: {AccountEmail}, provider: {Provider}, userId: {UserId}", 
                    accountId, accountEmail, provider, userId.Value);
                return (null, null);
            }

            _logger.LogInformation("GetEmailServiceAsync - Cuenta encontrada: Id={AccountId}, Email={Email}, Provider={Provider}, IsActive={IsActive}", 
                account.Id, account.Email, account.Provider, account.IsActive);

            // Configurar tokens en el servicio según el proveedor
            IEmailService? emailService = null;
            if (account.Provider == "Gmail")
            {
                // Configurar token de Gmail en sesión
                HttpContext.Session.SetString("GmailAccessToken", account.AccessToken);
                if (!string.IsNullOrEmpty(account.RefreshToken))
                {
                    HttpContext.Session.SetString("GmailRefreshToken", account.RefreshToken);
                }
                emailService = _gmailService;
            }
            else if (account.Provider == "Outlook365")
            {
                // Configurar token de Outlook en sesión
                HttpContext.Session.SetString("OutlookAccessToken", account.AccessToken);
                if (!string.IsNullOrEmpty(account.RefreshToken))
                {
                    HttpContext.Session.SetString("OutlookRefreshToken", account.RefreshToken);
                }
                emailService = _outlookService;
            }

            return (emailService, account);
        }

        /// <summary>
        /// GET /api/emails
        /// Obtener lista de emails con paginación, filtros y búsqueda
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetEmails(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? filter = "all",
            [FromQuery] string? search = null,
            [FromQuery] string? sort = "date_desc",
            [FromQuery] string? accountId = null,
            [FromQuery] string? accountEmail = null,
            [FromQuery] string? provider = null)
        {
            try
            {
                // Logging detallado
                var apiKey = GetApiKey();
                var authHeader = Request.Headers["Authorization"].FirstOrDefault();
                _logger.LogInformation("GetEmails - Parámetros recibidos: page={Page}, pageSize={PageSize}, filter={Filter}, search={Search}, sort={Sort}, accountId={AccountId}, accountEmail={AccountEmail}, provider={Provider}", 
                    page, pageSize, filter, search, sort, accountId, accountEmail, provider);
                _logger.LogInformation("GetEmails - Headers: Authorization={AuthHeaderPrefix}..., X-API-Key={ApiKeyPrefix}...", 
                    authHeader != null ? authHeader.Substring(0, Math.Min(20, authHeader.Length)) : "NULL",
                    apiKey != null ? apiKey.Substring(0, Math.Min(15, apiKey.Length)) : "NULL");

                var (emailService, account) = await GetEmailServiceAsync(accountId, accountEmail, provider);
                
                if (emailService == null || account == null)
                {
                    _logger.LogWarning("GetEmails - No se encontró cuenta de email. accountId: {AccountId}, accountEmail: {AccountEmail}, provider: {Provider}", 
                        accountId, accountEmail, provider);
                    return Unauthorized(new { message = "No hay cuenta de email configurada o no está autenticada" });
                }

                if (!emailService.IsUserAuthenticated())
                {
                    _logger.LogWarning("GetEmails - Cuenta encontrada pero no autenticada. AccountId: {AccountId}, Email: {Email}", 
                        account.Id, account.Email);
                    return Unauthorized(new { message = "La cuenta de email no está autenticada. Por favor, reautentique la cuenta." });
                }

                _logger.LogInformation("GetEmails - Cuenta autenticada correctamente. AccountId: {AccountId}, Email: {Email}, Provider: {Provider}", 
                    account.Id, account.Email, account.Provider);

                // Obtener emails
                var allEmails = await emailService.GetInboxEmailsAsync(500);

                // Aplicar búsqueda
                if (!string.IsNullOrEmpty(search))
                {
                    allEmails = allEmails.Where(e => 
                        (e.Subject?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false) ||
                        (e.From?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false) ||
                        (e.Body?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    ).ToList();
                }

                // Aplicar filtros
                switch (filter?.ToLower())
                {
                    case "unread":
                        allEmails = allEmails.Where(e => !e.IsRead).ToList();
                        break;
                    case "read":
                        allEmails = allEmails.Where(e => e.IsRead).ToList();
                        break;
                    case "starred":
                        // Implementar si hay soporte para starred
                        break;
                    case "attachments":
                        allEmails = allEmails.Where(e => e.HasAttachments).ToList();
                        break;
                }

                // Aplicar ordenamiento
                switch (sort?.ToLower())
                {
                    case "date_asc":
                        allEmails = allEmails.OrderBy(e => e.ReceivedDateTime).ToList();
                        break;
                    case "subject":
                        allEmails = allEmails.OrderBy(e => e.Subject).ToList();
                        break;
                    case "from":
                        allEmails = allEmails.OrderBy(e => e.From).ToList();
                        break;
                    default: // date_desc
                        allEmails = allEmails.OrderByDescending(e => e.ReceivedDateTime).ToList();
                        break;
                }

                // Paginación
                var total = allEmails.Count;
                var pagedEmails = allEmails
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToList();

                return Ok(new
                {
                    items = pagedEmails.Select(e => new
                    {
                        id = e.Id,
                        subject = e.Subject ?? "",
                        from = e.From ?? "",
                        fromEmail = e.From ?? "",
                        preview = e.Body?.Length > 200 ? e.Body.Substring(0, 200) + "..." : e.Body ?? "",
                        body = ProcessEmailBodyForMobile(e.Body ?? "", e.Id),
                        date = e.ReceivedDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                        isRead = e.IsRead,
                        hasAttachments = e.HasAttachments,
                        priority = e.Importance?.ToLower() ?? "normal",
                        labels = new List<string>() // Implementar si hay soporte para labels
                    }),
                    total = total
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo emails");
                return StatusCode(500, new { message = "Error interno del servidor" });
            }
        }

        /// <summary>
        /// Formatea el tamaño de archivo en formato legible
        /// </summary>
        private string FormatFileSize(long bytes)
        {
            string[] sizes = { "B", "KB", "MB", "GB", "TB" };
            double len = bytes;
            int order = 0;
            while (len >= 1024 && order < sizes.Length - 1)
            {
                order++;
                len = len / 1024;
            }
            return $"{len:0.##} {sizes[order]}";
        }

        /// <summary>
        /// GET /api/emails/{id}/attachments
        /// Listar todos los adjuntos de un email
        /// </summary>
        [HttpGet("{id}/attachments")]
        public async Task<IActionResult> GetAttachments(string id, [FromQuery] string? accountId = null, [FromQuery] string? accountEmail = null, [FromQuery] string? provider = null)
        {
            try
            {
                var (emailService, account) = await GetEmailServiceAsync(accountId, accountEmail, provider);
                if (emailService == null || account == null || !emailService.IsUserAuthenticated())
                {
                    return Unauthorized(new { message = "No hay cuenta de email configurada o no está autenticada" });
                }

                var email = await emailService.GetEmailByIdAsync(id);
                if (email == null)
                {
                    return NotFound(new { message = "Email no encontrado" });
                }

                var emailAttachments = await emailService.GetAttachmentsAsync(id);
                var baseUrl = $"{Request.Scheme}://{Request.Host}";
                
                var attachments = emailAttachments.Select(a => new
                {
                    id = a.Id,
                    name = a.Name,
                    contentType = a.ContentType,
                    size = a.Size,
                    sizeFormatted = FormatFileSize(a.Size),
                    isInline = a.IsInline,
                    downloadUrl = $"{baseUrl}/api/emails/{System.Net.WebUtility.UrlEncode(id)}/attachments/{System.Net.WebUtility.UrlEncode(a.Id)}"
                }).ToList();

                return Ok(new
                {
                    success = true,
                    attachments = attachments,
                    count = attachments.Count
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo adjuntos para email {EmailId}", id);
                return StatusCode(500, new { message = "Error interno del servidor", error = ex.Message });
            }
        }

        /// <summary>
        /// GET /api/emails/{id}/attachments/{attachmentId}
        /// Descargar un adjunto específico
        /// </summary>
        [HttpGet("{id}/attachments/{attachmentId}")]
        public async Task<IActionResult> GetAttachment(string id, string attachmentId, [FromQuery] string? accountId = null, [FromQuery] string? accountEmail = null, [FromQuery] string? provider = null)
        {
            try
            {
                var (emailService, account) = await GetEmailServiceAsync(accountId, accountEmail, provider);
                if (emailService == null || account == null || !emailService.IsUserAuthenticated())
                {
                    return Unauthorized(new { message = "No hay cuenta de email configurada o no está autenticada" });
                }

                // Verificar que el email existe
                var email = await emailService.GetEmailByIdAsync(id);
                if (email == null)
                {
                    return NotFound(new { message = "Email no encontrado" });
                }

                // Obtener el adjunto
                var attachmentData = await emailService.GetAttachmentAsync(id, attachmentId);
                if (attachmentData == null || attachmentData.Length == 0)
                {
                    return NotFound(new { message = "Adjunto no encontrado" });
                }

                // Obtener información del adjunto para determinar el Content-Type
                var attachments = await emailService.GetAttachmentsAsync(id);
                var attachment = attachments.FirstOrDefault(a => a.Id == attachmentId);
                
                var contentType = attachment?.ContentType ?? "application/octet-stream";
                var fileName = attachment?.Name ?? "attachment";

                // Configurar headers para descarga
                Response.Headers["Content-Disposition"] = $"attachment; filename=\"{System.Net.WebUtility.UrlEncode(fileName)}\"";
                Response.Headers["Content-Type"] = contentType;

                _logger.LogInformation("Descargando adjunto {AttachmentId} del email {EmailId}, tamaño: {Size} bytes", 
                    attachmentId, id, attachmentData.Length);

                return File(attachmentData, contentType, fileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error descargando adjunto {AttachmentId} del email {EmailId}", attachmentId, id);
                return StatusCode(500, new { message = "Error interno del servidor", error = ex.Message });
            }
        }

        /// <summary>
        /// GET /api/emails/search-suggestions
        /// Obtener sugerencias de búsqueda basadas en un query parcial
        /// Útil para autocompletado mientras el usuario escribe
        /// </summary>
        [HttpGet("search-suggestions")]
        public async Task<IActionResult> GetSearchSuggestions(
            [FromQuery] string q,
            [FromQuery] int limit = 10,
            [FromQuery] string? accountId = null,
            [FromQuery] string? accountEmail = null,
            [FromQuery] string? provider = null)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(q))
                {
                    return Ok(new
                    {
                        suggestions = new List<object>(),
                        count = 0,
                        query = q
                    });
                }

                var (emailService, account) = await GetEmailServiceAsync(accountId, accountEmail, provider);
                if (emailService == null || account == null || !emailService.IsUserAuthenticated())
                {
                    return Unauthorized(new { message = "No hay cuenta de email configurada o no está autenticada" });
                }

                _logger.LogInformation("Obteniendo sugerencias de búsqueda para query: '{Query}'", q);

                // Obtener emails recientes para buscar sugerencias (limitado para ser rápido)
                // Usar menos emails para que sea más rápido (50 en lugar de 100)
                var recentEmails = await emailService.GetInboxEmailsAsync(50);
                
                var queryLower = q.ToLower().Trim();
                var suggestions = new List<object>();
                var seenSubjects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var seenFroms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var seenFromEmails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                // Extraer solo el email del remitente si viene en formato "Nombre <email@domain.com>"
                string ExtractEmail(string from)
                {
                    if (string.IsNullOrEmpty(from)) return string.Empty;
                    var match = System.Text.RegularExpressions.Regex.Match(from, @"<([^>]+)>");
                    return match.Success ? match.Groups[1].Value : from;
                }

                // Extraer solo el nombre del remitente si viene en formato "Nombre <email@domain.com>"
                string ExtractName(string from)
                {
                    if (string.IsNullOrEmpty(from)) return string.Empty;
                    var match = System.Text.RegularExpressions.Regex.Match(from, @"^(.+?)\s*<");
                    return match.Success ? match.Groups[1].Value.Trim() : from;
                }

                // Buscar sugerencias en asuntos (prioridad alta)
                foreach (var email in recentEmails)
                {
                    if (!string.IsNullOrEmpty(email.Subject))
                    {
                        var subjectLower = email.Subject.ToLower();
                        if (subjectLower.Contains(queryLower) && !seenSubjects.Contains(email.Subject))
                        {
                            seenSubjects.Add(email.Subject);
                            suggestions.Add(new
                            {
                                type = "subject",
                                text = email.Subject,
                                emailId = email.Id,
                                preview = email.Subject.Length > 60 ? email.Subject.Substring(0, 60) + "..." : email.Subject,
                                match = "subject"
                            });
                            
                            if (suggestions.Count >= limit) break;
                        }
                    }
                }

                // Si aún hay espacio, buscar sugerencias en remitentes (emails)
                if (suggestions.Count < limit)
                {
                    foreach (var email in recentEmails)
                    {
                        if (!string.IsNullOrEmpty(email.From))
                        {
                            var fromEmail = ExtractEmail(email.From);
                            var fromName = ExtractName(email.From);
                            
                            // Buscar en el email del remitente
                            if (!string.IsNullOrEmpty(fromEmail))
                            {
                                var fromEmailLower = fromEmail.ToLower();
                                if (fromEmailLower.Contains(queryLower) && !seenFromEmails.Contains(fromEmail))
                                {
                                    seenFromEmails.Add(fromEmail);
                                    suggestions.Add(new
                                    {
                                        type = "from",
                                        text = fromEmail,
                                        displayName = !string.IsNullOrEmpty(fromName) ? fromName : fromEmail,
                                        emailId = email.Id,
                                        preview = fromEmail,
                                        match = "email"
                                    });
                                    
                                    if (suggestions.Count >= limit) break;
                                }
                            }
                            
                            // Buscar en el nombre del remitente
                            if (!string.IsNullOrEmpty(fromName) && suggestions.Count < limit)
                            {
                                var fromNameLower = fromName.ToLower();
                                if (fromNameLower.Contains(queryLower) && !seenFroms.Contains(fromName))
                                {
                                    seenFroms.Add(fromName);
                                    var emailAddr = ExtractEmail(email.From);
                                    suggestions.Add(new
                                    {
                                        type = "from",
                                        text = fromName,
                                        displayName = fromName,
                                        email = emailAddr,
                                        emailId = email.Id,
                                        preview = $"{fromName} ({emailAddr})",
                                        match = "name"
                                    });
                                    
                                    if (suggestions.Count >= limit) break;
                                }
                            }
                        }
                    }
                }

                // Ordenar sugerencias: primero asuntos, luego remitentes
                var sortedSuggestions = suggestions
                    .OrderBy(s => 
                    {
                        var type = ((dynamic)s).type?.ToString() ?? "";
                        var match = ((dynamic)s).match?.ToString() ?? "";
                        // Prioridad: subject > email > name
                        if (type == "subject") return 0;
                        if (match == "email") return 1;
                        return 2;
                    })
                    .Take(limit)
                    .ToList();

                _logger.LogInformation("Generadas {Count} sugerencias de búsqueda para query: '{Query}'", sortedSuggestions.Count, q);

                return Ok(new
                {
                    suggestions = sortedSuggestions,
                    count = sortedSuggestions.Count,
                    query = q
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo sugerencias de búsqueda para query: '{Query}'", q);
                return StatusCode(500, new { message = "Error interno del servidor", error = ex.Message });
            }
        }

        /// <summary>
        /// GET /api/emails/{id}/embedded-image
        /// Obtener imagen embebida por Content-ID
        /// IMPORTANTE: Este endpoint debe estar ANTES de {id} para que el routing funcione correctamente
        /// </summary>
        [HttpGet("{id}/embedded-image")]
        public async Task<IActionResult> GetEmbeddedImage(string id, [FromQuery] string cid, [FromQuery] string? accountId = null, [FromQuery] string? accountEmail = null, [FromQuery] string? provider = null)
        {
            try
            {
                if (string.IsNullOrEmpty(cid))
                {
                    return BadRequest(new { error = "Content-ID (cid) es requerido" });
                }

                var (emailService, account) = await GetEmailServiceAsync(accountId, accountEmail, provider);
                if (emailService == null || account == null || !emailService.IsUserAuthenticated())
                {
                    return Unauthorized(new { error = "No autenticado" });
                }

                // Obtener la imagen embebida desde el servicio de email
                var imageData = await emailService.GetEmbeddedImageAsync(id, cid);
                
                if (imageData == null || imageData.Length == 0)
                {
                    _logger.LogWarning("No se encontró imagen embebida con Content-ID: {Cid} para email {EmailId}", cid, id);
                    return NotFound(new { error = "Imagen embebida no encontrada" });
                }
                
                // Determinar el tipo MIME basado en la extensión del Content-ID o usar image/png por defecto
                var contentType = "image/png"; // Por defecto
                if (cid.Contains(".jpg") || cid.Contains(".jpeg"))
                {
                    contentType = "image/jpeg";
                }
                else if (cid.Contains(".gif"))
                {
                    contentType = "image/gif";
                }
                else if (cid.Contains(".webp"))
                {
                    contentType = "image/webp";
                }
                else if (cid.Contains(".svg"))
                {
                    contentType = "image/svg+xml";
                }
                
                _logger.LogInformation("Retornando imagen embebida: Content-ID: {Cid}, Tamaño: {Size} bytes, Tipo: {ContentType}", cid, imageData.Length, contentType);
                
                return File(imageData, contentType);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo imagen embebida para email {EmailId}, CID: {Cid}", id, cid);
                return StatusCode(500, new { error = ex.Message });
            }
        }

        /// <summary>
        /// GET /api/emails/{id}
        /// Obtener detalle de un email específico
        /// </summary>
        [HttpGet("{id}")]
        public async Task<IActionResult> GetEmailById(string id, [FromQuery] string? accountId = null, [FromQuery] string? accountEmail = null, [FromQuery] string? provider = null)
        {
            try
            {
                var (emailService, account) = await GetEmailServiceAsync(accountId, accountEmail, provider);
                if (emailService == null || account == null || !emailService.IsUserAuthenticated())
                {
                    return Unauthorized(new { message = "No hay cuenta de email configurada o no está autenticada" });
                }

                var email = await emailService.GetEmailByIdAsync(id);
                if (email == null)
                {
                    return NotFound(new { message = "Email no encontrado" });
                }

                // Procesar el body para reemplazar referencias CID con URLs accesibles
                var processedBody = ProcessEmailBodyForMobile(email.Body ?? "", email.Id);

                // Obtener adjuntos si el email tiene adjuntos
                var attachments = new List<object>();
                if (email.HasAttachments)
                {
                    try
                    {
                        var emailAttachments = await emailService.GetAttachmentsAsync(id);
                        var baseUrl = $"{Request.Scheme}://{Request.Host}";
                        
                        attachments = emailAttachments.Select(a => new
                        {
                            id = a.Id,
                            name = a.Name,
                            contentType = a.ContentType,
                            size = a.Size,
                            sizeFormatted = FormatFileSize(a.Size),
                            isInline = a.IsInline,
                            downloadUrl = $"{baseUrl}/api/emails/{System.Net.WebUtility.UrlEncode(id)}/attachments/{System.Net.WebUtility.UrlEncode(a.Id)}"
                        }).Cast<object>().ToList();
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Error obteniendo adjuntos para email {EmailId}", id);
                        // Continuar sin adjuntos si hay error
                    }
                }

                return Ok(new
                {
                    id = email.Id,
                    subject = email.Subject ?? "",
                    from = email.From ?? "",
                    fromEmail = email.From ?? "",
                    to = email.To ?? "",
                    cc = "",
                    bcc = "",
                    body = processedBody,
                    date = email.ReceivedDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                    isRead = email.IsRead,
                    hasAttachments = email.HasAttachments,
                    attachments = attachments,
                    priority = email.Importance?.ToLower() ?? "normal",
                    labels = new List<string>()
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo email {EmailId}", id);
                return StatusCode(500, new { message = "Error interno del servidor" });
            }
        }

        /// <summary>
        /// PATCH /api/emails/{id}/read
        /// Marcar email como leído o no leído
        /// </summary>
        [HttpPatch("{id}/read")]
        public async Task<IActionResult> MarkAsRead(string id, [FromBody] Dictionary<string, bool> request, [FromQuery] string? accountId = null, [FromQuery] string? accountEmail = null, [FromQuery] string? provider = null)
        {
            try
            {
                var (emailService, account) = await GetEmailServiceAsync(accountId, accountEmail, provider);
                if (emailService == null || account == null || !emailService.IsUserAuthenticated())
                {
                    return Unauthorized(new { message = "No hay cuenta de email configurada o no está autenticada" });
                }

                var isRead = request.ContainsKey("isRead") ? request["isRead"] : true;

                // Nota: Esta funcionalidad requiere implementación en IEmailService
                // Por ahora, retornamos el email actualizado simulado
                var email = await emailService.GetEmailByIdAsync(id);
                if (email == null)
                {
                    return NotFound(new { message = "Email no encontrado" });
                }

                return Ok(new
                {
                    id = email.Id,
                    isRead = isRead
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error marcando email {EmailId} como leído", id);
                return StatusCode(500, new { message = "Error interno del servidor" });
            }
        }

        /// <summary>
        /// DELETE /api/emails/{id}
        /// Eliminar un email
        /// </summary>
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteEmail(string id, [FromQuery] string? accountId = null, [FromQuery] string? accountEmail = null, [FromQuery] string? provider = null)
        {
            try
            {
                var (emailService, account) = await GetEmailServiceAsync(accountId, accountEmail, provider);
                if (emailService == null || account == null || !emailService.IsUserAuthenticated())
                {
                    return Unauthorized(new { message = "No hay cuenta de email configurada o no está autenticada" });
                }

                var success = await emailService.DeleteEmailAsync(id);
                if (!success)
                {
                    return StatusCode(500, new { message = "Error al eliminar el email" });
                }

                return Ok(new { message = "Email eliminado" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando email {EmailId}", id);
                return StatusCode(500, new { message = "Error interno del servidor" });
            }
        }

        /// <summary>
        /// Procesa el body del email para reemplazar referencias CID e imágenes externas con URLs accesibles para la app móvil
        /// </summary>
        private string ProcessEmailBodyForMobile(string body, string emailId)
        {
            if (string.IsNullOrEmpty(body))
                return body;

            // Obtener la URL base de la API
            var request = HttpContext.Request;
            var baseUrl = $"{request.Scheme}://{request.Host}";
            
            // PASO 1: Reemplazar imágenes embebidas con CID (cid:image001.png@...)
            // Estas son imágenes que vienen dentro del email como attachments
            body = System.Text.RegularExpressions.Regex.Replace(
                body,
                @"<img([^>]+)src=[""]cid:([^""]+)[""]([^>]*)>",
                match =>
                {
                    var beforeSrc = match.Groups[1].Value;
                    var cid = match.Groups[2].Value;
                    var afterSrc = match.Groups[3].Value;
                    var encodedCid = System.Net.WebUtility.UrlEncode(cid);
                    var imageUrl = $"{baseUrl}/api/emails/{System.Net.WebUtility.UrlEncode(emailId)}/embedded-image?cid={encodedCid}";
                    return $"<img{beforeSrc}src=\"{imageUrl}\"{afterSrc} style=\"max-width: 100%; height: auto;\">";
                },
                System.Text.RegularExpressions.RegexOptions.IgnoreCase
            );
            
            // PASO 2: Reemplazar referencias CID en URLs de fondo (background images)
            body = System.Text.RegularExpressions.Regex.Replace(
                body,
                @"url\([""]?cid:([^""')]+)[""]?\)",
                match =>
                {
                    var cid = match.Groups[1].Value;
                    var encodedCid = System.Net.WebUtility.UrlEncode(cid);
                    var imageUrl = $"{baseUrl}/api/emails/{System.Net.WebUtility.UrlEncode(emailId)}/embedded-image?cid={encodedCid}";
                    return $"url('{imageUrl}')";
                },
                System.Text.RegularExpressions.RegexOptions.IgnoreCase
            );
            
            // PASO 3: Reemplazar imágenes externas (http://, https://) con proxy
            // Estas son imágenes hosteadas en servidores externos (firmas de Gmail, logos, etc.)
            body = System.Text.RegularExpressions.Regex.Replace(
                body,
                @"<img\s+([^>]*?)src\s*=\s*[""](https?://[^""]+)[""]([^>]*?)>",
                match =>
                {
                    var beforeSrc = match.Groups[1].Value;
                    var imageUrl = match.Groups[2].Value;
                    var afterSrc = match.Groups[3].Value;
                    
                    // Si ya es una URL de nuestro proxy o es una data URL, no hacer nada
                    if (imageUrl.StartsWith($"{baseUrl}/api/emails/proxy-image") || 
                        imageUrl.StartsWith($"{baseUrl}/api/proxy-image") ||
                        imageUrl.StartsWith("data:") ||
                        imageUrl.StartsWith("/api/emails/proxy-image") ||
                        imageUrl.StartsWith("/api/proxy-image"))
                    {
                        return match.Value;
                    }
                    
                    // Si es una URL externa, usar nuestro proxy
                    var encodedUrl = System.Net.WebUtility.UrlEncode(imageUrl);
                    var proxyUrl = $"{baseUrl}/api/emails/proxy-image?url={encodedUrl}";
                    
                    // Preservar todos los atributos originales
                    var allAttributes = (beforeSrc + " " + afterSrc).Trim();
                    
                    // Extraer y preservar el estilo existente
                    var styleMatch = System.Text.RegularExpressions.Regex.Match(
                        allAttributes, 
                        @"style\s*=\s*[""']([^""']+)[""']", 
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase
                    );
                    var existingStyle = styleMatch.Success ? styleMatch.Groups[1].Value : "";
                    
                    // Agregar max-width y height: auto solo si no están ya presentes
                    if (!string.IsNullOrEmpty(existingStyle))
                    {
                        if (!existingStyle.Contains("max-width"))
                        {
                            existingStyle = $"{existingStyle}; max-width: 100%; height: auto;";
                        }
                        else if (!existingStyle.Contains("height"))
                        {
                            existingStyle = $"{existingStyle}; height: auto;";
                        }
                    }
                    else
                    {
                        existingStyle = "max-width: 100%; height: auto;";
                    }
                    
                    return $"<img{beforeSrc}src=\"{proxyUrl}\"{afterSrc} style=\"{existingStyle}\">";
                },
                System.Text.RegularExpressions.RegexOptions.IgnoreCase
            );
            
            // PASO 4: Reemplazar URLs externas en estilos CSS (background-image)
            body = System.Text.RegularExpressions.Regex.Replace(
                body,
                @"url\([""]?(https?://[^""')]+)[""]?\)",
                match =>
                {
                    var imageUrl = match.Groups[1].Value;
                    
                    // Si ya es una URL de nuestro proxy o es una data URL, no hacer nada
                    if (imageUrl.StartsWith($"{baseUrl}/api/emails/proxy-image") || 
                        imageUrl.StartsWith($"{baseUrl}/api/proxy-image") ||
                        imageUrl.StartsWith("data:") ||
                        imageUrl.StartsWith("/api/emails/proxy-image") ||
                        imageUrl.StartsWith("/api/proxy-image"))
                    {
                        return match.Value;
                    }
                    
                    // Si es una URL externa, usar nuestro proxy
                    var encodedUrl = System.Net.WebUtility.UrlEncode(imageUrl);
                    var proxyUrl = $"{baseUrl}/api/emails/proxy-image?url={encodedUrl}";
                    return $"url('{proxyUrl}')";
                },
                System.Text.RegularExpressions.RegexOptions.IgnoreCase
            );
            
            return body;
        }

        /// <summary>
        /// GET /api/emails/proxy-image
        /// Proxy para imágenes externas (hosteadas en servidores externos)
        /// NOTA: Este endpoint está en /api/emails/proxy-image porque el controlador tiene Route("api/emails")
        /// </summary>
        [HttpGet("proxy-image")]
        public async Task<IActionResult> ProxyImage([FromQuery] string url)
        {
            try
            {
                if (string.IsNullOrEmpty(url))
                {
                    return BadRequest(new { error = "URL es requerida" });
                }

                // Validar que la URL sea válida y sea HTTP/HTTPS
                Uri uri;
                try
                {
                    uri = new Uri(url);
                }
                catch
                {
                    _logger.LogWarning("URL inválida para proxy: {Url}", url);
                    return BadRequest(new { error = "URL inválida" });
                }
                
                // Solo permitir HTTP y HTTPS
                if (uri.Scheme != "http" && uri.Scheme != "https")
                {
                    _logger.LogWarning("Esquema no permitido para proxy: {Scheme}", uri.Scheme);
                    return BadRequest(new { error = "Solo se permiten URLs HTTP/HTTPS" });
                }
                
                // Validar que sea una URL de imagen común (opcional, pero recomendado)
                var imageExtensions = new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp", ".svg", ".bmp", ".ico" };
                var isImageUrl = imageExtensions.Any(ext => uri.AbsolutePath.ToLower().EndsWith(ext)) ||
                                uri.AbsolutePath.Contains("image") ||
                                uri.AbsolutePath.Contains("img") ||
                                uri.Query.Contains("image") ||
                                uri.Query.Contains("img");
                
                // Permitir cualquier dominio válido, pero registrar para monitoreo
                if (!isImageUrl)
                {
                    _logger.LogInformation("Proxy de URL que no parece ser imagen: {Url}", url);
                }

                _logger.LogInformation("Proxy de imagen para URL: {Url}", url);

                // Descargar la imagen desde la URL externa
                using var httpClient = _httpClientFactory.CreateClient();
                httpClient.Timeout = TimeSpan.FromSeconds(30);
                
                // Agregar headers para evitar bloqueos
                httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
                httpClient.DefaultRequestHeaders.Add("Accept", "image/webp,image/apng,image/*,*/*;q=0.8");
                httpClient.DefaultRequestHeaders.Add("Accept-Language", "es-ES,es;q=0.9,en;q=0.8");
                
                HttpResponseMessage response;
                try
                {
                    response = await httpClient.GetAsync(url);
                }
                catch (HttpRequestException httpEx)
                {
                    _logger.LogWarning(httpEx, "Error HTTP al descargar imagen desde {Url}: {Message}", url, httpEx.Message);
                    var placeholderImage = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
                    Response.Headers["Cache-Control"] = "no-cache";
                    return File(placeholderImage, "image/png");
                }
                catch (TaskCanceledException timeoutEx)
                {
                    _logger.LogWarning(timeoutEx, "Timeout al descargar imagen desde {Url}", url);
                    var placeholderImage = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
                    Response.Headers["Cache-Control"] = "no-cache";
                    return File(placeholderImage, "image/png");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error inesperado al descargar imagen desde {Url}: {Message}", url, ex.Message);
                    var placeholderImage = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
                    Response.Headers["Cache-Control"] = "no-cache";
                    return File(placeholderImage, "image/png");
                }
                
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Error descargando imagen desde {Url}: {StatusCode}", url, response.StatusCode);
                    // Retornar una imagen placeholder transparente de 1x1 pixel en lugar de un error
                    var placeholderImage = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
                    Response.Headers["Cache-Control"] = "no-cache";
                    return File(placeholderImage, "image/png");
                }

                var imageData = await response.Content.ReadAsByteArrayAsync();
                
                // Validar que realmente sea una imagen
                if (imageData.Length == 0)
                {
                    _logger.LogWarning("Imagen vacía desde {Url}", url);
                    var placeholderImage = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
                    Response.Headers["Cache-Control"] = "no-cache";
                    return File(placeholderImage, "image/png");
                }
                
                var contentType = response.Content.Headers.ContentType?.MediaType ?? "image/png";
                
                // Validar que el Content-Type sea una imagen
                if (!contentType.StartsWith("image/"))
                {
                    _logger.LogWarning("Content-Type no es imagen desde {Url}: {ContentType}", url, contentType);
                    var placeholderImage = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
                    Response.Headers["Cache-Control"] = "no-cache";
                    return File(placeholderImage, "image/png");
                }

                // Cachear la imagen por un tiempo limitado
                Response.Headers["Cache-Control"] = "public, max-age=3600"; // 1 hora

                _logger.LogInformation("Imagen proxy descargada: {Url}, Tamaño: {Size} bytes, Tipo: {ContentType}", url, imageData.Length, contentType);

                return File(imageData, contentType);
            }
            catch (UriFormatException ex)
            {
                _logger.LogError(ex, "URL inválida para proxy: {Url}", url);
                return BadRequest(new { error = "URL inválida" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en proxy de imagen para URL: {Url}", url);
                return StatusCode(500, new { error = ex.Message });
            }
        }

        /// <summary>
        /// POST /api/emails/send
        /// Enviar un nuevo email
        /// </summary>
        [HttpPost("send")]
        public async Task<IActionResult> SendEmail([FromBody] ApiSendEmailRequest request, [FromQuery] string? accountId = null, [FromQuery] string? accountEmail = null, [FromQuery] string? provider = null)
        {
            try
            {
                if (string.IsNullOrEmpty(request.To) || string.IsNullOrEmpty(request.Body))
                {
                    return BadRequest(new { message = "Los campos 'to' y 'body' son requeridos" });
                }

                var (emailService, account) = await GetEmailServiceAsync(accountId, accountEmail, provider);
                if (emailService == null || account == null || !emailService.IsUserAuthenticated())
                {
                    return Unauthorized(new { message = "No hay cuenta de email configurada o no está autenticada" });
                }

                // Crear EmailReply para enviar (reutilizando estructura existente)
                var reply = new EmailReply
                {
                    OriginalEmailId = "new",
                    ReplyContent = request.Body,
                    CcRecipients = !string.IsNullOrEmpty(request.Cc) ? new List<string> { request.Cc } : new List<string>(),
                    BccRecipients = !string.IsNullOrEmpty(request.Bcc) ? new List<string> { request.Bcc } : new List<string>()
                };

                // Nota: El servicio actual solo tiene SendReplyAsync
                // Necesitaríamos implementar SendEmailAsync o adaptar SendReplyAsync
                var success = await emailService.SendReplyAsync(reply);

                if (!success)
                {
                    return StatusCode(500, new { message = "Error al enviar el email" });
                }

                return Ok(new
                {
                    id = Guid.NewGuid().ToString(),
                    message = "Email enviado exitosamente",
                    sentAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error enviando email");
                return StatusCode(500, new { message = "Error interno del servidor" });
            }
        }

        /// <summary>
        /// POST /api/emails/{id}/archive
        /// Archivar un email específico
        /// </summary>
        [HttpPost("{id}/archive")]
        public async Task<IActionResult> ArchiveEmail(
            string id,
            [FromQuery] string? accountId = null,
            [FromQuery] string? accountEmail = null,
            [FromQuery] string? provider = null)
        {
            try
            {
                if (string.IsNullOrEmpty(id))
                {
                    return BadRequest(new { message = "El ID del email es requerido" });
                }

                var (emailService, account) = await GetEmailServiceAsync(accountId, accountEmail, provider);
                if (emailService == null || account == null || !emailService.IsUserAuthenticated())
                {
                    return Unauthorized(new { message = "No hay cuenta de email configurada o no está autenticada" });
                }

                _logger.LogInformation("Archivando email {EmailId} para cuenta {AccountEmail}", id, accountEmail ?? accountId);

                var success = await emailService.ArchiveEmailAsync(id);

                if (!success)
                {
                    _logger.LogWarning("No se pudo archivar el email {EmailId}", id);
                    return StatusCode(500, new { message = "Error al archivar el email" });
                }

                return Ok(new
                {
                    success = true,
                    message = "Email archivado exitosamente",
                    emailId = id
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error archivando email {EmailId}", id);
                return StatusCode(500, new { message = "Error interno del servidor", error = ex.Message });
            }
        }

        /// <summary>
        /// POST /api/emails/batch-delete
        /// Eliminar múltiples emails en lote
        /// </summary>
        [HttpPost("batch-delete")]
        public async Task<IActionResult> BatchDelete(
            [FromBody] ApiBatchDeleteRequest request,
            [FromQuery] string? accountId = null,
            [FromQuery] string? accountEmail = null,
            [FromQuery] string? provider = null)
        {
            try
            {
                if (request == null || request.EmailIds == null || !request.EmailIds.Any())
                {
                    return BadRequest(new { message = "La lista de IDs de emails es requerida" });
                }

                var (emailService, account) = await GetEmailServiceAsync(accountId, accountEmail, provider);
                if (emailService == null || account == null || !emailService.IsUserAuthenticated())
                {
                    return Unauthorized(new { message = "No hay cuenta de email configurada o no está autenticada" });
                }

                _logger.LogInformation("Eliminando {Count} emails en lote para cuenta {AccountEmail}", 
                    request.EmailIds.Count, accountEmail ?? accountId);

                var results = new List<object>();
                int successCount = 0;
                int failureCount = 0;

                foreach (var emailId in request.EmailIds)
                {
                    try
                    {
                        var success = await emailService.DeleteEmailAsync(emailId);
                        if (success)
                        {
                            successCount++;
                            results.Add(new { emailId, success = true, message = "Eliminado exitosamente" });
                        }
                        else
                        {
                            failureCount++;
                            results.Add(new { emailId, success = false, message = "Error al eliminar" });
                        }
                    }
                    catch (Exception ex)
                    {
                        failureCount++;
                        _logger.LogWarning(ex, "Error eliminando email {EmailId}", emailId);
                        results.Add(new { emailId, success = false, message = ex.Message });
                    }
                }

                return Ok(new
                {
                    success = true,
                    total = request.EmailIds.Count,
                    successful = successCount,
                    failed = failureCount,
                    results = results
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en eliminación en lote");
                return StatusCode(500, new { message = "Error interno del servidor", error = ex.Message });
            }
        }

        /// <summary>
        /// POST /api/emails/batch-archive
        /// Archivar múltiples emails en lote
        /// </summary>
        [HttpPost("batch-archive")]
        public async Task<IActionResult> BatchArchive(
            [FromBody] ApiBatchArchiveRequest request,
            [FromQuery] string? accountId = null,
            [FromQuery] string? accountEmail = null,
            [FromQuery] string? provider = null)
        {
            try
            {
                if (request == null || request.EmailIds == null || !request.EmailIds.Any())
                {
                    return BadRequest(new { message = "La lista de IDs de emails es requerida" });
                }

                var (emailService, account) = await GetEmailServiceAsync(accountId, accountEmail, provider);
                if (emailService == null || account == null || !emailService.IsUserAuthenticated())
                {
                    return Unauthorized(new { message = "No hay cuenta de email configurada o no está autenticada" });
                }

                _logger.LogInformation("Archivando {Count} emails en lote para cuenta {AccountEmail}", 
                    request.EmailIds.Count, accountEmail ?? accountId);

                var results = new List<object>();
                int successCount = 0;
                int failureCount = 0;

                foreach (var emailId in request.EmailIds)
                {
                    try
                    {
                        var success = await emailService.ArchiveEmailAsync(emailId);
                        if (success)
                        {
                            successCount++;
                            results.Add(new { emailId, success = true, message = "Archivado exitosamente" });
                        }
                        else
                        {
                            failureCount++;
                            results.Add(new { emailId, success = false, message = "Error al archivar" });
                        }
                    }
                    catch (Exception ex)
                    {
                        failureCount++;
                        _logger.LogWarning(ex, "Error archivando email {EmailId}", emailId);
                        results.Add(new { emailId, success = false, message = ex.Message });
                    }
                }

                return Ok(new
                {
                    success = true,
                    total = request.EmailIds.Count,
                    successful = successCount,
                    failed = failureCount,
                    results = results
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en archivado en lote");
                return StatusCode(500, new { message = "Error interno del servidor", error = ex.Message });
            }
        }
    }
}

