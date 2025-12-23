using Microsoft.AspNetCore.Mvc;
using EmailAIReplyAssistant.Core.Services;
using EmailAIReplyAssistant.Models;
using EmailAIReplyAssistant.Data;
using Microsoft.EntityFrameworkCore;
using EmailAIReplyAssistant.Data.Models;
using EmailAccountModel = EmailAIReplyAssistant.Models.EmailAccount;
using EmailAccountEntity = EmailAIReplyAssistant.Data.Models.EmailAccount;

namespace EmailAIReplyAssistant.Controllers
{
    [Route("settings")]
    public class SettingsController : Controller
    {
        private readonly IEmailAccountService _emailAccountService;
        private readonly IApiKeyStorageService _apiKeyStorageService;
        private readonly Outlook365AuthServiceWeb _outlookService;
        private readonly GmailAuthService _gmailService;
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<SettingsController> _logger;
        private readonly ITransactionalEmailService _emailService;

        public SettingsController(
            IEmailAccountService emailAccountService,
            IApiKeyStorageService apiKeyStorageService,
            Outlook365AuthServiceWeb outlookService,
            GmailAuthService gmailService,
            ApplicationDbContext dbContext,
            ILogger<SettingsController> logger,
            ITransactionalEmailService emailService)
        {
            _emailAccountService = emailAccountService;
            _apiKeyStorageService = apiKeyStorageService;
            _outlookService = outlookService;
            _gmailService = gmailService;
            _dbContext = dbContext;
            _logger = logger;
            _emailService = emailService;
        }

        [HttpGet("")]
        [HttpGet("index")]
        public IActionResult Index()
        {
            // Verificar autenticación
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth", new { returnUrl = "/settings" });
            }

            return View();
        }

        [HttpGet("api-keys")]
        public async Task<IActionResult> ApiKeys()
        {
            // Verificar autenticación
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth", new { returnUrl = "/settings/api-keys" });
            }

