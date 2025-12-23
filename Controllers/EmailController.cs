

using EmailAIReplyAssistant.Filters;
using EmailAIReplyAssistant.Models;
using EmailAIReplyAssistant.Models.Requests;
using EmailAIReplyAssistant.Core.Services;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using EmailAIReplyAssistant.Data;
using Microsoft.EntityFrameworkCore;

namespace EmailAIReplyAssistant.Controllers
{
    [Route("email")]
    public class EmailController : Controller
    {
        private readonly IAIService _aiService;
        private readonly ApiKeyService _apiKeyService;
        private readonly IApiKeyStorageService _apiKeyStorageService;
        private readonly ILogger<EmailController> _logger;
        private readonly Outlook365AuthServiceWeb _outlookService;
        private readonly GmailAuthService _gmailService;
        private readonly EmailProviderService _providerService;
        private readonly IEmailAccountService _accountService;
        private readonly ApplicationDbContext _dbContext;
        private readonly IHttpClientFactory _httpClientFactory;
        private const int DEFAULT_PAGE_SIZE = 20;

        public EmailController(
            IAIService aiService,
            ApiKeyService apiKeyService,
            IApiKeyStorageService apiKeyStorageService,
            ILogger<EmailController> logger,
            Outlook365AuthServiceWeb outlookService,
            GmailAuthService gmailService,
            EmailProviderService providerService,
            IEmailAccountService accountService,
            ApplicationDbContext dbContext,
            IHttpClientFactory httpClientFactory)
        {
            _aiService = aiService;
            _apiKeyService = apiKeyService;
            _apiKeyStorageService = apiKeyStorageService;
            _logger = logger;
            _outlookService = outlookService;
            _gmailService = gmailService;
            _providerService = providerService;
            _accountService = accountService;
            _dbContext = dbContext;
            _httpClientFactory = httpClientFactory;
        }

        private IEmailService GetEmailService()
        {
            return _providerService.GetEmailService();
        }

        [HttpGet("inbox")]
        public async Task<IActionResult> Inbox(
            string message = "", 
            string userEmail = "",
            int page = 1,
            int pageSize = DEFAULT_PAGE_SIZE,
            string search = "",
            string sort = "date",
            string filter = "all",
            string selectedProvider = "")
        {
            try
            {
                List<Models.EmailMessage> emails = new List<Models.EmailMessage>();
                string mode = "real";
                string apiKey = string.Empty;
                int creditsRemaining = 0;
                bool isDemoMode = false;
                
                // Verificar autenticación del usuario
                var userId = HttpContext.Session.GetString("UserId");
                bool isUserAuthenticated = !string.IsNullOrEmpty(userId);
                
                if (!isUserAuthenticated)
                {
                    _logger.LogWarning("Usuario no autenticado intentando acceder al inbox. Redirigiendo a login.");
                    return RedirectToAction("Login", "Auth", new { returnUrl = "/email/inbox" });
                }
                
                // PASO 1: Establecer proveedor si viene en la URL
                if (!string.IsNullOrEmpty(selectedProvider))
                {
                    if (Enum.TryParse<EmailProvider>(selectedProvider, true, out var urlProvider))
                    {
                        _providerService.SetSelectedProvider(urlProvider);
                        _logger.LogInformation("Proveedor establecido desde URL: {Provider}", urlProvider);
                    }
                }
                
                // PASO 2: Obtener API Key del usuario autenticado
                // Prioridad: 1. Sesión HTTP -> 2. Query string -> 3. Base de datos
                
                // 1. Intentar desde sesión HTTP
                apiKey = _apiKeyStorageService.GetSavedApiKey(HttpContext) ?? string.Empty;
                if (!string.IsNullOrEmpty(apiKey))
                {
                    _logger.LogInformation("API Key obtenida de sesión HTTP");
                }
                
                // 2. Si no hay en sesión, intentar desde query string
                if (string.IsNullOrEmpty(apiKey))
                {
                    apiKey = HttpContext.Request.Query["apiKey"].ToString();
                    if (!string.IsNullOrEmpty(apiKey))
                    {
                        _apiKeyStorageService.SaveApiKey(apiKey, HttpContext);
                        _logger.LogInformation("API Key obtenida de query string y guardada en sesión");
                    }
                }
                
                // 3. Si aún no hay API Key, cargar desde la base de datos
                if (string.IsNullOrEmpty(apiKey) && int.TryParse(userId, out var userIdInt))
                {
                    try
                    {
                        var userApiKey = await _dbContext.ApiKeys
                            .Where(ak => ak.UserId == userIdInt && ak.IsActive)
                            .OrderByDescending(ak => ak.CreatedAt)
                            .FirstOrDefaultAsync();
                        
                        if (userApiKey != null)
                        {
                            apiKey = userApiKey.Key;
                            _apiKeyStorageService.SaveApiKey(apiKey, HttpContext);
                            HttpContext.Session.SetString("PrimaryApiKey", apiKey);
                            HttpContext.Session.SetString("PrimaryApiKeyId", userApiKey.Id.ToString());
                            
                            _logger.LogInformation("API Key cargada desde BD para usuario {UserId}: {ApiKey} (Tipo: {KeyType})", 
                                userIdInt, 
                                apiKey.Substring(0, Math.Min(15, apiKey.Length)) + "...",
                                userApiKey.KeyType);
                        }
                        else
                        {
                            _logger.LogInformation("Usuario autenticado {UserId} no tiene API Keys activas en BD", userIdInt);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error cargando API Key del usuario autenticado {UserId}", userId);
                    }
                }
                
                // Si hay API Key, validarla y establecer modo demo
                // PERO: Si el usuario está autenticado, NO redirigir aunque la validación falle
                if (!string.IsNullOrEmpty(apiKey))
                {
                    var validation = await _apiKeyService.ValidateApiKeyAsync(apiKey);
                    if (!validation.IsValid)
                    {
                        _logger.LogWarning("API Key inválida: {Message}, pero continuando porque usuario está autenticado", validation.Message);
                        // NO redirigir si el usuario está autenticado - permitir que continúe
                        // La validación de API Key es opcional para usuarios autenticados
                        if (!isUserAuthenticated)
                        {
                        if (validation.RequiresPurchase)
                        {
                            return RedirectToAction("Plans", "Payment", new { 
                                message = validation.Message,
                                apiKey = apiKey 
                            });
                        }
                        
                        return RedirectToAction("Index", "Home", new { 
                            error = validation.Message,
                            apiKey = apiKey 
                        });
                        }
                    }
                    
                    // Calcular créditos restantes (solo si la validación fue exitosa)
                    if (validation.IsValid && validation.ApiKeyInfo != null)
                    {
                        var maxCredits = validation.ApiKeyInfo.KeyType == "demo" ? 
                            validation.ApiKeyInfo.CreditsTotal : 
                            validation.ApiKeyInfo.CreditsTotal;
                        var creditsUsed = validation.ApiKeyInfo.KeyType == "demo" ? 
                            (validation.ApiKeyInfo.AiSuggestionsUsed ?? 0) : 
                            validation.ApiKeyInfo.CreditsUsed;
                        creditsRemaining = maxCredits - creditsUsed;
                    }
                    
                    isDemoMode = validation.ApiKeyInfo?.KeyType == "demo";
                    mode = isDemoMode ? "demo" : "real";
                }
                
                // PASO 3: Obtener emails de la cuenta conectada del usuario
                var emailService = GetEmailService();
                
                try
                {
                    // Obtener cuenta activa del usuario
                    var activeAccount = await _accountService.GetActiveAccountAsync();
                    
                    _logger.LogInformation("🔍 GetActiveAccountAsync retornó: {IsNull}, Email: {Email}, Provider: {Provider}", 
                        activeAccount == null ? "NULL" : "NOT NULL",
                        activeAccount?.Email ?? "N/A",
                        activeAccount?.Provider ?? "N/A");
                    
                    if (activeAccount != null)
                    {
                        // Configurar proveedor según la cuenta activa
                            if (Enum.TryParse<EmailProvider>(activeAccount.Provider, true, out var accountProvider))
                            {
                                _providerService.SetSelectedProvider(accountProvider);
                                emailService = GetEmailService();
                                
                            // Actualizar token en sesión
                                    int expiresInSeconds = 3600;
                                    if (activeAccount.TokenExpiresAt.HasValue)
                                    {
                                        var timeUntilExpiry = activeAccount.TokenExpiresAt.Value - DateTime.UtcNow;
                                        expiresInSeconds = (int)Math.Max(timeUntilExpiry.TotalSeconds, 300);
                                    }
                            
                            if (activeAccount.Provider == "Outlook365")
                            {
                                    _outlookService.SaveTokenToSession(activeAccount.AccessToken, expiresInSeconds);
                                }
                                else if (activeAccount.Provider == "Gmail")
                                {
                                    _gmailService.SaveTokenToSession(activeAccount.AccessToken, expiresInSeconds);
                                }
                                
                            // Obtener emails
                                if (emailService.IsUserAuthenticated())
                                {
                                    emails = await emailService.GetInboxEmailsAsync(pageSize);
                                    userEmail = activeAccount.Email;
                                mode = "real";
                                _logger.LogInformation("Emails obtenidos para usuario autenticado - Email: {Email}, Provider: {Provider}, Count: {Count}", userEmail, activeAccount.Provider, emails.Count);
                                }
                                else
                                {
                                _logger.LogWarning("EmailService no está autenticado después de configurar token para cuenta: {Email}", activeAccount.Email);
                                // Intentar autenticar de nuevo
                                try
                                {
                                    // Actualizar token en sesión nuevamente
                                    if (activeAccount.Provider == "Outlook365")
                                    {
                                        _outlookService.SaveTokenToSession(activeAccount.AccessToken, expiresInSeconds);
                                    }
                                    else if (activeAccount.Provider == "Gmail")
                                    {
                                        _gmailService.SaveTokenToSession(activeAccount.AccessToken, expiresInSeconds);
                                    }
                                    
                                    if (emailService.IsUserAuthenticated())
                                    {
                                        emails = await emailService.GetInboxEmailsAsync(pageSize);
                                        userEmail = activeAccount.Email;
                                        mode = "real";
                                        _logger.LogInformation("Emails obtenidos después de reautenticar - Email: {Email}, Count: {Count}", userEmail, emails.Count);
                                    }
                                }
                                catch (Exception authEx)
                                {
                                    _logger.LogError(authEx, "Error reautenticando para obtener emails");
                                }
                            }
                        }
                    }
                    
                    // Si aún no hay emails, intentar obtener desde sesión del proveedor
                    if (emails.Count == 0 && emailService.IsUserAuthenticated())
                    {
                        try
                        {
                            emails = await emailService.GetInboxEmailsAsync(pageSize);
                            userEmail = HttpContext.Session.GetString("UserEmail") 
                                        ?? HttpContext.Session.GetString("OutlookUserEmail") 
                                        ?? HttpContext.Session.GetString("GmailUserEmail") 
                                        ?? string.Empty;
                            mode = "real";
                            _logger.LogInformation("Emails obtenidos desde sesión del proveedor - Email: {Email}, Count: {Count}", userEmail, emails.Count);
                        }
                        catch (Exception sessionEx)
                        {
                            _logger.LogWarning(sessionEx, "No se pudieron obtener emails desde sesión del proveedor");
                        }
                    }
                    
                    // Si aún no hay emails y no hay cuenta conectada, solo redirigir si realmente no hay autenticación
                    // PERO: Si el usuario está autenticado en la sesión del proveedor, no redirigir aunque no haya cuenta en BD
                    if (emails.Count == 0 && activeAccount == null && !emailService.IsUserAuthenticated())
                    {
                        // No hay cuenta conectada, redirigir a autenticación
                        _logger.LogInformation("Usuario autenticado pero sin cuenta de email conectada ni sesión válida, redirigiendo a autenticación");
                        var returnUrl = $"/email/inbox?page={page}&pageSize={pageSize}&search={search}&sort={sort}&filter={filter}";
                            HttpContext.Session.SetString("ReturnUrl", returnUrl);
                            
                            var currentProvider = _providerService.GetSelectedProvider();
                            var redirectUri = currentProvider == EmailProvider.Gmail
                                ? $"{Request.Scheme}://{Request.Host}/auth/gmail/callback"
                                : $"{Request.Scheme}://{Request.Host}/auth/callback";
                            
                            var loginUrl = emailService.GetLoginUrl(redirectUri, returnUrl);
                            return Redirect(loginUrl);
                        }
                    else if (emails.Count > 0)
                    {
                        // Si hay emails obtenidos (aunque no haya cuenta activa en BD), continuar sin redirigir
                        _logger.LogInformation("✅ Emails obtenidos desde sesión del proveedor, continuando sin redirigir - Count: {Count}", emails.Count);
                    }
                    }
                    catch (UnauthorizedAccessException ex)
                    {
                    _logger.LogError(ex, "Error de autenticación obteniendo emails, redirigiendo a autenticación");
                    var returnUrl = $"/email/inbox?page={page}&pageSize={pageSize}&search={search}&sort={sort}&filter={filter}";
                        HttpContext.Session.SetString("ReturnUrl", returnUrl);
                        
                    var currentProvider = _providerService.GetSelectedProvider();
                    var redirectUri = currentProvider == EmailProvider.Gmail
                            ? $"{Request.Scheme}://{Request.Host}/auth/gmail/callback"
                            : $"{Request.Scheme}://{Request.Host}/auth/callback";
                        
                        var loginUrl = emailService.GetLoginUrl(redirectUri, returnUrl);
                        return Redirect(loginUrl);
                    }
                    catch (Exception ex)
                    {
                    _logger.LogError(ex, "Error obteniendo emails: {Error}", ex.Message);
                    emails = new List<EmailMessage>();
                    message = $"Error obteniendo emails: {ex.Message}. Por favor, intenta autenticarte de nuevo.";
                    // NO redirigir aquí, permitir que se muestre la vista con el mensaje de error
                }

                // Aplicar búsqueda si existe
                if (!string.IsNullOrEmpty(search))
                {
                    emails = emails.Where(e => 
                        (e.Subject?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false) ||
                        (e.From?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false) ||
                        (e.Body?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    ).ToList();
                }

                // Aplicar filtros
                if (filter != "all")
                {
                    emails = ApplyFilter(emails, filter);
                }
                
                // Aplicar ordenación
                emails = ApplySort(emails, sort);
                
                // Para carga on-demand, cargar más correos acumulativamente
                // pageSize representa cuántos correos cargar en total (acumulativo)
                // El cliente solo mostrará los nuevos correos (después de loadedEmailsCount)
                var totalCount = emails.Count;
                var emailsToLoad = Math.Min(pageSize, totalCount);
                var pagedEmails = emails
                    .Take(emailsToLoad)
                    .ToList();

                // Calcular estadísticas
                var stats = CalculateEmailStats(emails);

                // Crear ViewModel usando el ViewModel correcto
                var providerForViewModel = _providerService.GetSelectedProvider();
                var providerString = providerForViewModel.ToString(); // Outlook365 o Gmail
                
                _logger.LogInformation("Proveedor seleccionado para inbox: {Provider} (desde URL: {UrlProvider})", providerString, selectedProvider);
                
                var viewModel = new EmailInboxViewModel
                {
                    Emails = pagedEmails,
                    CurrentPage = page,
                    PageSize = pageSize,
                    TotalCount = totalCount,
                    SearchQuery = search,
                    Mode = mode,
                    IsDemoMode = isDemoMode,
                    ApiKey = apiKey,
                    CreditsRemaining = creditsRemaining,
                    UserEmail = userEmail,
                    Message = message,
                    FilterBy = filter,
                    SortBy = sort,
                    Provider = providerString,
                    UnreadCount = stats.UnreadCount,
                    ImportantCount = stats.ImportantCount,
                    AttachmentsCount = stats.AttachmentsCount,
                    TodayCount = stats.TodayCount,
                    ThisWeekCount = stats.ThisWeekCount
                };

                _logger.LogInformation("✅ Retornando vista Inbox - Emails: {Count}, UserEmail: {UserEmail}, Mode: {Mode}, Provider: {Provider}", 
                    pagedEmails.Count, userEmail, mode, providerString);

                return View("Inbox", viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cargando inbox");
                return View("Error", new ErrorViewModel { 
                    RequestId = HttpContext.TraceIdentifier,
                    Message = "Error cargando emails: " + ex.Message 
                });
            }
        }

        [HttpGet("inbox/load")]
        public async Task<IActionResult> LoadInboxPartial(
            int page = 1,
            int pageSize = DEFAULT_PAGE_SIZE,
            string search = "",
            string sort = "date",
            string filter = "all")
        {
            try
            {
                // Obtener API Key usando el mismo sistema que Inbox
                string apiKey = string.Empty;
                var userSessionService = HttpContext.RequestServices.GetRequiredService<IUserSessionService>();
                
                // PRIMERO: Intentar obtener del UserSession (device_token cookie)
                var deviceToken = HttpContext.Request.Cookies["device_token"] ?? 
                                 HttpContext.Request.Headers["X-Device-Token"].ToString();
                
                if (!string.IsNullOrEmpty(deviceToken))
                {
                    var sessionApiKey = await userSessionService.ValidateDeviceTokenAsync(deviceToken);
                    if (!string.IsNullOrEmpty(sessionApiKey))
                    {
                        apiKey = sessionApiKey;
                        _apiKeyStorageService.SaveApiKey(apiKey, HttpContext);
                        await userSessionService.UpdateLastUsedAsync(deviceToken);
                        _logger.LogInformation("API Key recuperada de UserSession para LoadInboxPartial: {ApiKey}", apiKey?.Substring(0, Math.Min(15, apiKey?.Length ?? 0)) + "...");
                    }
                }
                
                // Si no hay sesión válida, buscar en query string
                if (string.IsNullOrEmpty(apiKey))
                {
                    apiKey = HttpContext.Request.Query["apiKey"].ToString();
                    if (!string.IsNullOrEmpty(apiKey))
                    {
                        _logger.LogInformation("API Key obtenida de query string para LoadInboxPartial");
                    }
                }
                
                // Si no hay en query string, buscar en sesión HTTP guardada
                if (string.IsNullOrEmpty(apiKey))
                {
                    apiKey = _apiKeyStorageService.GetSavedApiKey(HttpContext) ?? string.Empty;
                    if (!string.IsNullOrEmpty(apiKey))
                    {
                        _logger.LogInformation("API Key obtenida de sesión HTTP para LoadInboxPartial");
                    }
                }
                
                var isDemoMode = !string.IsNullOrEmpty(apiKey);
                
                List<EmailMessage> emails;
                
                if (isDemoMode)
                {
                    var validation = await _apiKeyService.ValidateApiKeyAsync(apiKey);
                    if (!validation.IsValid)
                    {
                        return Json(new { error = validation.Message });
                    }
                    
                    // En modo demo, verificar si hay cuenta autenticada
                    var activeAccount = await _accountService.GetActiveAccountAsync();
                    bool hasAuthenticatedAccount = false;
                    
                    if (activeAccount != null)
                    {
                        if (activeAccount.Provider == "Outlook365")
                        {
                            hasAuthenticatedAccount = _outlookService.IsUserAuthenticated() && 
                                                     !string.IsNullOrEmpty(activeAccount.AccessToken) &&
                                                     (!activeAccount.TokenExpiresAt.HasValue || activeAccount.TokenExpiresAt.Value > DateTime.UtcNow);
                        }
                        else if (activeAccount.Provider == "Gmail")
                        {
                            hasAuthenticatedAccount = _gmailService.IsUserAuthenticated() && 
                                                     !string.IsNullOrEmpty(activeAccount.AccessToken) &&
                                                     (!activeAccount.TokenExpiresAt.HasValue || activeAccount.TokenExpiresAt.Value > DateTime.UtcNow);
                        }
                    }
                    
                    if (hasAuthenticatedAccount && activeAccount != null)
                    {
                        // Cambiar al proveedor de la cuenta activa
                        if (Enum.TryParse<EmailProvider>(activeAccount.Provider, true, out var accountProvider))
                        {
                            _providerService.SetSelectedProvider(accountProvider);
                            var emailService = GetEmailService();
                            
                            // Actualizar token en sesión
                            if (activeAccount.Provider == "Outlook365")
                            {
                                int expiresInSeconds = 3600;
                                if (activeAccount.TokenExpiresAt.HasValue)
                                {
                                    var timeUntilExpiry = activeAccount.TokenExpiresAt.Value - DateTime.UtcNow;
                                    expiresInSeconds = (int)Math.Max(timeUntilExpiry.TotalSeconds, 300);
                                }
                                _outlookService.SaveTokenToSession(activeAccount.AccessToken, expiresInSeconds);
                            }
                            else if (activeAccount.Provider == "Gmail")
                            {
                                int expiresInSeconds = 3600;
                                if (activeAccount.TokenExpiresAt.HasValue)
                                {
                                    var timeUntilExpiry = activeAccount.TokenExpiresAt.Value - DateTime.UtcNow;
                                    expiresInSeconds = (int)Math.Max(timeUntilExpiry.TotalSeconds, 300);
                                }
                                _gmailService.SaveTokenToSession(activeAccount.AccessToken, expiresInSeconds);
                            }
                            
                            try
                            {
                                emails = await emailService.GetInboxEmailsAsync(pageSize);
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Error obteniendo emails reales");
                                emails = new List<EmailMessage>();
                            }
                        }
                        else
                        {
                            emails = new List<EmailMessage>();
                        }
                    }
                    else
                    {
                        // No hay cuenta autenticada, retornar lista vacía
                        emails = new List<EmailMessage>();
                    }
                }
                else
                {
                    var emailService = GetEmailService();
                    if (!emailService.IsUserAuthenticated())
                    {
                        return Json(new { error = "No autenticado" });
                    }
                    
                    // Si hay búsqueda, usar SearchEmailsAsync para buscar en toda la historia
                    if (!string.IsNullOrEmpty(search))
                    {
                        try
                        {
                            // Usar búsqueda del servicio para buscar en toda la historia
                            emails = await emailService.SearchEmailsAsync(search);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Error en búsqueda de emails, obteniendo inbox completo");
                            // Fallback: obtener más correos y buscar localmente
                            try
                            {
                                emails = await emailService.GetInboxEmailsAsync(500); // Obtener más correos para búsqueda
                                emails = emails.Where(e => 
                                    (e.Subject?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false) ||
                                    (e.From?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false) ||
                                    (e.Body?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                                ).ToList();
                            }
                            catch (Exception ex2)
                            {
                                _logger.LogError(ex2, "Error obteniendo emails para búsqueda local");
                                emails = new List<EmailMessage>();
                            }
                        }
                    }
                    else
                    {
                        // Sin búsqueda, obtener los correos necesarios para carga on-demand
                        try
                        {
                            // Obtener suficientes correos para la carga acumulativa solicitada
                            // Si pageSize es mayor que 100, obtener más correos para evitar múltiples llamadas
                            emails = await emailService.GetInboxEmailsAsync(Math.Max(pageSize, 100));
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Error obteniendo emails reales");
                            emails = new List<EmailMessage>();
                        }
                    }
                }
                
                // Aplicar filtros
                if (filter != "all")
                {
                    emails = ApplyFilter(emails, filter);
                }
                
                // Aplicar ordenación
                emails = ApplySort(emails, sort);
                
                // Para carga on-demand, cargar más correos acumulativamente
                // pageSize representa cuántos correos cargar en total (acumulativo)
                // El cliente solo mostrará los nuevos correos (después de loadedEmailsCount)
                var totalCount = emails.Count;
                var emailsToLoad = Math.Min(pageSize, totalCount);
                var pagedEmails = emails
                    .Take(emailsToLoad)
                    .ToList();

                // Calcular estadísticas
                var stats = CalculateEmailStats(emails);

                // Generar HTML para la tabla de emails
                var emailsHtml = GenerateEmailTableHtml(pagedEmails, apiKey);
                
                return Json(new
                {
                    success = true,
                    emails = pagedEmails,
                    emailsHtml = emailsHtml,
                    pagination = new
                    {
                        currentPage = page,
                        pageSize = pageSize,
                        totalCount = totalCount,
                        totalPages = (int)Math.Ceiling(totalCount / 20.0), // Para referencia
                        hasPrevious = false, // No usado en carga on-demand
                        hasNext = pagedEmails.Count < totalCount, // Hay más correos si no hemos cargado todos
                        startItem = totalCount > 0 ? 1 : 0,
                        endItem = pagedEmails.Count,
                        hasMore = pagedEmails.Count < totalCount, // Indicador para botón "Cargar más"
                        loadedCount = pagedEmails.Count
                    },
                    stats = new
                    {
                        total = stats.total,
                        unread = stats.UnreadCount,
                        important = stats.ImportantCount,
                        withAttachments = stats.AttachmentsCount,
                        today = stats.TodayCount,
                        thisWeek = stats.ThisWeekCount
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cargando inbox parcial");
                return Json(new { error = ex.Message });
            }
        }

        [HttpGet("view")]
        [HttpGet("view/{id}")]
        public async Task<IActionResult> View(string? id = null, string apiKey = "", string format = "")
        {
            // Si id no viene en la ruta, intentar obtenerlo de la query string
            if (string.IsNullOrEmpty(id))
            {
                id = HttpContext.Request.Query["id"].ToString();
            }
            
                if (string.IsNullOrEmpty(id))
                {
                _logger.LogWarning("Intento de ver email sin ID");
                return RedirectToAction("Inbox", new { error = "ID de correo no proporcionado", apiKey = apiKey });
            }
            
            bool isJsonFormat = format?.ToLower() == "json";
            
            try
            {

                string mode = "demo";
                
                // Si no hay apiKey en query string, intentar obtener de sesión o token de dispositivo
                if (string.IsNullOrEmpty(apiKey))
                {
                    apiKey = _apiKeyStorageService.GetSavedApiKey(HttpContext) ?? string.Empty;
                }
                
                bool isDemoMode = !string.IsNullOrEmpty(apiKey);
                string userEmail = string.Empty;
                int creditsRemaining = 0;

                EmailMessage email;

                if (isDemoMode)
                {
                    // Modo demo con API key
                    var validation = await _apiKeyService.ValidateApiKeyAsync(apiKey);
                    if (!validation.IsValid)
                    {
                        if (isJsonFormat)
                        {
                            return Json(new { success = false, error = validation.Message });
                        }
                        return RedirectToAction("Index", "Home", new { 
                            error = validation.Message,
                            apiKey = apiKey 
                        });
                    }

                    mode = "demo";
                    creditsRemaining = validation.ApiKeyInfo?.CreditsTotal - validation.ApiKeyInfo?.CreditsUsed ?? 100;
                    
                    // Verificar si hay cuenta autenticada
                    var activeAccount = await _accountService.GetActiveAccountAsync();
                    bool hasAuthenticatedAccount = false;
                    
                    if (activeAccount != null)
                    {
                        if (activeAccount.Provider == "Outlook365")
                        {
                            hasAuthenticatedAccount = _outlookService.IsUserAuthenticated() && 
                                                     !string.IsNullOrEmpty(activeAccount.AccessToken) &&
                                                     (!activeAccount.TokenExpiresAt.HasValue || activeAccount.TokenExpiresAt.Value > DateTime.UtcNow);
                        }
                        else if (activeAccount.Provider == "Gmail")
                        {
                            hasAuthenticatedAccount = _gmailService.IsUserAuthenticated() && 
                                                     !string.IsNullOrEmpty(activeAccount.AccessToken) &&
                                                     (!activeAccount.TokenExpiresAt.HasValue || activeAccount.TokenExpiresAt.Value > DateTime.UtcNow);
                        }
                    }
                    
                    if (hasAuthenticatedAccount && activeAccount != null)
                    {
                        // Cambiar al proveedor de la cuenta activa
                        if (Enum.TryParse<EmailProvider>(activeAccount.Provider, true, out var accountProvider))
                        {
                            _providerService.SetSelectedProvider(accountProvider);
                            var emailService = GetEmailService();
                            
                            // Actualizar token en sesión
                            if (activeAccount.Provider == "Outlook365")
                            {
                                int expiresInSeconds = 3600;
                                if (activeAccount.TokenExpiresAt.HasValue)
                                {
                                    var timeUntilExpiry = activeAccount.TokenExpiresAt.Value - DateTime.UtcNow;
                                    expiresInSeconds = (int)Math.Max(timeUntilExpiry.TotalSeconds, 300);
                                }
                                _outlookService.SaveTokenToSession(activeAccount.AccessToken, expiresInSeconds);
                            }
                            else if (activeAccount.Provider == "Gmail")
                            {
                                int expiresInSeconds = 3600;
                                if (activeAccount.TokenExpiresAt.HasValue)
                                {
                                    var timeUntilExpiry = activeAccount.TokenExpiresAt.Value - DateTime.UtcNow;
                                    expiresInSeconds = (int)Math.Max(timeUntilExpiry.TotalSeconds, 300);
                                }
                                _gmailService.SaveTokenToSession(activeAccount.AccessToken, expiresInSeconds);
                            }
                            
                            // Verificar que el servicio esté autenticado después de actualizar el token
                            if (!emailService.IsUserAuthenticated())
                            {
                                _logger.LogWarning("Servicio de email no autenticado después de configurar token para View");
                                if (isJsonFormat)
                                {
                                    return Json(new { success = false, error = "Error de autenticación. Por favor, intenta nuevamente." });
                                }
                                return RedirectToAction("Inbox", new { error = "Error de autenticación. Por favor, intenta nuevamente.", apiKey = apiKey });
                            }
                            
                            try
                            {
                                email = await emailService.GetEmailByIdAsync(id);
                                mode = "real";
                                isDemoMode = false;
                                userEmail = activeAccount.Email;
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Error obteniendo email real por ID: {EmailId}", id);
                                if (isJsonFormat)
                                {
                                    return Json(new { success = false, error = $"Error obteniendo correo: {ex.Message}" });
                                }
                                return RedirectToAction("Inbox", new { error = $"Error obteniendo correo: {ex.Message}", apiKey = apiKey });
                            }
                        }
                        else
                        {
                            if (isJsonFormat)
                            {
                                return Json(new { success = false, error = "Proveedor no válido" });
                            }
                            return RedirectToAction("Inbox", new { error = "Proveedor no válido", apiKey = apiKey });
                        }
                    }
                    else
                    {
                        // Caso especial: usuario autenticado en proveedor pero aún sin cuenta persistida en BD
                        // En este caso intentamos obtener el email directamente del servicio
                        var emailService = GetEmailService();
                        if (emailService.IsUserAuthenticated())
                        {
                            try
                            {
                                // Cambiar al proveedor correcto según la sesión
                                var providerFromSession = HttpContext.Session.GetString("SelectedProvider");
                                if (!string.IsNullOrEmpty(providerFromSession) && Enum.TryParse<EmailProvider>(providerFromSession, true, out var sessionProvider))
                                {
                                    _providerService.SetSelectedProvider(sessionProvider);
                                    emailService = GetEmailService();
                                }
                                
                                email = await emailService.GetEmailByIdAsync(id);
                                mode = "real";
                                isDemoMode = false;
                                
                                // Intentar obtener el email de la sesión si existe
                                userEmail = HttpContext.Session.GetString("UserEmail") 
                                            ?? HttpContext.Session.GetString("OutlookUserEmail") 
                                            ?? HttpContext.Session.GetString("GmailUserEmail") 
                                            ?? string.Empty;
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Error obteniendo email real sin cuenta persistida: {EmailId}", id);
                                if (isJsonFormat)
                                {
                                    return Json(new { success = false, error = $"Error obteniendo correo: {ex.Message}" });
                                }
                                return RedirectToAction("Inbox", new { error = $"Error obteniendo correo: {ex.Message}", apiKey = apiKey });
                            }
                        }
                        else
                        {
                            // No hay cuenta autenticada, no se puede obtener email real
                            if (isJsonFormat)
                            {
                                return Json(new { success = false, error = "No hay cuenta autenticada para ver este correo" });
                            }
                            return RedirectToAction("Inbox", new { error = "No hay cuenta autenticada para ver este correo", apiKey = apiKey });
                        }
                    }
                }
                else
                {
                    // Modo autenticación real
                    var emailService = GetEmailService();
                    if (!emailService.IsUserAuthenticated())
                    {
                        if (isJsonFormat)
                        {
                            return Json(new { success = false, error = "No autenticado. Por favor, inicia sesión." });
                        }
                        
                        // Guardar la URL actual para redirigir después de autenticar
                        var returnUrl = $"/email/view/{id}";
                        HttpContext.Session.SetString("ReturnUrl", returnUrl);
                        
                        // Redirigir a login según el proveedor
                        var provider = _providerService.GetSelectedProvider();
                        var redirectUri = provider == EmailProvider.Gmail
                            ? $"{Request.Scheme}://{Request.Host}/auth/gmail/callback"
                            : $"{Request.Scheme}://{Request.Host}/auth/callback";
                        var loginUrl = emailService.GetLoginUrl(redirectUri, returnUrl);
                        return Redirect(loginUrl);
                    }

                    mode = "real";
                    userEmail = HttpContext.Session.GetString("UserEmail") ?? 
                               await emailService.GetUserEmailFromTokenAsync(emailService.GetAccessTokenFromSession());
                    
                    // Obtener email por ID
                    email = await emailService.GetEmailByIdAsync(id);
                }

                if (email == null)
                {
                    if (isJsonFormat)
                    {
                        return Json(new { success = false, error = "Correo no encontrado" });
                    }
                    return RedirectToAction("Inbox", new { error = "Correo no encontrado", apiKey = apiKey });
                }

                // Si se solicita formato JSON, retornar JSON
                if (isJsonFormat)
                {
                    return Json(new
                    {
                        success = true,
                        id = email.Id,
                        subject = email.Subject,
                        from = email.From,
                        to = email.To,
                        body = email.Body,
                        receivedDateTime = email.ReceivedDateTime,
                        hasAttachments = email.HasAttachments,
                        importance = email.Importance,
                        isRead = email.IsRead
                    });
                }

                // Pasar información a la vista
                ViewBag.Mode = mode;
                ViewBag.ApiKey = apiKey;
                ViewBag.UserEmail = userEmail;
                var emailServiceForView = GetEmailService();
                ViewBag.IsAuthenticated = !isDemoMode && emailServiceForView.IsUserAuthenticated();

                return View("ViewEmail", email);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cargando correo con ID: {EmailId}", id);
                
                if (isJsonFormat)
                {
                    return Json(new { success = false, error = $"Error cargando correo: {ex.Message}" });
                }
                
                return RedirectToAction("Inbox", new { error = "Error cargando correo: " + ex.Message, apiKey = apiKey });
            }
        }

        [HttpPost("generate-reply")]
        public async Task<IActionResult> GenerateReply([FromBody] GenerateReplyRequest request)
        {
            try
            {
                var apiKey = HttpContext.Request.Query["apiKey"].ToString();
                var isDemoMode = !string.IsNullOrEmpty(apiKey);
                
                if (isDemoMode)
                {
                    var validation = await _apiKeyService.ValidateApiKeyAsync(apiKey);
                    if (!validation.IsValid)
                    {
                        return Json(new { success = false, error = validation.Message });
                    }
                    
                    // Consumir crédito/sugerencia IA
                    var consumed = await _apiKeyService.ConsumeAiSuggestionAsync(apiKey);
                    if (!consumed)
                    {
                        return Json(new { 
                            success = false, 
                            error = "Has alcanzado el límite de sugerencias IA. Por favor, adquiere una licencia completa con más créditos.",
                            requiresPurchase = true,
                            redirectUrl = "/purchase/plans" 
                        });
                    }
                }
                else
                {
                    var emailService = GetEmailService();
                    if (!emailService.IsUserAuthenticated())
                    {
                        return Json(new { success = false, error = "No autenticado" });
                    }
                    
                    // Para modo real también requiere API Key
                    var apiKeyReal = HttpContext.Request.Query["apiKey"].ToString();
                    if (string.IsNullOrEmpty(apiKeyReal))
                    {
                        return Json(new { success = false, error = "API Key requerida para usar sugerencias IA" });
                    }
                    
                    var validation = await _apiKeyService.ValidateApiKeyAsync(apiKeyReal);
                    if (!validation.IsValid)
                    {
                        return Json(new { success = false, error = validation.Message });
                    }
                    
                    // Consumir crédito
                    var consumed = await _apiKeyService.ConsumeCreditAsync(apiKeyReal, 1);
                    if (!consumed)
                    {
                        return Json(new { 
                            success = false, 
                            error = "Créditos agotados. Por favor, adquiere más créditos.",
                            requiresPurchase = true,
                            redirectUrl = "/purchase/plans"
                        });
                    }
                }

                var reply = await _aiService.GenerateReplyAsync(
                    request.EmailContent,
                    request.Tone ?? "profesional",
                    request.From ?? "",
                    request.Subject ?? ""
                );

                // Obtener créditos actualizados después de consumir
                var updatedCredits = await GetUpdatedCreditsAsync(apiKey);
                
                return Json(new { 
                    success = true, 
                    reply = reply,
                    creditsRemaining = updatedCredits
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generando respuesta");
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpPost("suggest-replies")]
        public async Task<IActionResult> SuggestReplies([FromBody] SuggestRepliesRequest request)
        {
            try
            {
                var apiKey = HttpContext.Request.Query["apiKey"].ToString();
                var isDemoMode = !string.IsNullOrEmpty(apiKey);
                
                if (isDemoMode)
                {
                    var validation = await _apiKeyService.ValidateApiKeyAsync(apiKey);
                    if (!validation.IsValid)
                    {
                        return Json(new { success = false, error = validation.Message });
                    }
                    
                    // Consumir crédito/sugerencia IA
                    var consumed = await _apiKeyService.ConsumeAiSuggestionAsync(apiKey);
                    if (!consumed)
                    {
                        return Json(new { 
                            success = false, 
                            error = "Has alcanzado el límite de sugerencias IA. Por favor, adquiere una licencia completa con más créditos.",
                            requiresPurchase = true,
                            redirectUrl = "/purchase/plans" 
                        });
                    }
                }
                else
                {
                    var emailService = GetEmailService();
                    if (!emailService.IsUserAuthenticated())
                    {
                        return Json(new { success = false, error = "No autenticado" });
                    }
                    
                    // Para modo real también requiere API Key
                    var apiKeyReal = HttpContext.Request.Query["apiKey"].ToString();
                    if (string.IsNullOrEmpty(apiKeyReal))
                    {
                        return Json(new { success = false, error = "API Key requerida para usar sugerencias IA" });
                    }
                    
                    var validation = await _apiKeyService.ValidateApiKeyAsync(apiKeyReal);
                    if (!validation.IsValid)
                    {
                        return Json(new { success = false, error = validation.Message });
                    }
                    
                    // Consumir crédito
                    var consumed = await _apiKeyService.ConsumeCreditAsync(apiKeyReal, 1);
                    if (!consumed)
                    {
                        return Json(new { 
                            success = false, 
                            error = "Créditos agotados. Por favor, adquiere más créditos.",
                            requiresPurchase = true,
                            redirectUrl = "/purchase/plans"
                        });
                    }
                }

                var suggestions = await _aiService.GenerateSuggestedRepliesAsync(
                    request.EmailContent,
                    request.From ?? "",
                    request.Subject ?? ""
                );

                // Obtener créditos actualizados después de consumir
                var apiKeyForCredits = HttpContext.Request.Query["apiKey"].ToString();
                var updatedCredits = await GetUpdatedCreditsAsync(apiKeyForCredits);

                return Json(new { 
                    success = true, 
                    suggestions = suggestions,
                    creditsRemaining = updatedCredits
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generando sugerencias");
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpPost("analyze-email")]
        public async Task<IActionResult> AnalyzeEmail([FromBody] AnalyzeEmailRequest request)
        {
            try
            {
                var apiKey = HttpContext.Request.Query["apiKey"].ToString();
                var isDemoMode = !string.IsNullOrEmpty(apiKey);
                
                if (isDemoMode)
                {
                    var validation = await _apiKeyService.ValidateApiKeyAsync(apiKey);
                    if (!validation.IsValid)
                    {
                        return Json(new { success = false, error = validation.Message });
                    }
                    
                    // Consumir crédito para análisis
                    var consumed = await _apiKeyService.ConsumeAiSuggestionAsync(apiKey);
                    if (!consumed)
                    {
                        return Json(new { 
                            success = false, 
                            error = "Has alcanzado el límite de sugerencias IA. Por favor, adquiere una licencia completa con más créditos.",
                            requiresPurchase = true,
                            redirectUrl = "/purchase/plans" 
                        });
                    }
                }
                else
                {
                    var emailService = GetEmailService();
                    if (!emailService.IsUserAuthenticated())
                    {
                        return Json(new { success = false, error = "No autenticado" });
                    }
                    
                    // Requerir API Key también en modo real
                    if (string.IsNullOrEmpty(apiKey))
                    {
                        return Json(new { success = false, error = "API Key requerida para análisis IA" });
                    }
                    
                    var validation = await _apiKeyService.ValidateApiKeyAsync(apiKey);
                    if (!validation.IsValid)
                    {
                        return Json(new { success = false, error = validation.Message });
                    }
                    
                    // Consumir crédito
                    var consumed = await _apiKeyService.ConsumeCreditAsync(apiKey, 1);
                    if (!consumed)
                    {
                        return Json(new { 
                            success = false, 
                            error = "Créditos agotados. Por favor, adquiere más créditos.",
                            requiresPurchase = true,
                            redirectUrl = "/purchase/plans"
                        });
                    }
                }

                var analysis = await _aiService.AnalyzeEmailAsync(
                    request.EmailContent,
                    request.From ?? "",
                    request.Subject ?? ""
                );

                // Obtener créditos actualizados después de consumir
                var updatedCredits = await GetUpdatedCreditsAsync(apiKey);

                return Json(new { 
                    success = true, 
                    analysis = analysis,
                    creditsRemaining = updatedCredits
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error analizando correo");
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpPost("generate-requirement")]
        public async Task<IActionResult> GenerateRequirement([FromBody] GenerateRequirementRequest request)
        {
            try
            {
                var apiKey = HttpContext.Request.Query["apiKey"].ToString();
                var isDemoMode = !string.IsNullOrEmpty(apiKey);
                
                if (isDemoMode)
                {
                    var validation = await _apiKeyService.ValidateApiKeyAsync(apiKey);
                    if (!validation.IsValid)
                    {
                        return Json(new { success = false, error = validation.Message });
                    }
                    
                    // Consumir crédito
                    var consumed = await _apiKeyService.ConsumeAiSuggestionAsync(apiKey);
                    if (!consumed)
                    {
                        return Json(new { 
                            success = false, 
                            error = "Has alcanzado el límite de sugerencias IA. Por favor, adquiere una licencia completa con más créditos.",
                            requiresPurchase = true,
                            redirectUrl = "/purchase/plans" 
                        });
                    }
                }
                else
                {
                    var emailService = GetEmailService();
                    if (!emailService.IsUserAuthenticated())
                    {
                        return Json(new { success = false, error = "No autenticado" });
                    }
                    
                    // Requerir API Key también en modo real
                    if (string.IsNullOrEmpty(apiKey))
                    {
                        return Json(new { success = false, error = "API Key requerida" });
                    }
                    
                    var validation = await _apiKeyService.ValidateApiKeyAsync(apiKey);
                    if (!validation.IsValid)
                    {
                        return Json(new { success = false, error = validation.Message });
                    }
                    
                    // Consumir crédito
                    var consumed = await _apiKeyService.ConsumeCreditAsync(apiKey, 1);
                    if (!consumed)
                    {
                        return Json(new { 
                            success = false, 
                            error = "Créditos agotados. Por favor, adquiere más créditos.",
                            requiresPurchase = true,
                            redirectUrl = "/purchase/plans"
                        });
                    }
                }

                var requirementJson = await _aiService.GenerateRequirementAsync(
                    request.EmailContent,
                    request.From ?? "",
                    request.Subject ?? ""
                );

                // Obtener créditos actualizados después de consumir
                var updatedCredits = await GetUpdatedCreditsAsync(apiKey);

                return Json(new { 
                    success = true, 
                    requirementJson = requirementJson,
                    creditsRemaining = updatedCredits
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generando requerimiento");
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpPost("send-reply")]
        public async Task<IActionResult> SendReply([FromBody] SendReplyRequest request, [FromQuery] string? emailId = null)
        {
            try
            {
                // Obtener emailId del query string o del body si está disponible
                var targetEmailId = emailId ?? HttpContext.Request.Query["emailId"].ToString();
                if (string.IsNullOrEmpty(targetEmailId))
                {
                    return Json(new { success = false, error = "EmailId es requerido" });
                }

                var apiKey = HttpContext.Request.Query["apiKey"].ToString();
                var isDemoMode = !string.IsNullOrEmpty(apiKey);
                
                if (isDemoMode)
                {
                    var validation = await _apiKeyService.ValidateApiKeyAsync(apiKey);
                    if (!validation.IsValid)
                    {
                        return Json(new { success = false, error = validation.Message });
                    }
                }
                else
                {
                    var emailService = GetEmailService();
                    if (!emailService.IsUserAuthenticated())
                    {
                        return Json(new { success = false, error = "No autenticado" });
                    }
                    
                    // Requerir API Key también en modo real
                    if (string.IsNullOrEmpty(apiKey))
                    {
                        return Json(new { success = false, error = "API Key requerida para enviar respuestas" });
                    }
                    
                    var validation = await _apiKeyService.ValidateApiKeyAsync(apiKey);
                    if (!validation.IsValid)
                    {
                        return Json(new { success = false, error = validation.Message });
                    }
                }

                // Obtener email original si se usa IA
                string replyContent = request.Content;
                if (request.UseAI && !string.IsNullOrEmpty(request.SuggestionId))
                {
                    var emailService = GetEmailService();
                    var originalEmail = await emailService.GetEmailByIdAsync(targetEmailId);
                    if (originalEmail != null)
                    {
                        var aiResponse = await _aiService.GenerateSuggestedRepliesAsync(
                            originalEmail.Body ?? "",
                            originalEmail.From ?? "",
                            originalEmail.Subject ?? ""
                        );

                        if (request.SuggestionId.StartsWith("suggestion_") && 
                            int.TryParse(request.SuggestionId.Replace("suggestion_", ""), out var suggestionIndex))
                        {
                            if (suggestionIndex >= 0 && suggestionIndex < aiResponse.SuggestedReplies.Count)
                            {
                                replyContent = aiResponse.SuggestedReplies[suggestionIndex];
                            }
                        }
                    }
                }

                var reply = new EmailReply
                {
                    OriginalEmailId = targetEmailId,
                    ReplyContent = replyContent,
                    CcRecipients = request.CcRecipients ?? new List<string>(),
                    BccRecipients = request.BccRecipients ?? new List<string>()
                };

                var emailServiceForSend = GetEmailService();
                var result = await emailServiceForSend.SendReplyAsync(reply);

                if (result)
                {
                    return Json(new { success = true, message = "Respuesta enviada exitosamente" });
                }
                else
                {
                    return Json(new { success = false, error = "Error al enviar la respuesta" });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error enviando respuesta");
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpPost("mark-read")]
        public async Task<IActionResult> MarkAsRead([FromBody] dynamic? request = null)
        {
            try
            {
                string? emailId = null;
                bool isRead = true;
                
                // Intentar obtener los valores del request si existe
                if (request != null)
                {
                    try
                    {
                        emailId = request.emailId?.ToString();
                        if (request.isRead != null)
                        {
                            bool.TryParse(request.isRead?.ToString(), out isRead);
                        }
                    }
                    catch
                    {
                        // Ignorar si no se puede parsear
                    }
                }
                
                if (string.IsNullOrEmpty(emailId))
                {
                    return Json(new { success = false, error = "EmailId es requerido" });
                }
                
                var apiKey = HttpContext.Request.Query["apiKey"].ToString();
                var isDemoMode = !string.IsNullOrEmpty(apiKey);
                
                if (isDemoMode)
                {
                    var validation = await _apiKeyService.ValidateApiKeyAsync(apiKey);
                    if (!validation.IsValid)
                    {
                        return Json(new { success = false, error = validation.Message });
                    }
                }
                else
                {
                    var emailService = GetEmailService();
                    if (!emailService.IsUserAuthenticated())
                    {
                        return Json(new { success = false, error = "No autenticado" });
                    }
                }

                // En modo demo, solo actualizar en memoria/sesión
                // En modo real, actualizar en Outlook
                HttpContext.Session.SetString($"EmailRead_{emailId}", isRead ? "true" : "false");
                
                return Json(new { 
                    success = true, 
                    message = isRead ? "Correo marcado como leído" : "Correo marcado como no leído" 
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error marcando correo como leído");
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpPost("delete")]
        public async Task<IActionResult> DeleteEmail([FromBody] DeleteEmailRequest request, string apiKey = "")
        {
            try
            {
                if (string.IsNullOrEmpty(request?.EmailId))
                {
                    return Json(new { success = false, error = "ID de correo no válido" });
                }

                bool isDemoMode = !string.IsNullOrEmpty(apiKey);
                
                if (isDemoMode)
                {
                    // Validar API key
                    var validation = await _apiKeyService.ValidateApiKeyAsync(apiKey);
                    if (!validation.IsValid)
                    {
                        return Json(new { success = false, error = validation.Message });
                    }
                }
                else
                {
                    // Verificar autenticación
                    var emailService = GetEmailService();
                    if (!emailService.IsUserAuthenticated())
                    {
                        return Json(new { success = false, error = "No autenticado" });
                    }
                    
                    // Requerir API Key también en modo real
                    if (string.IsNullOrEmpty(apiKey))
                    {
                        return Json(new { success = false, error = "API Key requerida" });
                    }
                    
                    var validation = await _apiKeyService.ValidateApiKeyAsync(apiKey);
                    if (!validation.IsValid)
                    {
                        return Json(new { success = false, error = validation.Message });
                    }
                }

                // Eliminar el correo
                var emailServiceForDelete = GetEmailService();
                var result = await emailServiceForDelete.DeleteEmailAsync(request.EmailId);
                
                if (result)
                {
                    return Json(new { 
                        success = true, 
                        message = "Correo eliminado exitosamente" 
                    });
                }
                else
                {
                    return Json(new { 
                        success = false, 
                        error = "No se pudo eliminar el correo" 
                    });
                }
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error eliminando correo");
                return Json(new { 
                    success = false, 
                    error = $"Error eliminando correo: {ex.Message}" 
                });
            }
        }

        // Métodos auxiliares actualizados para trabajar con List<EmailMessage>
        private List<EmailMessage> ApplyFilter(List<EmailMessage> emails, string filter)
        {
            return filter.ToLower() switch
            {
                "unread" => emails.Where(e => !e.IsRead).ToList(),
                "important" => emails.Where(e => e.Importance == "High").ToList(),
                "attachments" => emails.Where(e => e.HasAttachments).ToList(),
                "today" => emails.Where(e => e.ReceivedDateTime.Date == DateTime.Today).ToList(),
                "thisweek" => emails.Where(e => e.ReceivedDateTime >= DateTime.Now.AddDays(-7)).ToList(),
                _ => emails
            };
        }
        private List<EmailMessage> ApplySort(List<EmailMessage> emails, string? sort)
        {
            return (sort ?? "date_desc").ToLower() switch
            {
                "date" or "date_desc" => emails.OrderByDescending(e => e.ReceivedDateTime).ToList(),
                "date_asc" => emails.OrderBy(e => e.ReceivedDateTime).ToList(),
                "from" => emails.OrderBy(e => e.From).ToList(),
                "from_desc" => emails.OrderByDescending(e => e.From).ToList(),
                "subject" => emails.OrderBy(e => e.Subject).ToList(),
                "subject_desc" => emails.OrderByDescending(e => e.Subject).ToList(),
                "importance" => emails
                    .OrderByDescending(e => e.Importance == "High")
                    .ThenByDescending(e => e.ReceivedDateTime)
                    .ToList(),
                _ => emails.OrderByDescending(e => e.ReceivedDateTime).ToList()
            };
        }

        private dynamic CalculateEmailStats(List<EmailMessage> emails)
        {
            return new
            {
                total = emails.Count,
                UnreadCount = emails.Count(e => !e.IsRead),
                ImportantCount = emails.Count(e => e.Importance == "High"),
                AttachmentsCount = emails.Count(e => e.HasAttachments),
                TodayCount = emails.Count(e => e.ReceivedDateTime.Date == DateTime.Today),
                ThisWeekCount = emails.Count(e => e.ReceivedDateTime >= DateTime.Now.AddDays(-7))
            };
        }

        private string GenerateEmailTableHtml(List<EmailMessage> emails, string apiKey)
        {
            if (!emails.Any())
            {
                return @"<div class=""card shadow-sm"">
                    <div class=""card-body text-center py-5"">
                        <i class=""fas fa-inbox fa-4x text-muted mb-3""></i>
                        <h4 class=""text-muted"">No hay correos en la bandeja</h4>
                    </div>
                </div>";
            }

            var html = new System.Text.StringBuilder();
            // Iniciar el card y table-responsive
            html.AppendLine(@"<div class=""card shadow-sm"">
                <div class=""table-responsive"">
                    <table class=""table table-hover email-table mb-0"">
                        <thead>
                            <tr>
                                <th width=""40"">
                                    <div class=""form-check"">
                                        <input class=""form-check-input"" type=""checkbox"" id=""selectAll"">
                                    </div>
                                </th>
                                <th width=""250"">Remitente</th>
                                <th>Asunto</th>
                                <th width=""120"" class=""text-center"">Recibido</th>
                                <th width=""150"" class=""text-center"">Acciones</th>
                            </tr>
                        </thead>
                        <tbody>");

            foreach (var email in emails)
            {
                var isImportant = email.Importance == "High";
                var hasAttachment = email.HasAttachments;
                var isUnread = !email.IsRead;
                var senderInitial = !string.IsNullOrEmpty(email.From) ? email.From.Substring(0, 1).ToUpper() : "?";
                var senderName = !string.IsNullOrEmpty(email.From) ? email.From.Split('@').FirstOrDefault() ?? "Desconocido" : "Desconocido";
                var bodyPreview = !string.IsNullOrEmpty(email.Body) 
                    ? (email.Body.Length > 120 ? email.Body.Substring(0, 120) + "..." : email.Body)
                    : string.Empty;

                html.AppendLine($@"
                <tr class=""email-row {(isUnread ? "unread" : "read")} {(isImportant ? "important" : "")}"" data-id=""{email.Id}"" data-read=""{email.IsRead.ToString().ToLower()}"">
                    <td>
                        <div class=""form-check"">
                            <input class=""form-check-input email-checkbox"" type=""checkbox"" value=""{email.Id}"">
                        </div>
                    </td>
                    <td>
                        <div class=""d-flex align-items-center"">
                            <div class=""sender-avatar {(isImportant ? "bg-danger" : isUnread ? "bg-primary" : "bg-secondary")}"">
                                {senderInitial}
                            </div>
                            <div class=""ms-3"">
                                <div class=""sender-name {(isUnread ? "fw-bold" : "")}"">{System.Net.WebUtility.HtmlEncode(email.From)}</div>
                                <small class=""text-muted"">{System.Net.WebUtility.HtmlEncode(senderName)}</small>
                            </div>
                        </div>
                    </td>
                    <td>
                        <div class=""email-subject"">
                            <div class=""d-flex align-items-center"">
                                <span class=""me-2 {(isUnread ? "fw-bold" : "")}"">{System.Net.WebUtility.HtmlEncode(email.Subject)}</span>
                                {(isUnread ? @"<span class=""badge bg-primary badge-sm""><i class=""fas fa-circle me-1""></i>Nuevo</span>" : "")}
                                {(isImportant ? @"<span class=""badge bg-danger badge-sm""><i class=""fas fa-exclamation-circle me-1""></i>Urgente</span>" : "")}
                                {(hasAttachment ? @"<span class=""badge bg-secondary badge-sm ms-1""><i class=""fas fa-paperclip""></i></span>" : "")}
                            </div>
                            {(string.IsNullOrEmpty(bodyPreview) ? "" : $@"<div class=""email-preview text-muted small mt-1 {(isUnread ? "fw-medium" : "")}"">{System.Net.WebUtility.HtmlEncode(bodyPreview)}</div>")}
                        </div>
                    </td>
                    <td class=""text-center"">
                        <div class=""email-date"">
                            <div>{email.ReceivedDateTime:dd/MM}</div>
                            <small class=""text-muted"">{email.ReceivedDateTime:HH:mm}</small>
                        </div>
                    </td>
                    <td class=""text-center"">
                        <div class=""btn-group"" role=""group"">
                            <a href=""/email/view/{email.Id}?apiKey={apiKey}"" class=""btn btn-sm btn-outline-primary view-email"" title=""Ver correo"" data-id=""{email.Id}"">
                                <i class=""fas fa-eye""></i>
                            </a>
                            <button class=""btn btn-sm btn-outline-success ai-reply-btn"" data-id=""{email.Id}"" data-subject=""{System.Net.WebUtility.HtmlEncode(email.Subject)}"" data-from=""{System.Net.WebUtility.HtmlEncode(email.From)}"" title=""Respuesta IA"">
                                <i class=""fas fa-robot""></i>
                            </button>
                            <button class=""btn btn-sm {(isUnread ? "btn-outline-warning" : "btn-outline-info")} mark-read-btn"" data-id=""{email.Id}"" data-read=""{isUnread.ToString().ToLower()}"" title=""{(isUnread ? "Marcar como leído" : "Marcar como no leído")}"">
                                <i class=""fas fa-{(isUnread ? "check" : "envelope")}""></i>
                            </button>
                        </div>
                    </td>
                </tr>");
            }

            // Cerrar solo la tabla y table-responsive, NO el card
            html.AppendLine(@"</tbody>
                    </table>
                </div>
                <!-- El card-footer se agregará por separado en JavaScript -->");

            return html.ToString();
        }

        // NOTA: Los métodos GenerateEmailTableHtml, GetAISuggestions, GenerateAIReply, AnalyzeEmail,
        // ImproveText, TestAI se mantienen igual, pero necesitarás ajustarlos si usan métodos
        // que no están en tu IEmailService actual.

        // Métodos de autenticación actualizados

        [HttpGet("auth/check")]
        public IActionResult CheckAuth()
        {
            var emailService = GetEmailService();
            var isAuthenticated = emailService.IsUserAuthenticated();
            var userEmail = HttpContext.Session.GetString("UserEmail");
            var apiKey = HttpContext.Request.Query["apiKey"].ToString();
            var provider = _providerService.GetSelectedProvider();
            
            return Json(new {
                authenticated = isAuthenticated,
                userEmail = userEmail,
                hasApiKey = !string.IsNullOrEmpty(apiKey),
                provider = provider.ToString(),
                mode = isAuthenticated ? "real" : (!string.IsNullOrEmpty(apiKey) ? "demo" : "none")
            });
        }

        [HttpGet("accounts/pending")]
        public IActionResult GetPendingAccount()
        {
            try
            {
                var pendingEmail = HttpContext.Session.GetString("PendingAccountEmail");
                var pendingProvider = HttpContext.Session.GetString("PendingAccountProvider");
                
                if (!string.IsNullOrEmpty(pendingEmail) && !string.IsNullOrEmpty(pendingProvider))
                {
                    _logger.LogInformation("Cuenta pendiente encontrada - Email: {Email}, Provider: {Provider}", pendingEmail, pendingProvider);
                    
                    // Limpiar la sesión después de leer
                    HttpContext.Session.Remove("PendingAccountEmail");
                    HttpContext.Session.Remove("PendingAccountProvider");
                    
                    return Json(new { 
                        success = true, 
                        hasPending = true,
                        email = pendingEmail,
                        provider = pendingProvider
                    });
                }
                
                return Json(new { success = true, hasPending = false });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo cuenta pendiente");
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpGet("accounts/configured")]
        public async Task<IActionResult> GetConfiguredAccounts()
        {
            try
            {
                // PASO 1: Obtener API Key con la misma lógica que Inbox
                // Prioridad: 1. UserSession (device_token cookie) -> 2. Query string -> 3. Sesión HTTP
                string apiKey = string.Empty;
                
                var userSessionService = HttpContext.RequestServices.GetRequiredService<IUserSessionService>();
                
                // PRIMERO: Intentar obtener del UserSession (device_token cookie)
                var deviceToken = HttpContext.Request.Cookies["device_token"] ?? 
                                 HttpContext.Request.Headers["X-Device-Token"].ToString();
                
                if (!string.IsNullOrEmpty(deviceToken))
                {
                    var sessionApiKey = await userSessionService.ValidateDeviceTokenAsync(deviceToken);
                    if (!string.IsNullOrEmpty(sessionApiKey))
                    {
                        apiKey = sessionApiKey;
                        _apiKeyStorageService.SaveApiKey(apiKey, HttpContext);
                        _logger.LogInformation("API Key obtenida de UserSession para GetConfiguredAccounts");
                    }
                }
                
                // Si no hay sesión válida, buscar en query string
                if (string.IsNullOrEmpty(apiKey))
                {
                    apiKey = HttpContext.Request.Query["apiKey"].ToString();
                    if (!string.IsNullOrEmpty(apiKey))
                    {
                        _logger.LogInformation("API Key obtenida de query string para GetConfiguredAccounts");
                    }
                }
                
                // Si no hay en query string, buscar en sesión HTTP guardada
                if (string.IsNullOrEmpty(apiKey))
                {
                    apiKey = _apiKeyStorageService.GetSavedApiKey(HttpContext) ?? string.Empty;
                    if (!string.IsNullOrEmpty(apiKey))
                    {
                        _logger.LogInformation("API Key obtenida de sesión HTTP para GetConfiguredAccounts");
                    }
                }
                
                _logger.LogInformation("Obteniendo cuentas configuradas para API Key: {ApiKey}", string.IsNullOrEmpty(apiKey) ? "NINGUNA" : apiKey.Substring(0, Math.Min(10, apiKey.Length)) + "...");
                
                // Si no hay API Key, retornar lista vacía en lugar de generar una nueva
                // Esto evita crear keys demo innecesarias
                if (string.IsNullOrEmpty(apiKey))
                {
                    _logger.LogWarning("No se encontró API Key para obtener cuentas configuradas");
                    return Json(new { success = true, accounts = new List<object>() });
                }
                
                // Asegurar que la API Key esté guardada en sesión
                _apiKeyStorageService.SaveApiKey(apiKey, HttpContext);
                
                // Obtener todas las cuentas guardadas en BD para la API Key actual
                var savedAccounts = await _accountService.GetAccountsAsync();
                var activeAccount = await _accountService.GetActiveAccountAsync();
                
                _logger.LogInformation("Encontradas {Count} cuentas en BD para API Key", savedAccounts.Count);
                
                // Devolver todas las cuentas guardadas (aunque el token pueda estar expirado).
                // El flujo de autenticación y carga de correos se encargará de refrescar tokens si es necesario.
                var accountsList = new List<object>();
                
                foreach (var acc in savedAccounts)
                {
                    accountsList.Add(new
                    {
                        id = acc.Id,
                        provider = acc.Provider,
                        providerName = acc.ProviderName,
                        email = acc.Email,
                        displayName = !string.IsNullOrEmpty(acc.DisplayName) ? acc.DisplayName : acc.Email,
                        isActive = acc.IsActive || (activeAccount != null && acc.Id == activeAccount.Id),
                        icon = acc.Icon ?? (acc.Provider == "Outlook365" ? "fab fa-microsoft" : "fab fa-google"),
                        color = acc.Color ?? (acc.Provider == "Outlook365" ? "bg-blue-500" : "bg-red-500"),
                        lastUsedAt = acc.LastUsedAt,
                        tokenExpiresAt = acc.TokenExpiresAt
                    });
                }
                
                _logger.LogInformation("Devolviendo {Count} cuentas configuradas", accountsList.Count);
                
                return Json(new { success = true, accounts = accountsList });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo cuentas configuradas: {Error}", ex.Message);
                return Json(new { success = false, error = ex.Message, accounts = new List<object>() });
            }
        }

        [HttpPost("accounts/add")]
        public async Task<IActionResult> AddAccount([FromBody] AddAccountRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request?.Provider) || string.IsNullOrEmpty(request?.Email))
                {
                    return Json(new { success = false, error = "Proveedor y email son requeridos" });
                }

                // Obtener el token del proveedor correspondiente
                string accessToken = string.Empty;
                string refreshToken = string.Empty;
                DateTime? tokenExpiresAt = null;

                if (request.Provider == "Outlook365")
                {
                    accessToken = _outlookService.GetAccessTokenFromSession();
                    refreshToken = HttpContext.Session.GetString("OutlookRefreshToken") ?? string.Empty;
                    var tokenExpiryString = HttpContext.Session.GetString("TokenExpiry");
                    if (!string.IsNullOrEmpty(tokenExpiryString) && DateTime.TryParse(tokenExpiryString, out var expiry))
                    {
                        tokenExpiresAt = expiry.ToUniversalTime();
                        _logger.LogInformation("TokenExpiry obtenido de sesión para Outlook365: {TokenExpiry}", tokenExpiresAt);
                    }
                    else
                    {
                        tokenExpiresAt = DateTime.UtcNow.AddHours(1);
                        _logger.LogWarning("No se encontró TokenExpiry en sesión para Outlook365, usando valor por defecto: {TokenExpiry}", tokenExpiresAt);
                    }
                    
                    _logger.LogInformation("Agregando cuenta Outlook365 - Email: {Email}, HasAccessToken: {HasAccessToken}, HasRefreshToken: {HasRefreshToken}, TokenExpiresAt: {TokenExpiresAt}", 
                        request.Email, !string.IsNullOrEmpty(accessToken), !string.IsNullOrEmpty(refreshToken), tokenExpiresAt);
                }
                else if (request.Provider == "Gmail")
                {
                    accessToken = _gmailService.GetAccessTokenFromSession();
                    refreshToken = HttpContext.Session.GetString("GmailRefreshToken") ?? string.Empty;
                    var tokenExpiryString = HttpContext.Session.GetString("GmailTokenExpiry");
                    if (!string.IsNullOrEmpty(tokenExpiryString) && DateTime.TryParse(tokenExpiryString, out var expiry))
                    {
                        tokenExpiresAt = expiry.ToUniversalTime();
                        _logger.LogInformation("TokenExpiry obtenido de sesión para Gmail: {TokenExpiry}", tokenExpiresAt);
                    }
                    else
                    {
                        tokenExpiresAt = DateTime.UtcNow.AddHours(1);
                        _logger.LogWarning("No se encontró TokenExpiry en sesión para Gmail, usando valor por defecto: {TokenExpiry}", tokenExpiresAt);
                    }
                    
                    _logger.LogInformation("Agregando cuenta Gmail - Email: {Email}, HasAccessToken: {HasAccessToken}, HasRefreshToken: {HasRefreshToken}, TokenExpiresAt: {TokenExpiresAt}", 
                        request.Email, !string.IsNullOrEmpty(accessToken), !string.IsNullOrEmpty(refreshToken), tokenExpiresAt);
                }

                if (string.IsNullOrEmpty(accessToken))
                {
                    return Json(new { success = false, error = "No hay token de autenticación disponible. Por favor, autentícate primero." });
                }

                var account = new EmailAccount
                {
                    Email = request.Email,
                    Provider = request.Provider,
                    ProviderName = request.Provider == "Outlook365" ? "Outlook 365" : "Gmail",
                    AccessToken = accessToken,
                    RefreshToken = refreshToken,
                    TokenExpiresAt = tokenExpiresAt,
                    DisplayName = request.DisplayName ?? request.Email,
                    Icon = request.Provider == "Outlook365" ? "fab fa-microsoft" : "fab fa-google",
                    Color = request.Provider == "Outlook365" ? "bg-blue-500" : "bg-red-500"
                };

                _logger.LogInformation("=== INICIO AddAccount Endpoint ===");
                _logger.LogInformation("Datos de cuenta a guardar - Email: {Email}, Provider: {Provider}, HasAccessToken: {HasAccessToken}, HasRefreshToken: {HasRefreshToken}, TokenExpiresAt: {TokenExpiresAt}", 
                    account.Email, account.Provider, !string.IsNullOrEmpty(account.AccessToken), !string.IsNullOrEmpty(account.RefreshToken), account.TokenExpiresAt);

                var addedAccount = await _accountService.AddAccountAsync(account);
                
                _logger.LogInformation("=== FIN AddAccount Endpoint - Cuenta guardada con ID: {AccountId} ===", addedAccount.Id);

                return Json(new { 
                    success = true, 
                    account = new {
                        id = addedAccount.Id,
                        email = addedAccount.Email,
                        provider = addedAccount.Provider,
                        providerName = addedAccount.ProviderName,
                        displayName = addedAccount.DisplayName,
                        icon = addedAccount.Icon,
                        color = addedAccount.Color
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error agregando cuenta");
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpPost("accounts/{accountId}/activate")]
        /// <summary>
        /// Valida y renueva automáticamente los tokens de todas las cuentas activas
        /// Se llama al refrescar la aplicación para asegurar que los tokens estén vigentes
        /// </summary>
        /// <summary>
        /// Obtiene los créditos actualizados para una API Key
        /// </summary>
        private async Task<int> GetUpdatedCreditsAsync(string apiKey)
        {
            try
            {
                if (string.IsNullOrEmpty(apiKey))
                {
                    return 0;
                }

                var validation = await _apiKeyService.ValidateApiKeyAsync(apiKey);
                if (!validation.IsValid || validation.ApiKeyInfo == null)
                {
                    return 0;
                }

                var keyInfo = validation.ApiKeyInfo;
                if (keyInfo.KeyType == "demo")
                {
                    var maxSuggestions = HttpContext.RequestServices.GetRequiredService<IConfiguration>()
                        .GetValue<int>("ApiKeySettings:DemoMaxSuggestions", 10);
                    var used = keyInfo.AiSuggestionsUsed ?? 0;
                    return Math.Max(0, maxSuggestions - used);
                }
                else
                {
                    var total = keyInfo.CreditsTotal;
                    var used = keyInfo.CreditsUsed;
                    return Math.Max(0, total - used);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo créditos actualizados para API Key: {ApiKey}", apiKey);
                return 0;
            }
        }

        /// <summary>
        /// Endpoint para obtener créditos actualizados
        /// </summary>
        [HttpGet("credits")]
        public async Task<IActionResult> GetCredits()
        {
            try
            {
                var apiKey = HttpContext.Request.Query["apiKey"].ToString();
                if (string.IsNullOrEmpty(apiKey))
                {
                    return Json(new { success = false, error = "API Key requerida" });
                }

                var creditsRemaining = await GetUpdatedCreditsAsync(apiKey);
                return Json(new { 
                    success = true, 
                    creditsRemaining = creditsRemaining 
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo créditos");
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpPost("accounts/validate-and-refresh")]
        public async Task<IActionResult> ValidateAndRefreshAccounts()
        {
            try
            {
                _logger.LogInformation("=== VALIDACIÓN Y RENOVACIÓN AUTOMÁTICA DE TOKENS ===");
                
                var accounts = await _accountService.GetAccountsAsync();
                var refreshedCount = 0;
                var errors = new List<string>();
                
                foreach (var account in accounts)
                {
                    try
                    {
                        // Verificar si el token está expirado o próximo a expirar (menos de 5 minutos)
                        bool needsRefresh = false;
                        
                        if (account.TokenExpiresAt.HasValue)
                        {
                            var timeUntilExpiry = account.TokenExpiresAt.Value - DateTime.UtcNow;
                            needsRefresh = timeUntilExpiry.TotalMinutes < 5;
                            
                            _logger.LogInformation("Cuenta {Email} - Expira en: {Minutes} minutos, Necesita renovación: {NeedsRefresh}", 
                                account.Email, timeUntilExpiry.TotalMinutes, needsRefresh);
                        }
                        else if (string.IsNullOrEmpty(account.AccessToken))
                        {
                            needsRefresh = true;
                            _logger.LogWarning("Cuenta {Email} - No tiene access token, necesita renovación", account.Email);
                        }
                        
                        if (needsRefresh && !string.IsNullOrEmpty(account.RefreshToken))
                        {
                            _logger.LogInformation("Renovando token para cuenta {Email} (Provider: {Provider})", account.Email, account.Provider);
                            
                            string? newAccessToken = null;
                            string? newRefreshToken = null;
                            DateTime? newExpiry = null;
                            
                            if (account.Provider == "Gmail")
                            {
                                try
                                {
                                    newAccessToken = await _gmailService.RefreshTokenAsync(account.RefreshToken);
                                    if (!string.IsNullOrEmpty(newAccessToken))
                                    {
                                        // Obtener el nuevo refresh token y expiry de la sesión si están disponibles
                                        var updatedRefreshToken = HttpContext.Session.GetString("GmailRefreshToken");
                                        var updatedExpiry = HttpContext.Session.GetString("GmailTokenExpiry");
                                        
                                        if (!string.IsNullOrEmpty(updatedRefreshToken))
                                        {
                                            newRefreshToken = updatedRefreshToken;
                                        }
                                        
                                        if (!string.IsNullOrEmpty(updatedExpiry) && DateTime.TryParse(updatedExpiry, out var expiryDate))
                                        {
                                            newExpiry = expiryDate;
                                        }
                                        else
                                        {
                                            // Estimar expiry (normalmente 1 hora para Gmail)
                                            newExpiry = DateTime.UtcNow.AddHours(1);
                                        }
                                        
                                        refreshedCount++;
                                        _logger.LogInformation("✅ Token renovado exitosamente para cuenta Gmail: {Email}", account.Email);
                                    }
                                }
                                catch (Exception ex)
                                {
                                    _logger.LogError(ex, "Error renovando token Gmail para cuenta {Email}", account.Email);
                                    errors.Add($"Error renovando token para {account.Email}: {ex.Message}");
                                }
                            }
                            else if (account.Provider == "Outlook365")
                            {
                                try
                                {
                                    newAccessToken = await _outlookService.RefreshTokenAsync(account.RefreshToken);
                                    if (!string.IsNullOrEmpty(newAccessToken))
                                    {
                                        // Obtener el nuevo refresh token y expiry de la sesión si están disponibles
                                        var updatedRefreshToken = HttpContext.Session.GetString("OutlookRefreshToken");
                                        var updatedExpiry = HttpContext.Session.GetString("OutlookTokenExpiry");
                                        
                                        if (!string.IsNullOrEmpty(updatedRefreshToken))
                                        {
                                            newRefreshToken = updatedRefreshToken;
                                        }
                                        
                                        if (!string.IsNullOrEmpty(updatedExpiry) && DateTime.TryParse(updatedExpiry, out var expiryDate))
                                        {
                                            newExpiry = expiryDate;
                                        }
                                        else
                                        {
                                            // Estimar expiry (normalmente 1 hora para Outlook)
                                            newExpiry = DateTime.UtcNow.AddHours(1);
                                        }
                                        
                                        refreshedCount++;
                                        _logger.LogInformation("✅ Token renovado exitosamente para cuenta Outlook365: {Email}", account.Email);
                                    }
                                }
                                catch (Exception ex)
                                {
                                    _logger.LogError(ex, "Error renovando token Outlook365 para cuenta {Email}", account.Email);
                                    errors.Add($"Error renovando token para {account.Email}: {ex.Message}");
                                }
                            }
                            
                            // Actualizar la cuenta con los nuevos tokens si se renovaron
                            if (!string.IsNullOrEmpty(newAccessToken))
                            {
                                account.AccessToken = newAccessToken;
                                if (!string.IsNullOrEmpty(newRefreshToken))
                                {
                                    account.RefreshToken = newRefreshToken;
                                }
                                if (newExpiry.HasValue)
                                {
                                    account.TokenExpiresAt = newExpiry;
                                }
                                
                                await _accountService.UpdateAccountAsync(account);
                                
                                // Actualizar también en la sesión si es la cuenta activa
                                var activeAccount = await _accountService.GetActiveAccountAsync();
                                if (activeAccount != null && activeAccount.Id == account.Id)
                                {
                                    if (account.Provider == "Gmail")
                                    {
                                        HttpContext.Session.SetString("GmailAccessToken", newAccessToken);
                                        if (!string.IsNullOrEmpty(newRefreshToken))
                                        {
                                            HttpContext.Session.SetString("GmailRefreshToken", newRefreshToken);
                                        }
                                        if (newExpiry.HasValue)
                                        {
                                            HttpContext.Session.SetString("GmailTokenExpiry", newExpiry.Value.ToString("O"));
                                        }
                                    }
                                    else if (account.Provider == "Outlook365")
                                    {
                                        HttpContext.Session.SetString("OutlookAccessToken", newAccessToken);
                                        if (!string.IsNullOrEmpty(newRefreshToken))
                                        {
                                            HttpContext.Session.SetString("OutlookRefreshToken", newRefreshToken);
                                        }
                                        if (newExpiry.HasValue)
                                        {
                                            HttpContext.Session.SetString("OutlookTokenExpiry", newExpiry.Value.ToString("O"));
                                        }
                                    }
                                    
                                    await HttpContext.Session.CommitAsync();
                                    _logger.LogInformation("Tokens actualizados en sesión para cuenta activa: {Email}", account.Email);
                                }
                            }
                        }
                        else if (needsRefresh && string.IsNullOrEmpty(account.RefreshToken))
                        {
                            _logger.LogWarning("Cuenta {Email} necesita renovación pero no tiene refresh token", account.Email);
                            errors.Add($"Cuenta {account.Email} necesita autenticación (sin refresh token)");
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error procesando cuenta {Email}", account.Email);
                        errors.Add($"Error procesando {account.Email}: {ex.Message}");
                    }
                }
                
                _logger.LogInformation("=== VALIDACIÓN COMPLETADA ===");
                _logger.LogInformation("Cuentas procesadas: {Total}, Tokens renovados: {Refreshed}, Errores: {Errors}", 
                    accounts.Count, refreshedCount, errors.Count);
                
                return Json(new
                {
                    success = true,
                    accountsProcessed = accounts.Count,
                    tokensRefreshed = refreshedCount,
                    errors = errors,
                    message = refreshedCount > 0 
                        ? $"Se renovaron {refreshedCount} token(s) automáticamente" 
                        : "Todos los tokens están vigentes"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en validación y renovación automática de tokens");
                return Json(new
                {
                    success = false,
                    error = ex.Message
                });
            }
        }

        public async Task<IActionResult> ActivateAccount(string accountId)
        {
            try
            {
                var account = await _accountService.GetAccountAsync(accountId);
                if (account == null)
                {
                    return Json(new { success = false, error = "Cuenta no encontrada" });
                }

                var success = await _accountService.SetActiveAccountAsync(accountId);
                if (!success)
                {
                    return Json(new { success = false, error = "No se pudo activar la cuenta" });
                }

                // Cambiar el proveedor según la cuenta activa
                if (Enum.TryParse<EmailProvider>(account.Provider, true, out var provider))
                {
                    _providerService.SetSelectedProvider(provider);
                }

                // Establecer el token de la cuenta activa en la sesión para que el servicio de email lo use
                if (!string.IsNullOrEmpty(account.AccessToken))
                {
                    string accessToken = account.AccessToken;
                    string refreshToken = account.RefreshToken ?? string.Empty;
                    DateTime? tokenExpiresAt = account.TokenExpiresAt;
                    
                    // Verificar si el token está expirado o está por expirar (menos de 5 minutos)
                    bool needsRefresh = false;
                    if (tokenExpiresAt.HasValue)
                    {
                        var timeUntilExpiry = tokenExpiresAt.Value - DateTime.UtcNow;
                        needsRefresh = timeUntilExpiry.TotalMinutes < 5;
                    }
                    else
                    {
                        // Si no hay fecha de expiración, asumir que está expirado
                        needsRefresh = true;
                    }
                    
                    // Renovar token si es necesario y hay refresh token disponible
                    if (needsRefresh && !string.IsNullOrEmpty(refreshToken))
                    {
                        try
                        {
                            if (account.Provider == "Gmail")
                            {
                                var newToken = await _gmailService.RefreshTokenAsync(refreshToken);
                                accessToken = newToken;
                                
                                // Actualizar token en la base de datos
                                account.AccessToken = newToken;
                                account.TokenExpiresAt = DateTime.UtcNow.AddHours(1); // Los tokens de Gmail duran 1 hora
                                
                                // Si el refresh token fue actualizado, guardarlo también
                                var updatedRefreshToken = HttpContext.Session.GetString("GmailRefreshToken");
                                if (!string.IsNullOrEmpty(updatedRefreshToken))
                                {
                                    account.RefreshToken = updatedRefreshToken;
                                }
                                
                                await _accountService.UpdateAccountAsync(account);
                                _logger.LogInformation("Token de Gmail renovado y actualizado en base de datos para cuenta: {Email}", account.Email);
                            }
                            else if (account.Provider == "Outlook365")
                            {
                                // Para Outlook 365, usar el servicio inyectado
                                var newToken = await _outlookService.RefreshTokenAsync(refreshToken);
                                accessToken = newToken;
                                
                                // Actualizar token en la base de datos
                                account.AccessToken = newToken;
                                account.TokenExpiresAt = DateTime.UtcNow.AddHours(1);
                                
                                var updatedRefreshToken = HttpContext.Session.GetString("OutlookRefreshToken");
                                if (!string.IsNullOrEmpty(updatedRefreshToken))
                                {
                                    account.RefreshToken = updatedRefreshToken;
                                }
                                
                                await _accountService.UpdateAccountAsync(account);
                                _logger.LogInformation("Token de Outlook 365 renovado y actualizado en base de datos para cuenta: {Email}", account.Email);
                            }
                        }
                        catch (Exception refreshEx)
                        {
                            _logger.LogWarning(refreshEx, "No se pudo renovar el token para la cuenta {Email}, usando token existente", account.Email);
                            // Continuar con el token existente aunque esté expirado
                        }
                    }
                    
                    // Calcular expiración para la sesión
                    int expiresInSeconds = 3600;
                    if (tokenExpiresAt.HasValue)
                    {
                        var timeUntilExpiry = tokenExpiresAt.Value - DateTime.UtcNow;
                        expiresInSeconds = (int)Math.Max(timeUntilExpiry.TotalSeconds, 300); // Mínimo 5 minutos
                    }

                    if (account.Provider == "Outlook365")
                    {
                        // Guardar token de Outlook en la sesión
                        _outlookService.SaveTokenToSession(accessToken, expiresInSeconds);
                        
                        // Guardar refresh token si existe
                        if (!string.IsNullOrEmpty(refreshToken))
                        {
                            HttpContext.Session.SetString("OutlookRefreshToken", refreshToken);
                        }
                        
                        HttpContext.Session.SetString("OutlookUserEmail", account.Email);
                    }
                    else if (account.Provider == "Gmail")
                    {
                        // Guardar token de Gmail en la sesión
                        _gmailService.SaveTokenToSession(accessToken, expiresInSeconds);
                        
                        // Guardar refresh token si existe
                        if (!string.IsNullOrEmpty(refreshToken))
                        {
                            HttpContext.Session.SetString("GmailRefreshToken", refreshToken);
                        }
                        
                        HttpContext.Session.SetString("GmailUserEmail", account.Email);
                    }
                    else
                    {
                        return Json(new { success = false, error = "Proveedor no válido" });
                    }

                    // Guardar el email del usuario en sesión
                    HttpContext.Session.SetString("UserEmail", account.Email);
                }

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error activando cuenta");
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpDelete("accounts/{accountId}")]
        public async Task<IActionResult> DeleteAccount(string accountId)
        {
            try
            {
                var success = await _accountService.DeleteAccountAsync(accountId);
                if (!success)
                {
                    return Json(new { success = false, error = "Cuenta no encontrada" });
                }

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando cuenta");
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpPost("accounts/switch")]
        public async Task<IActionResult> SwitchProvider([FromBody] SwitchProviderRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request?.Provider))
                {
                    return Json(new { success = false, error = "Proveedor no especificado" });
                }

                if (!Enum.TryParse<EmailProvider>(request.Provider, out var provider))
                {
                    return Json(new { success = false, error = "Proveedor inválido" });
                }

                // Verificar que el proveedor esté autenticado
                IEmailService emailService;
                if (provider == EmailProvider.Gmail)
                {
                    emailService = _gmailService;
                }
                else
                {
                    emailService = _outlookService;
                }
                
                if (!emailService.IsUserAuthenticated())
                {
                    return Json(new { 
                        success = false, 
                        error = "Esta cuenta no está autenticada",
                        requiresAuth = true,
                        provider = provider.ToString()
                    });
                }

                // Cambiar el proveedor
                _providerService.SetSelectedProvider(provider);
                
                // Actualizar el email del usuario en sesión según el proveedor activo
                string userEmail;
                if (provider == EmailProvider.Gmail)
                {
                    var gmailToken = _gmailService.GetAccessTokenFromSession();
                    if (!string.IsNullOrEmpty(gmailToken))
                    {
                        userEmail = await _gmailService.GetUserEmailFromTokenAsync(gmailToken);
                    }
                    else
                    {
                        userEmail = HttpContext.Session.GetString("GmailUserEmail") ?? "usuario@gmail.com";
                    }
                    HttpContext.Session.SetString("UserEmail", userEmail);
                }
                else
                {
                    var outlookToken = _outlookService.GetAccessTokenFromSession();
                    if (!string.IsNullOrEmpty(outlookToken))
                    {
                        userEmail = await _outlookService.GetUserEmailFromTokenAsync(outlookToken);
                    }
                    else
                    {
                        userEmail = HttpContext.Session.GetString("OutlookUserEmail") ?? "usuario@outlook.com";
                    }
                    HttpContext.Session.SetString("UserEmail", userEmail);
                }
                
                return Json(new { 
                    success = true, 
                    provider = provider.ToString(),
                    userEmail = userEmail,
                    message = $"Cambiado a {provider.ToString()}"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cambiando proveedor");
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpGet("auth/status")]
        public async Task<IActionResult> AuthStatus()
        {
            try
            {
                var emailServiceForCheck = GetEmailService();
                var isAuthenticated = emailServiceForCheck.IsUserAuthenticated();
                var userEmail = HttpContext.Session.GetString("UserEmail");
                
                if (isAuthenticated)
                {
                    // Probar conexión a Graph
                    var emailServiceForStats = GetEmailService();
                    var emails = await emailServiceForStats.GetInboxEmailsAsync(5);
                    var hasAccess = emails != null && emails.Any();
                    
                    return Json(new {
                        status = "authenticated",
                        userEmail = userEmail,
                        hasGraphAccess = hasAccess,
                        emailCount = emails?.Count ?? 0,
                        aiEnabled = true
                    });
                }
                
                // Obtener URL de login del servicio
                var redirectUri = Url.Action("Callback", "Auth", null, Request.Scheme);
                var emailServiceForLogin = GetEmailService();
                var provider = _providerService.GetSelectedProvider();
                var callbackUri = provider == EmailProvider.Gmail
                    ? $"{Request.Scheme}://{Request.Host}/auth/gmail/callback"
                    : redirectUri;
                var loginUrl = emailServiceForLogin.GetLoginUrl(callbackUri);
                
                return Json(new {
                    status = "not_authenticated",
                    loginUrl = loginUrl,
                    demoAvailable = true
                });
            }
            catch (Exception ex)
            {
                return Json(new {
                    status = "error",
                    message = ex.Message,
                    aiEnabled = false
                });
            }
        }

        [HttpGet("logout")]
        public IActionResult Logout()
        {
            var emailServiceForLogout = GetEmailService();
            emailServiceForLogout.Logout();
            return RedirectToAction("Inbox", new { message = "Sesión cerrada correctamente" });
        }

        [HttpGet("inbox/stats")]
        public async Task<IActionResult> GetStats()
        {
            try
            {
                var apiKey = HttpContext.Request.Query["apiKey"].ToString();
                var isDemoMode = !string.IsNullOrEmpty(apiKey);
                
                List<EmailMessage> emails;
                
                if (isDemoMode)
                {
                    var validation = await _apiKeyService.ValidateApiKeyAsync(apiKey);
                    if (!validation.IsValid)
                    {
                        return Json(new { success = false, error = validation.Message });
                    }
                    
                    // Verificar si hay cuenta autenticada
                    var activeAccount = await _accountService.GetActiveAccountAsync();
                    bool hasAuthenticatedAccount = false;
                    
                    if (activeAccount != null)
                    {
                        if (activeAccount.Provider == "Outlook365")
                        {
                            hasAuthenticatedAccount = _outlookService.IsUserAuthenticated() && 
                                                     !string.IsNullOrEmpty(activeAccount.AccessToken) &&
                                                     (!activeAccount.TokenExpiresAt.HasValue || activeAccount.TokenExpiresAt.Value > DateTime.UtcNow);
                        }
                        else if (activeAccount.Provider == "Gmail")
                        {
                            hasAuthenticatedAccount = _gmailService.IsUserAuthenticated() && 
                                                     !string.IsNullOrEmpty(activeAccount.AccessToken) &&
                                                     (!activeAccount.TokenExpiresAt.HasValue || activeAccount.TokenExpiresAt.Value > DateTime.UtcNow);
                        }
                    }
                    
                    if (hasAuthenticatedAccount && activeAccount != null)
                    {
                        // Cambiar al proveedor de la cuenta activa
                        if (Enum.TryParse<EmailProvider>(activeAccount.Provider, true, out var accountProvider))
                        {
                            _providerService.SetSelectedProvider(accountProvider);
                            var emailService = GetEmailService();
                            
                            // Actualizar token en sesión
                            if (activeAccount.Provider == "Outlook365")
                            {
                                int expiresInSeconds = 3600;
                                if (activeAccount.TokenExpiresAt.HasValue)
                                {
                                    var timeUntilExpiry = activeAccount.TokenExpiresAt.Value - DateTime.UtcNow;
                                    expiresInSeconds = (int)Math.Max(timeUntilExpiry.TotalSeconds, 300);
                                }
                                _outlookService.SaveTokenToSession(activeAccount.AccessToken, expiresInSeconds);
                            }
                            else if (activeAccount.Provider == "Gmail")
                            {
                                int expiresInSeconds = 3600;
                                if (activeAccount.TokenExpiresAt.HasValue)
                                {
                                    var timeUntilExpiry = activeAccount.TokenExpiresAt.Value - DateTime.UtcNow;
                                    expiresInSeconds = (int)Math.Max(timeUntilExpiry.TotalSeconds, 300);
                                }
                                _gmailService.SaveTokenToSession(activeAccount.AccessToken, expiresInSeconds);
                            }
                            
                            try
                            {
                                emails = await emailService.GetInboxEmailsAsync(1000);
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Error obteniendo emails reales para estadísticas");
                                emails = new List<EmailMessage>();
                            }
                        }
                        else
                        {
                            emails = new List<EmailMessage>();
                        }
                    }
                    else
                    {
                        emails = new List<EmailMessage>();
                    }
                }
                else
                {
                    var emailService = GetEmailService();
                    if (!emailService.IsUserAuthenticated())
                    {
                        return Json(new { success = false, error = "No autenticado" });
                    }
                    
                    try
                    {
                        emails = await emailService.GetInboxEmailsAsync(1000);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error obteniendo emails reales para estadísticas");
                        emails = new List<EmailMessage>();
                    }
                }
                
                var stats = CalculateEmailStats(emails);
                
                return Json(new
                {
                    success = true,
                    stats = new
                    {
                        total = stats.total,
                        unread = stats.UnreadCount,
                        important = stats.ImportantCount,
                        withAttachments = stats.AttachmentsCount,
                        today = stats.TodayCount,
                        thisWeek = stats.ThisWeekCount
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo estadísticas");
                return Json(new { success = false, error = ex.Message });
            }
        }

        // ========== API ENDPOINTS PARA INBOX ==========

        [HttpGet("api/emails")]
        public async Task<IActionResult> GetEmailsApi(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50,
            [FromQuery] string? category = null,
            [FromQuery] string? priority = null,
            [FromQuery] string? search = null,
            [FromQuery] string? filter = "all",
            [FromQuery] string? sort = "date")
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                var emailService = GetEmailService();

                if (string.IsNullOrEmpty(userId) && !emailService.IsUserAuthenticated())
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                // Obtener emails
                var allEmails = await emailService.GetInboxEmailsAsync(500); // Obtener más para filtrar

                // Aplicar filtros
                var filteredEmails = ApplyFilters(allEmails, category, priority, search, filter);

                // Aplicar ordenación
                filteredEmails = ApplySort(filteredEmails, sort);

                // Paginación
                var totalCount = filteredEmails.Count;
                var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
                var pagedEmails = filteredEmails
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToList();

                return Ok(new
                {
                    success = true,
                    emails = pagedEmails.Select(e => new
                    {
                        id = e.Id,
                        subject = e.Subject,
                        from = e.From,
                        to = e.To,
                        body = e.Body?.Length > 200 ? e.Body.Substring(0, 200) + "..." : e.Body,
                        receivedDateTime = e.ReceivedDateTime,
                        isRead = e.IsRead,
                        hasAttachments = e.HasAttachments,
                        importance = e.Importance
                    }),
                    pagination = new
                    {
                        page,
                        pageSize,
                        totalCount,
                        totalPages,
                        hasNextPage = page < totalPages,
                        hasPreviousPage = page > 1
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo emails API");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/emails/batch-action")]
        public async Task<IActionResult> BatchAction([FromBody] BatchEmailActionRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                var emailService = GetEmailService();

                if (string.IsNullOrEmpty(userId) && !emailService.IsUserAuthenticated())
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var results = new List<object>();

                foreach (var emailId in request.EmailIds)
                {
                    try
                    {
                        var email = await emailService.GetEmailByIdAsync(emailId);
                        if (email == null)
                        {
                            results.Add(new { emailId, success = false, error = "Email no encontrado" });
                            continue;
                        }

                        bool success = false;
                        string message = "";

                        switch (request.Action.ToLower())
                        {
                            case "mark_read":
                                // Marcar como leído (implementar según proveedor)
                                success = true;
                                message = "Marcado como leído";
                                break;

                            case "mark_unread":
                                // Marcar como no leído
                                success = true;
                                message = "Marcado como no leído";
                                break;

                            case "delete":
                                success = await emailService.DeleteEmailAsync(emailId);
                                message = success ? "Eliminado" : "Error al eliminar";
                                break;

                            case "archive":
                                // Archivar (implementar según proveedor)
                                success = true;
                                message = "Archivado";
                                break;

                            case "add_label":
                                // Agregar etiqueta (implementar según proveedor)
                                success = true;
                                message = $"Etiqueta '{request.Label}' agregada";
                                break;

                            default:
                                success = false;
                                message = $"Acción '{request.Action}' no soportada";
                                break;
                        }

                        results.Add(new { emailId, success, message });
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error procesando email {EmailId} en batch action", emailId);
                        results.Add(new { emailId, success = false, error = ex.Message });
                    }
                }

                return Ok(new
                {
                    success = true,
                    results,
                    totalProcessed = results.Count,
                    successful = results.Count(r => r.GetType().GetProperty("success")?.GetValue(r) as bool? == true)
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en batch action");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpGet("api/emails/{id}/embedded-image")]
        public async Task<IActionResult> GetEmbeddedImage(string id, [FromQuery] string cid)
        {
            try
            {
                if (string.IsNullOrEmpty(cid))
                {
                    return BadRequest(new { error = "Content-ID (cid) es requerido" });
                }

                var emailService = GetEmailService();
                if (!emailService.IsUserAuthenticated())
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

        [HttpGet("api/proxy-image")]
        public async Task<IActionResult> ProxyImage([FromQuery] string url)
        {
            try
            {
                if (string.IsNullOrEmpty(url))
                {
                    return BadRequest(new { error = "URL es requerida" });
                }

                var emailService = GetEmailService();
                if (!emailService.IsUserAuthenticated())
                {
                    return Unauthorized(new { error = "No autenticado" });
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

        [HttpGet("api/emails/{id}")]
        public async Task<IActionResult> GetEmailByIdApi(string id)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                var emailService = GetEmailService();

                if (string.IsNullOrEmpty(userId) && !emailService.IsUserAuthenticated())
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var email = await emailService.GetEmailByIdAsync(id);
                if (email == null)
                {
                    return NotFound(new { error = "Email no encontrado" });
                }

                return Ok(new
                {
                    success = true,
                    email = new
                    {
                        id = email.Id,
                        subject = email.Subject,
                        from = email.From,
                        to = email.To,
                        body = email.Body,
                        receivedDateTime = email.ReceivedDateTime,
                        isRead = email.IsRead,
                        hasAttachments = email.HasAttachments,
                        importance = email.Importance
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo email {EmailId}", id);
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpGet("api/ai/suggestions/{emailId}")]
        public async Task<IActionResult> GetAISuggestionsForEmail(string emailId)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                var emailService = GetEmailService();

                if (string.IsNullOrEmpty(userId) && !emailService.IsUserAuthenticated())
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var email = await emailService.GetEmailByIdAsync(emailId);
                if (email == null)
                {
                    return NotFound(new { error = "Email no encontrado" });
                }

                // Generar sugerencias de IA
                var aiResponse = await _aiService.GenerateSuggestedRepliesAsync(
                    email.Body ?? "",
                    email.From ?? "",
                    email.Subject ?? ""
                );

                // Formatear sugerencias con scores
                // Extraer tonos del análisis si están disponibles
                var tones = new[] { "Profesional", "Amigable", "Conciso" };
                var formattedSuggestions = aiResponse.SuggestedReplies
                    .Take(3)
                    .Select((text, index) => new
                    {
                        id = $"suggestion_{index}",
                        text = text,
                        tone = index < tones.Length ? tones[index] : "Profesional",
                        score = 0.9 - (index * 0.1), // Score decreciente
                        preview = text.Length > 100 ? text.Substring(0, 100) + "..." : text
                    })
                    .OrderByDescending(s => s.score)
                    .ToList();

                return Ok(new
                {
                    success = true,
                    suggestions = formattedSuggestions
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generando sugerencias para email {EmailId}", emailId);
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/emails/{id}/reply")]
        public async Task<IActionResult> SendReplyApi(string id, [FromBody] SendReplyRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                var emailService = GetEmailService();

                if (string.IsNullOrEmpty(userId) && !emailService.IsUserAuthenticated())
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var originalEmail = await emailService.GetEmailByIdAsync(id);
                if (originalEmail == null)
                {
                    return NotFound(new { error = "Email no encontrado" });
                }

                // Si usa IA y hay suggestionId, obtener el contenido de la sugerencia
                string replyContent = request.Content;
                if (request.UseAI && !string.IsNullOrEmpty(request.SuggestionId))
                {
                    // Obtener sugerencias y usar la seleccionada
                    var aiResponse = await _aiService.GenerateSuggestedRepliesAsync(
                        originalEmail.Body ?? "",
                        originalEmail.From ?? "",
                        originalEmail.Subject ?? ""
                    );

                    // Buscar la sugerencia por ID (suggestion_0, suggestion_1, etc.)
                    if (request.SuggestionId.StartsWith("suggestion_") && 
                        int.TryParse(request.SuggestionId.Replace("suggestion_", ""), out var suggestionIndex))
                    {
                        if (suggestionIndex >= 0 && suggestionIndex < aiResponse.SuggestedReplies.Count)
                        {
                            replyContent = aiResponse.SuggestedReplies[suggestionIndex];
                        }
                    }
                    else if (aiResponse.SuggestedReplies.Any())
                    {
                        replyContent = aiResponse.SuggestedReplies.First();
                    }
                }

                // Crear respuesta
                var reply = new EmailReply
                {
                    OriginalEmailId = id,
                    ReplyContent = replyContent,
                    CcRecipients = request.CcRecipients ?? new List<string>(),
                    BccRecipients = request.BccRecipients ?? new List<string>()
                };

                // Enviar respuesta
                var success = await emailService.SendReplyAsync(reply);

                if (!success)
                {
                    return BadRequest(new { error = "Error al enviar la respuesta" });
                }

                // Registrar para aprendizaje (si está habilitado)
                // TODO: Implementar registro para aprendizaje de IA

                return Ok(new
                {
                    success = true,
                    message = "Respuesta enviada exitosamente",
                    replyId = Guid.NewGuid().ToString() // ID de la respuesta enviada
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error enviando respuesta para email {EmailId}", id);
                return StatusCode(500, new { error = ex.Message });
            }
        }

        // Métodos auxiliares para filtros
        private List<EmailMessage> ApplyFilters(
            List<EmailMessage> emails,
            string? category,
            string? priority,
            string? search,
            string? filter)
        {
            var filtered = emails.AsEnumerable();

            // Filtro por categoría (implementar según lógica de negocio)
            if (!string.IsNullOrEmpty(category))
            {
                // filtered = filtered.Where(e => e.Category == category);
            }

            // Filtro por prioridad
            if (!string.IsNullOrEmpty(priority))
            {
                filtered = filtered.Where(e => e.Importance?.ToLower() == priority.ToLower());
            }

            // Búsqueda de texto
            if (!string.IsNullOrEmpty(search))
            {
                var searchLower = search.ToLower();
                filtered = filtered.Where(e =>
                    (e.Subject?.ToLower().Contains(searchLower) ?? false) ||
                    (e.From?.ToLower().Contains(searchLower) ?? false) ||
                    (e.Body?.ToLower().Contains(searchLower) ?? false)
                );
            }

            // Filtro general
            switch (filter?.ToLower())
            {
                case "unread":
                    filtered = filtered.Where(e => !e.IsRead);
                    break;
                case "read":
                    filtered = filtered.Where(e => e.IsRead);
                    break;
                case "important":
                    filtered = filtered.Where(e => e.Importance?.ToLower() == "high");
                    break;
                case "attachments":
                    filtered = filtered.Where(e => e.HasAttachments);
                    break;
            }

            return filtered.ToList();
        }
    }

    // Agregar la clase de request
    public class DeleteEmailRequest
    {
        public string EmailId { get; set; }
    }
}