            try
            {
                var userIdInt = int.Parse(userId);
                
                // Obtener todas las API Keys del usuario
                var apiKeys = await _dbContext.ApiKeys
                    .Where(k => k.UserId == userIdInt)
                    .OrderByDescending(k => k.CreatedAt)
                    .ToListAsync();

                // Obtener información del usuario
                var user = await _dbContext.Users.FindAsync(userIdInt);
                
                ViewBag.ApiKeys = apiKeys;
                ViewBag.UserEmail = user?.Email ?? string.Empty;
                ViewBag.UserId = userIdInt;

                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cargando API Keys");
                ViewBag.Error = "Error cargando API Keys";
                return View();
            }
        }

        [HttpGet("email-accounts")]
        public async Task<IActionResult> EmailAccounts()
        {
            // Verificar autenticación
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth", new { returnUrl = "/settings/email-accounts" });
            }

            try
            {
                // Obtener API Key del usuario
                var apiKey = _apiKeyStorageService.GetSavedApiKey(HttpContext);
                if (string.IsNullOrEmpty(apiKey))
                {
                    // Intentar obtener del usuario autenticado
                    var userApiKey = await GetOrCreateUserApiKeyAsync(int.Parse(userId));
                    if (userApiKey != null)
                    {
                        apiKey = userApiKey.Key;
                        _apiKeyStorageService.SaveApiKey(apiKey, HttpContext);
                    }
                }

                // Obtener cuentas de email
                var accounts = await _emailAccountService.GetAccountsAsync();
                
                ViewBag.Accounts = accounts;
                ViewBag.HasApiKey = !string.IsNullOrEmpty(apiKey);
                
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cargando página de configuración de cuentas");
                ViewBag.Error = "Error al cargar las cuentas de email";
                return View();
            }
        }

        [HttpPost("email-accounts/validate")]
        public async Task<IActionResult> ValidateConnection([FromBody] ValidateConnectionRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, error = "Usuario no autenticado" });
                }

                var accounts = await _emailAccountService.GetAccountsAsync();
                var account = accounts.FirstOrDefault(a => a.Id == request.AccountId);

                if (account == null)
                {
                    return Json(new { success = false, error = "Cuenta no encontrada" });
                }

                // Validar conexión según el proveedor
                bool isValid = false;
                string errorMessage = "";

                if (account.Provider == "Outlook365")
                {
                    isValid = await ValidateOutlookConnectionAsync(account);
                }
                else if (account.Provider == "Gmail")
                {
                    isValid = await ValidateGmailConnectionAsync(account);
                }

                if (isValid)
                {
                    // Actualizar última vez usado
                    await UpdateAccountLastUsedAsync(account.Id);
                }

                return Json(new { 
                    success = isValid, 
                    error = isValid ? null : errorMessage,
                    message = isValid ? "Conexión válida" : "Error de conexión"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validando conexión");
                return Json(new { success = false, error = "Error al validar conexión" });
            }
        }

        [HttpPost("email-accounts/{accountId}/sync")]
        public async Task<IActionResult> StartSync(string accountId)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, error = "Usuario no autenticado" });
                }

                var accounts = await _emailAccountService.GetAccountsAsync();
                var account = accounts.FirstOrDefault(a => a.Id == accountId);

                if (account == null)
                {
                    return Json(new { success = false, error = "Cuenta no encontrada" });
                }

                // Iniciar sincronización inicial
                var syncResult = await StartInitialSyncAsync(account);

                return Json(new { 
                    success = syncResult.Success, 
                    message = syncResult.Message,
                    emailsSynced = syncResult.EmailsSynced
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error iniciando sincronización");
                return Json(new { success = false, error = "Error al iniciar sincronización" });
            }
        }

        [HttpDelete("email-accounts/{accountId}")]
        public async Task<IActionResult> DeleteAccount(string accountId)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, error = "Usuario no autenticado" });
                }

                var result = await _emailAccountService.DeleteAccountAsync(accountId);
                
                return Json(new { 
                    success = result, 
                    message = result ? "Cuenta eliminada exitosamente" : "Error al eliminar cuenta"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando cuenta");
                return Json(new { success = false, error = "Error al eliminar cuenta" });
            }
        }

        [HttpPost("api-keys/activate-free")]
        public async Task<IActionResult> ActivateFreePlan()
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return Json(new { success = false, error = "Usuario no autenticado" });
            }

            try
            {
                var userIdInt = int.Parse(userId);
                var user = await _dbContext.Users.FindAsync(userIdInt);
                
                if (user == null)
                {
                    return Json(new { success = false, error = "Usuario no encontrado" });
                }

                // Verificar si ya tiene una key Free activa
                var existingFreeKey = await _dbContext.ApiKeys
                    .FirstOrDefaultAsync(k => k.UserId == userIdInt && k.KeyType == "free" && k.IsActive);

                if (existingFreeKey != null)
                {
                    return Json(new { success = false, error = "Ya tienes un plan Free activo" });
                }

                // Generar nueva key Free
                var apiKeyService = HttpContext.RequestServices.GetRequiredService<ApiKeyService>();
                var newKey = await apiKeyService.GenerateApiKeyAsync(
                    user.Email,
                    "free",
                    credits: 500, // 500 requests/mes
                    expirationDays: 365,
                    activateImmediately: true
                );

                // Asociar con el usuario
                var keyEntity = await _dbContext.ApiKeys
                    .FirstOrDefaultAsync(k => k.Key == newKey);
                
                if (keyEntity != null)
                {
                    keyEntity.UserId = userIdInt;
                    await _dbContext.SaveChangesAsync();
                    _logger.LogInformation("Plan Free activado para usuario {UserId}: {ApiKey}", userIdInt, newKey);
                    
                    // Enviar email de confirmación
                    try
                    {
                        await _emailService.SendApiKeyActivationEmailAsync(
                            user.Email,
                            newKey,
                            "free",
                            500,
                            user.Name
                        );
                        _logger.LogInformation("📧 Email de activación enviado a {Email}", user.Email);
                    }
                    catch (Exception emailEx)
                    {
                        _logger.LogError(emailEx, "Error enviando email de activación a {Email}", user.Email);
                        // No fallar la activación si el email falla
                    }
                }

                return Json(new { 
                    success = true, 
                    message = "Plan Free activado exitosamente",
                    apiKey = newKey
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error activando plan Free");
                return Json(new { success = false, error = "Error activando plan Free: " + ex.Message });
            }
        }

        [HttpPost("api-keys/request-invoice")]
        public async Task<IActionResult> RequestInvoice([FromBody] InvoiceRequest request)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return Json(new { success = false, error = "Usuario no autenticado" });
            }

            try
            {
                var userIdInt = int.Parse(userId);
                var user = await _dbContext.Users.FindAsync(userIdInt);
                
                if (user == null)
                {
                    return Json(new { success = false, error = "Usuario no encontrado" });
                }

                // Aquí deberías crear un registro de invoice pendiente
                // Por ahora, solo logueamos la solicitud
                _logger.LogInformation("Solicitud de Invoice para usuario {UserId}, Plan: {Plan}, Empresa: {Company}", 
                    userIdInt, request.Plan, request.Company);

                // TODO: Crear registro de invoice en la base de datos
                // TODO: Enviar email al equipo de ventas

                return Json(new { 
                    success = true, 
                    message = "Solicitud de invoice enviada. Nuestro equipo se pondrá en contacto contigo pronto."
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error procesando solicitud de invoice");
                return Json(new { success = false, error = "Error procesando solicitud: " + ex.Message });
            }
        }

        private async Task<EmailAIReplyAssistant.Data.Models.ApiKey?> GetOrCreateUserApiKeyAsync(int userId)
        {
            var apiKey = await _dbContext.ApiKeys
                .FirstOrDefaultAsync(k => k.UserId == userId && k.IsActive);

            if (apiKey == null)
            {
                // Crear nueva API Key para el usuario
                var apiKeyService = HttpContext.RequestServices.GetRequiredService<ApiKeyService>();
                var user = await _dbContext.Users.FindAsync(userId);
                
                if (user != null)
                {
                    var newKey = await apiKeyService.GenerateApiKeyAsync(
                        user.Email,
                        "standard",
                        credits: 1000,
                        expirationDays: 365
                    );

                    // Asociar con el usuario
                    var keyEntity = await _dbContext.ApiKeys
                        .FirstOrDefaultAsync(k => k.Key == newKey);
                    
                    if (keyEntity != null)
                    {
                        keyEntity.UserId = userId;
                        await _dbContext.SaveChangesAsync();
                        return keyEntity;
                    }
                }
            }

            return apiKey;
        }

        private async Task<bool> ValidateOutlookConnectionAsync(EmailAccountModel account)
        {
            try
            {
                // Verificar y refrescar token si es necesario
                if (account.TokenExpiresAt.HasValue && account.TokenExpiresAt.Value <= DateTime.UtcNow.AddMinutes(5))
                {
                    account = await RefreshOutlookTokenAsync(account);
                }

                if (string.IsNullOrEmpty(account.AccessToken))
                {
                    return false;
                }

                // Intentar obtener información del usuario para validar conexión
                _outlookService.SaveTokenToSession(account.AccessToken, 3600);
                var userEmail = await _outlookService.GetUserEmailFromTokenAsync(account.AccessToken);
                
                return !string.IsNullOrEmpty(userEmail) && userEmail == account.Email;
            }
            catch
            {
                return false;
            }
        }

        private async Task<bool> ValidateGmailConnectionAsync(EmailAccountModel account)
        {
            try
            {
                // Verificar y refrescar token si es necesario
                if (account.TokenExpiresAt.HasValue && account.TokenExpiresAt.Value <= DateTime.UtcNow.AddMinutes(5))
                {
                    account = await RefreshGmailTokenAsync(account);
                }

                if (string.IsNullOrEmpty(account.AccessToken))
                {
                    return false;
                }

                // Intentar obtener información del usuario para validar conexión
                _gmailService.SaveTokenToSession(account.AccessToken, 3600);
                var userEmail = await _gmailService.GetUserEmailFromTokenAsync(account.AccessToken);
                
                return !string.IsNullOrEmpty(userEmail) && userEmail == account.Email;
            }
            catch
            {
                return false;
            }
        }

        private async Task<EmailAccountModel> RefreshOutlookTokenAsync(EmailAccountModel account)
        {
            try
            {
                if (string.IsNullOrEmpty(account.RefreshToken))
                {
                    return account;
                }

                var newToken = await _outlookService.RefreshTokenAsync(account.RefreshToken);
                if (!string.IsNullOrEmpty(newToken))
                {
                    account.AccessToken = newToken;
                    account.TokenExpiresAt = DateTime.UtcNow.AddHours(1);
                    account.LastUsedAt = DateTime.UtcNow;
                    
                    await _emailAccountService.UpdateAccountAsync(account);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error refrescando token de Outlook");
            }

            return account;
        }

        private async Task<EmailAccountModel> RefreshGmailTokenAsync(EmailAccountModel account)
        {
            try
            {
                if (string.IsNullOrEmpty(account.RefreshToken))
                {
                    return account;
                }

                var newToken = await _gmailService.RefreshTokenAsync(account.RefreshToken);
                if (!string.IsNullOrEmpty(newToken))
                {
                    account.AccessToken = newToken;
                    account.TokenExpiresAt = DateTime.UtcNow.AddHours(1);
                    account.LastUsedAt = DateTime.UtcNow;
                    
                    await _emailAccountService.UpdateAccountAsync(account);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error refrescando token de Gmail");
            }

            return account;
        }

        private async Task UpdateAccountLastUsedAsync(string accountId)
        {
            try
            {
                var account = await _emailAccountService.GetAccountAsync(accountId);
                if (account != null)
                {
                    account.LastUsedAt = DateTime.UtcNow;
                    await _emailAccountService.UpdateAccountAsync(account);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando última vez usado");
            }
        }

        private async Task<(bool Success, string Message, int EmailsSynced)> StartInitialSyncAsync(EmailAccountModel account)
        {
            try
            {
                // Obtener servicio de email según proveedor
                IEmailService? emailService = null;
                
                if (account.Provider == "Outlook365")
                {
                    if (account.TokenExpiresAt.HasValue && account.TokenExpiresAt.Value <= DateTime.UtcNow.AddMinutes(5))
                    {
                        account = await RefreshOutlookTokenAsync(account);
                    }
                    _outlookService.SaveTokenToSession(account.AccessToken, 3600);
                    emailService = _outlookService;
                }
                else if (account.Provider == "Gmail")
                {
                    if (account.TokenExpiresAt.HasValue && account.TokenExpiresAt.Value <= DateTime.UtcNow.AddMinutes(5))
                    {
                        account = await RefreshGmailTokenAsync(account);
                    }
                    _gmailService.SaveTokenToSession(account.AccessToken, 3600);
                    emailService = _gmailService;
                }

                if (emailService == null)
                {
                    return (false, "Proveedor no válido", 0);
                }

                // Sincronizar primeros 50 emails
                var emails = await emailService.GetInboxEmailsAsync(50);
                
                // Actualizar última vez usado
                account.LastUsedAt = DateTime.UtcNow;
                await _emailAccountService.UpdateAccountAsync(account);

                return (true, $"Sincronización completada. {emails.Count} emails obtenidos.", emails.Count);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en sincronización inicial");
                return (false, $"Error en sincronización: {ex.Message}", 0);
            }
        }
    }

    public class InvoiceRequest
    {
        public string Plan { get; set; } = string.Empty;
        public string Company { get; set; } = string.Empty;
        public string ContactName { get; set; } = string.Empty;
        public string ContactEmail { get; set; } = string.Empty;
        public string? Notes { get; set; }
    }

    public class ValidateConnectionRequest
    {
        public string AccountId { get; set; } = string.Empty;
    }
}

