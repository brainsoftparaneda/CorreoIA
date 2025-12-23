using Microsoft.AspNetCore.Mvc;
using System.Web;
using EmailAIReplyAssistant.Core.Services;
using EmailAIReplyAssistant.Models;
using EmailAIReplyAssistant.Models.Requests;
using System.Security.Cryptography;
using System.Text;
using EmailAIReplyAssistant.Data.Models;
using Microsoft.EntityFrameworkCore;
using EmailAIReplyAssistant.Data;

namespace EmailAIReplyAssistant.Controllers
{
    [Route("auth")]
    public class AuthController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<AuthController> _logger;
        private readonly Outlook365AuthServiceWeb _outlookService;
        private readonly GmailAuthService _gmailService;
        private readonly EmailProviderService _providerService;
        private readonly IEmailAccountService _accountService;
        private readonly IApiKeyStorageService _apiKeyStorageService;
        private readonly IAuthService _authService;
        private readonly ApplicationDbContext _dbContext;

        public AuthController(
            IConfiguration configuration, 
            ILogger<AuthController> logger,
            Outlook365AuthServiceWeb outlookService,
            GmailAuthService gmailService,
            EmailProviderService providerService,
            IEmailAccountService accountService,
            IApiKeyStorageService apiKeyStorageService,
            IAuthService authService,
            ApplicationDbContext dbContext)
        {
            _configuration = configuration;
            _logger = logger;
            _outlookService = outlookService;
            _gmailService = gmailService;
            _providerService = providerService;
            _accountService = accountService;
            _apiKeyStorageService = apiKeyStorageService;
            _authService = authService;
            _dbContext = dbContext;
        }

        // ========== REGISTRO E INICIO DE SESIÓN TRADICIONAL ==========

        [HttpGet("register")]
        public IActionResult Register()
        {
            // Si ya está autenticado, redirigir al dashboard
            if (IsUserAuthenticated())
            {
                return RedirectToAction("Dashboard", "Home");
            }
            return View();
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register(RegisterRequest request)
        {
            if (!ModelState.IsValid)
            {
                return View(request);
            }

            var (success, errorMessage, userId) = await _authService.RegisterAsync(request);

            if (!success)
            {
                ViewBag.Error = errorMessage;
                return View(request);
            }

            ViewBag.Success = "Registro exitoso. Por favor, verifica tu email antes de iniciar sesión.";
            return View();
        }

        [HttpGet("login")]
        public IActionResult Login(string returnUrl = null)
        {
            // Si ya está autenticado, redirigir al dashboard
            if (IsUserAuthenticated())
            {
                return RedirectToAction("Dashboard", "Home");
            }

            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        [HttpGet("login/gmail")]
        public IActionResult LoginWithGmail(string returnUrl = null)
        {
            // Si ya está autenticado, redirigir al dashboard
            if (IsUserAuthenticated())
            {
                return RedirectToAction("Dashboard", "Home");
            }

            try
            {
                // Generar PKCE para seguridad
                var codeVerifier = GenerateCodeVerifier();
                var codeChallenge = GenerateCodeChallenge(codeVerifier);
                
                // Guardar verifier en sesión
                HttpContext.Session.SetString("PKCE_Verifier_Gmail", codeVerifier);
                
                // Construir state con información de que es un login
                var stateData = new
                {
                    action = "login", // Indicar que es un login, no conexión de email
                    returnUrl = returnUrl ?? "/home/dashboard"
                };
                var stateJson = System.Text.Json.JsonSerializer.Serialize(stateData);
                var stateBase64 = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(stateJson));
                
                // Guardar returnUrl en sesión también por si acaso
                if (!string.IsNullOrEmpty(returnUrl))
                {
                    HttpContext.Session.SetString("ReturnUrl", returnUrl);
                }
                
                var redirectUri = $"{Request.Scheme}://{Request.Host}/auth/gmail/callback";
                var loginUrl = _gmailService.GetLoginUrl(redirectUri, stateBase64, codeChallenge);
                
                _logger.LogInformation("Iniciando login con Gmail, redirigiendo a: {LoginUrl}", loginUrl);
                
                return Redirect(loginUrl);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error iniciando login con Gmail");
                ViewBag.Error = "Error al iniciar sesión con Gmail. Por favor, intenta nuevamente.";
                ViewBag.ReturnUrl = returnUrl;
                return View("Login");
            }
        }

        [HttpGet("login/outlook365")]
        public IActionResult LoginWithOutlook365(string returnUrl = null)
        {
            // Si ya está autenticado, redirigir al dashboard
            if (IsUserAuthenticated())
            {
                return RedirectToAction("Dashboard", "Home");
            }

            try
            {
                // Generar PKCE para seguridad
                var codeVerifier = GenerateCodeVerifier();
                var codeChallenge = GenerateCodeChallenge(codeVerifier);
                
                // Guardar verifier en sesión
                HttpContext.Session.SetString("PKCE_Verifier_Outlook", codeVerifier);
                
                // Construir state con información de que es un login
                var stateData = new
                {
                    action = "login", // Indicar que es un login, no conexión de email
                    returnUrl = returnUrl ?? "/home/dashboard"
                };
                var stateJson = System.Text.Json.JsonSerializer.Serialize(stateData);
                var stateBase64 = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(stateJson));
                
                // Guardar returnUrl en sesión también por si acaso
                if (!string.IsNullOrEmpty(returnUrl))
                {
                    HttpContext.Session.SetString("ReturnUrl", returnUrl);
                }
                
                var redirectUri = $"{Request.Scheme}://{Request.Host}/auth/callback";
                var loginUrl = _outlookService.GetLoginUrl(redirectUri, stateBase64, codeChallenge);
                
                _logger.LogInformation("Iniciando login con Outlook 365, redirigiendo a: {LoginUrl}", loginUrl);
                
                return Redirect(loginUrl);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error iniciando login con Outlook 365");
                ViewBag.Error = "Error al iniciar sesión con Outlook 365. Por favor, intenta nuevamente.";
                ViewBag.ReturnUrl = returnUrl;
                return View("Login");
            }
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login(LoginRequest request, string? returnUrl = null)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.ReturnUrl = returnUrl;
                return View(request);
            }

            var (success, errorMessage, userId) = await _authService.LoginAsync(request);

            if (!success || !userId.HasValue)
            {
                ViewBag.Error = errorMessage;
                ViewBag.ReturnUrl = returnUrl;
                return View(request);
            }

            // Verificar si el email está verificado
            var isEmailVerified = await _authService.IsEmailVerifiedAsync(userId.Value);
            if (!isEmailVerified)
            {
                ViewBag.Warning = "Tu email no ha sido verificado. Por favor, verifica tu email antes de continuar.";
                ViewBag.Email = request.Email;
                ViewBag.ReturnUrl = returnUrl;
                return View(request);
            }

            // Guardar información del usuario en sesión
            var user = await _dbContext.Users.FindAsync(userId.Value);
            if (user != null)
            {
                HttpContext.Session.SetString("UserId", user.Id.ToString());
                HttpContext.Session.SetString("UserEmail", user.Email);
                HttpContext.Session.SetString("UserName", user.Name ?? user.Email);
                HttpContext.Session.SetString("IsAuthenticated", "true");
                HttpContext.Session.SetString("UserPlanType", user.PlanType ?? "free");

                if (request.RememberMe)
                {
                    // Configurar cookie persistente
                    var options = new CookieOptions
                    {
                        Expires = DateTimeOffset.UtcNow.AddDays(30),
                        HttpOnly = true,
                        Secure = true,
                        SameSite = SameSiteMode.Lax
                    };
                    Response.Cookies.Append("RememberMe", user.Id.ToString(), options);
                }
            }

            _logger.LogInformation("Usuario autenticado: {Email}, ID: {UserId}", request.Email, userId);

            // Cargar todas las API Keys activas del usuario y guardar la principal en sesión
            var userApiKeys = await _dbContext.ApiKeys
                .Where(ak => ak.UserId == userId.Value && ak.IsActive)
                .OrderByDescending(ak => ak.CreatedAt) // La más reciente primero
                .ToListAsync();

            if (userApiKeys.Any())
            {
                // Guardar la API Key principal (la más reciente) en sesión
                var primaryApiKey = userApiKeys.First();
                _apiKeyStorageService.SaveApiKey(primaryApiKey.Key, HttpContext);
                HttpContext.Session.SetString("PrimaryApiKey", primaryApiKey.Key);
                HttpContext.Session.SetString("PrimaryApiKeyId", primaryApiKey.Id.ToString());
                
                _logger.LogInformation("API Key principal cargada en sesión para usuario {UserId}: {ApiKey} (Tipo: {KeyType}, Créditos: {CreditsUsed}/{CreditsTotal})", 
                    userId.Value, 
                    primaryApiKey.Key.Substring(0, Math.Min(15, primaryApiKey.Key.Length)) + "...",
                    primaryApiKey.KeyType,
                    primaryApiKey.CreditsUsed,
                    primaryApiKey.CreditsTotal);

                // Guardar información de todas las API Keys en sesión (para referencia)
                var apiKeysInfo = userApiKeys.Select(ak => new
                {
                    id = ak.Id,
                    key = ak.Key,
                    keyType = ak.KeyType,
                    creditsUsed = ak.CreditsUsed,
                    creditsTotal = ak.CreditsTotal,
                    expirationDate = ak.ExpirationDate,
                    isActive = ak.IsActive
                }).ToList();
                
                HttpContext.Session.SetString("UserApiKeysCount", userApiKeys.Count.ToString());
            }
            else
            {
                _logger.LogInformation("Usuario {UserId} no tiene API Keys activas", userId.Value);
            }

            // Verificar si es el primer login (no tiene cuentas de email conectadas a través de ApiKey)
            // Primero obtener el ApiKey del usuario
            var userApiKey = userApiKeys.FirstOrDefault();
            
            var hasEmailAccount = false;
            if (userApiKey != null)
            {
                // Luego verificar si tiene cuentas de email asociadas
                hasEmailAccount = await _dbContext.EmailAccounts
                    .AnyAsync(ea => ea.ApiKeyId == userApiKey.Id);
            }

            if (!hasEmailAccount)
            {
                // Redirigir a onboarding
                return RedirectToAction("Step1", "Onboarding");
            }

            // Redirigir al dashboard o a la URL de retorno
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction("Dashboard", "Home");
        }

        [HttpGet("verify-email")]
        public async Task<IActionResult> VerifyEmail(string token)
        {
            if (string.IsNullOrEmpty(token))
            {
                ViewBag.Error = "Token de verificación inválido";
                return View();
            }

            // Buscar el usuario antes de verificar (el token se elimina después de verificar)
            var userBeforeVerify = await _dbContext.Users
                .FirstOrDefaultAsync(u => u.EmailVerificationToken == token);
            
            var success = await _authService.VerifyEmailAsync(token);
            
            if (success && userBeforeVerify != null)
            {
                // Iniciar sesión automáticamente
                HttpContext.Session.SetString("UserId", userBeforeVerify.Id.ToString());
                HttpContext.Session.SetString("UserEmail", userBeforeVerify.Email);
                HttpContext.Session.SetString("UserName", userBeforeVerify.Name ?? userBeforeVerify.Email);
                HttpContext.Session.SetString("IsAuthenticated", "true");
                HttpContext.Session.SetString("UserPlanType", userBeforeVerify.PlanType ?? "free");
                
                // Verificar si es el primer login (no tiene cuentas de email conectadas a través de ApiKey)
                // Primero obtener el ApiKey del usuario
                var userApiKey = await _dbContext.ApiKeys
                    .FirstOrDefaultAsync(ak => ak.UserId == userBeforeVerify.Id);
                
                var hasEmailAccount = false;
                if (userApiKey != null)
                {
                    // Luego verificar si tiene cuentas de email asociadas
                    hasEmailAccount = await _dbContext.EmailAccounts
                        .AnyAsync(ea => ea.ApiKeyId == userApiKey.Id);
                }
                
                if (!hasEmailAccount)
                {
                    // Redirigir a onboarding
                    return RedirectToAction("Step1", "Onboarding");
                }
                
                // Si ya tiene cuenta, redirigir al dashboard
                return RedirectToAction("Dashboard", "Home");
            }

            if (success)
            {
                ViewBag.Success = "Email verificado exitosamente. Ya puedes iniciar sesión.";
            }
            else
            {
                ViewBag.Error = "Token de verificación inválido o expirado.";
            }

            return View();
        }

        [HttpGet("forgot-password")]
        public IActionResult ForgotPassword()
        {
            return View();
        }

        [HttpPost("forgot-password")]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request)
        {
            if (!ModelState.IsValid)
            {
                return View(request);
            }

            var success = await _authService.ForgotPasswordAsync(request.Email);

            // Por seguridad, siempre mostrar el mismo mensaje
            ViewBag.Success = "Si el email existe en nuestro sistema, recibirás un enlace para restablecer tu contraseña.";
            return View();
        }

        [HttpGet("reset-password")]
        public IActionResult ResetPassword(string token)
        {
            if (string.IsNullOrEmpty(token))
            {
                ViewBag.Error = "Token de recuperación inválido";
                return View();
            }

            ViewBag.Token = token;
            var model = new ResetPasswordRequest { Token = token };
            return View(model);
        }

        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword(ResetPasswordRequest request)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.Token = request.Token;
                return View(request);
            }

            var (success, errorMessage) = await _authService.ResetPasswordAsync(request.Token, request.NewPassword);

            if (!success)
            {
                ViewBag.Error = errorMessage;
                ViewBag.Token = request.Token;
                return View(request);
            }

            ViewBag.Success = "Contraseña restablecida exitosamente. Ya puedes iniciar sesión.";
            return RedirectToAction("Login");
        }

        [HttpPost("resend-verification")]
        public async Task<IActionResult> ResendVerification(string email)
        {
            if (string.IsNullOrEmpty(email))
            {
                return Json(new { success = false, message = "Email requerido" });
            }

            var success = await _authService.ResendVerificationEmailAsync(email);

            if (success)
            {
                return Json(new { success = true, message = "Email de verificación reenviado" });
            }
            else
            {
                return Json(new { success = false, message = "No se pudo reenviar el email. Verifica que el email sea correcto y que no esté ya verificado." });
            }
        }

        private bool IsUserAuthenticated()
        {
            return HttpContext.Session.GetString("IsAuthenticated") == "true" &&
                   !string.IsNullOrEmpty(HttpContext.Session.GetString("UserId"));
        }

        /// <summary>
        /// Carga automáticamente la API Key principal del usuario autenticado si no está en sesión
        /// </summary>
        private async Task LoadUserApiKeyIfNeededAsync()
        {
            // Solo cargar si el usuario está autenticado
            if (!IsUserAuthenticated())
            {
                return;
            }

            // Verificar si ya hay una API Key en sesión
            var existingApiKey = _apiKeyStorageService.GetSavedApiKey(HttpContext);
            if (!string.IsNullOrEmpty(existingApiKey))
            {
                return; // Ya hay una API Key en sesión
            }

            // Obtener el UserId de la sesión
            var userIdString = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userIdString) || !int.TryParse(userIdString, out var userId))
            {
                return;
            }

            // Cargar la API Key principal del usuario
            var primaryApiKey = await _dbContext.ApiKeys
                .Where(ak => ak.UserId == userId && ak.IsActive)
                .OrderByDescending(ak => ak.CreatedAt)
                .FirstOrDefaultAsync();

            if (primaryApiKey != null)
            {
                _apiKeyStorageService.SaveApiKey(primaryApiKey.Key, HttpContext);
                HttpContext.Session.SetString("PrimaryApiKey", primaryApiKey.Key);
                HttpContext.Session.SetString("PrimaryApiKeyId", primaryApiKey.Id.ToString());
                
                _logger.LogInformation("API Key principal cargada automáticamente para usuario {UserId} (no estaba en sesión)", userId);
            }
        }

        // Helper PKCE
        private static string GenerateCodeVerifier(int length = 64)
        {
            var bytes = RandomNumberGenerator.GetBytes(length);
            return Base64UrlEncode(bytes);
        }

        private static string GenerateCodeChallenge(string codeVerifier)
        {
            using var sha256 = SHA256.Create();
            var hash = sha256.ComputeHash(Encoding.ASCII.GetBytes(codeVerifier));
            return Base64UrlEncode(hash);
        }

        private static string Base64UrlEncode(byte[] input)
        {
            return Convert.ToBase64String(input)
                .Replace("+", "-")
                .Replace("/", "_")
                .Replace("=", string.Empty);
        }


        [HttpGet("callback")]
        public async Task<IActionResult> Callback([FromQuery] string code, [FromQuery] string state, [FromQuery] string error)
        {
            try
            {
                // Decodificar el state si contiene información adicional (provider, returnUrl, action)
                string provider = null;
                string returnUrlFromState = null;
                string action = null; // "login" o "connect" (conexión de email)
                
                if (!string.IsNullOrEmpty(state))
                {
                    try
                    {
                        var decodedState = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(state));
                        var stateData = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(decodedState);
                        
                        if (stateData.TryGetProperty("provider", out var providerElement))
                        {
                            provider = providerElement.GetString();
                        }
                        
                        if (stateData.TryGetProperty("returnUrl", out var returnUrlElement))
                        {
                            returnUrlFromState = returnUrlElement.GetString();
                        }
                        
                        if (stateData.TryGetProperty("action", out var actionElement))
                        {
                            action = actionElement.GetString();
                        }
                        
                        _logger.LogInformation("State decodificado - Provider: {Provider}, ReturnUrl: {ReturnUrl}, Action: {Action}", provider, returnUrlFromState, action);
                    }
                    catch (Exception)
                    {
                        // Si no se puede decodificar, el state es un valor simple (comportamiento anterior)
                        _logger.LogDebug("State no es JSON codificado, usando como valor simple: {State}", state);
                        returnUrlFromState = state;
                    }
                }
                
                if (!string.IsNullOrEmpty(error))
                {
                    _logger.LogError($"Error en callback: {error}");
                    
                    // Si hay returnUrl en el state, redirigir ahí con el error
                    if (!string.IsNullOrEmpty(returnUrlFromState))
                    {
                        return Redirect($"{returnUrlFromState}?error={Uri.EscapeDataString(error)}");
                    }
                    
                    return RedirectToAction("Index", "Home", new { error = error });
                }

                if (string.IsNullOrEmpty(code))
                {
                    // Si no hay código pero ya hay autenticación, redirigir al inbox
                    if (_outlookService.IsUserAuthenticated())
                    {
                        var redirectUrl = string.IsNullOrEmpty(state) 
                            ? (HttpContext.Session.GetString("ReturnUrl") ?? "/email/inbox")
                            : state;
                        HttpContext.Session.Remove("ReturnUrl");
                        return Redirect(redirectUrl);
                    }
                    return RedirectToAction("Index", "Home", new { error = "Código no recibido" });
                }

                // Protección contra procesamiento duplicado del mismo código
                var processedCodeKey = $"ProcessedCode_{code}";
                if (HttpContext.Session.GetString(processedCodeKey) == "true")
                {
                    _logger.LogWarning("Código de autorización ya fue procesado: {Code}", code.Substring(0, Math.Min(10, code.Length)) + "...");
                    // Si ya está autenticado, redirigir al inbox
                    if (_outlookService.IsUserAuthenticated())
                    {
                        _logger.LogInformation("Usuario ya autenticado con código procesado, redirigiendo");
                        var redirectUrl = string.IsNullOrEmpty(state) 
                            ? (HttpContext.Session.GetString("ReturnUrl") ?? "/email/inbox")
                            : state;
                        HttpContext.Session.Remove("ReturnUrl");
                        return Redirect(redirectUrl);
                    }
                    return RedirectToAction("Index", "Home", new { error = "Código de autorización ya fue procesado. Por favor, intenta autenticarte nuevamente." });
                }

                // Usar Outlook 365
                var redirectUri = $"{Request.Scheme}://{Request.Host}/auth/callback";
                _logger.LogInformation("Iniciando intercambio de código por token");
                _logger.LogDebug("RedirectUri: {RedirectUri}, Code length: {CodeLength}", 
                    redirectUri, code?.Length ?? 0);
                
                string token = null;
                var codeVerifier = HttpContext.Session.GetString("PKCE_Verifier_Outlook");
                
                try
                {
                    _logger.LogInformation("Llamando a ExchangeCodeForTokenAsync");
                    token = await _outlookService.ExchangeCodeForTokenAsync(code, redirectUri, codeVerifier);
                    _logger.LogInformation("Token obtenido exitosamente - Length: {TokenLength}", token?.Length ?? 0);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error al intercambiar código por token: {Message}, StackTrace: {StackTrace}", 
                        ex.Message, ex.StackTrace);
                    
                    // Si el error es "invalid_grant" (código ya usado), verificar si hay refresh token
                    if (ex.Message.Contains("invalid_grant") || ex.Message.Contains("already redeemed"))
                    {
                        _logger.LogWarning("Código de autorización ya fue canjeado. Intentando usar refresh token si está disponible.");
                        
                        var refreshToken = HttpContext.Session.GetString("OutlookRefreshToken");
                        if (!string.IsNullOrEmpty(refreshToken))
                        {
                            try
                            {
                                // Intentar refrescar el token
                                token = await _outlookService.RefreshTokenAsync(refreshToken);
                                _logger.LogInformation("Token refrescado exitosamente usando refresh token");
                            }
                            catch (Exception refreshEx)
                            {
                                _logger.LogError(refreshEx, "Error al refrescar token: {Error}", refreshEx.Message);
                                return RedirectToAction("Index", "Home", new { error = "La sesión expiró. Por favor, autentícate nuevamente." });
                            }
                        }
                        else
                        {
                            _logger.LogWarning("No hay refresh token disponible. El usuario debe autenticarse nuevamente.");
                            return RedirectToAction("Index", "Home", new { error = "La sesión expiró. Por favor, autentícate nuevamente." });
                        }
                    }
                    else if (ex.Message.Contains("redirect_uri") || ex.Message.Contains("redirect"))
                    {
                        _logger.LogError("Error de redirect_uri. Verificar que coincida con el registrado en Azure AD. RedirectUri usado: {RedirectUri}", redirectUri);
                        return RedirectToAction("Index", "Home", new { error = "Error de configuración de autenticación. El redirect_uri no coincide." });
                    }
                    else
                    {
                        // Otro tipo de error, relanzar para que se capture en el catch general
                        _logger.LogError("Error no manejado en exchange code, relanzando: {Message}", ex.Message);
                        throw;
                    }
                }
                
                if (string.IsNullOrEmpty(token))
                {
                    return RedirectToAction("Index", "Home", new { error = "No se pudo obtener token" });
                }

                // Limpiar verifier usado
                if (!string.IsNullOrEmpty(codeVerifier))
                {
                    HttpContext.Session.Remove("PKCE_Verifier_Outlook");
                }

                // Marcar el código como procesado
                HttpContext.Session.SetString(processedCodeKey, "true");
                _logger.LogInformation("Token obtenido exitosamente, procesando autenticación...");

                // Cambiar el proveedor a Outlook 365 antes de obtener el email
                _providerService.SetSelectedProvider(EmailProvider.Outlook365);
                _logger.LogInformation("Proveedor cambiado a Outlook 365");

                // Asegurar que la API Key esté en sesión ANTES de guardar la cuenta
                var apiKey = _apiKeyStorageService.GetSavedApiKey(HttpContext);
                if (string.IsNullOrEmpty(apiKey))
                {
                    // Intentar obtener del device token (UserSession)
                    var userSessionService = HttpContext.RequestServices.GetRequiredService<IUserSessionService>();
                    var deviceToken = HttpContext.Request.Cookies["device_token"] ?? 
                                     HttpContext.Request.Headers["X-Device-Token"].ToString();
                    
                    if (!string.IsNullOrEmpty(deviceToken))
                    {
                        var sessionApiKey = await userSessionService.ValidateDeviceTokenAsync(deviceToken);
                        if (!string.IsNullOrEmpty(sessionApiKey))
                        {
                            apiKey = sessionApiKey;
                            _apiKeyStorageService.SaveApiKey(apiKey, HttpContext);
                            _logger.LogInformation("API Key obtenida de UserSession y guardada en sesión antes de guardar cuenta");
                        }
                    }
                    
                    // Si aún no hay API Key, generar una demo
                    if (string.IsNullOrEmpty(apiKey))
                    {
                        try
                        {
                            var apiKeyService = HttpContext.RequestServices.GetRequiredService<ApiKeyService>();
                            apiKey = await apiKeyService.GenerateDemoKeyAsync();
                            _apiKeyStorageService.SaveApiKey(apiKey, HttpContext);
                            _logger.LogInformation("API Key demo generada y guardada en sesión antes de guardar cuenta: {ApiKey}", apiKey?.Substring(0, Math.Min(10, apiKey?.Length ?? 0)) + "...");
                        }
                        catch (Exception keyEx)
                        {
                            _logger.LogError(keyEx, "Error generando API Key demo antes de guardar cuenta");
                        }
                    }
                }
                else
                {
                    _logger.LogInformation("API Key ya disponible en sesión: {ApiKey}", apiKey.Substring(0, Math.Min(10, apiKey.Length)) + "...");
                }

                // Actualizar el token en sesión para que el servicio lo use
                var tokenExpiryString = HttpContext.Session.GetString("TokenExpiry");
                int expiresInSeconds = 3600;
                if (!string.IsNullOrEmpty(tokenExpiryString) && DateTime.TryParse(tokenExpiryString, out var expiryTime))
                {
                    var timeUntilExpiry = expiryTime.ToUniversalTime() - DateTime.UtcNow;
                    expiresInSeconds = (int)Math.Max(timeUntilExpiry.TotalSeconds, 300);
                }
                _outlookService.SaveTokenToSession(token, expiresInSeconds);
                _logger.LogInformation("Token guardado en sesión con expiración de {ExpiresInSeconds} segundos", expiresInSeconds);

                // Obtener información completa del usuario desde Outlook 365
                var (userEmail, userName, userPicture) = await _outlookService.GetUserInfoFromTokenAsync(token);
                
                if (!string.IsNullOrEmpty(userEmail))
                {
                    HttpContext.Session.SetString("UserEmail", userEmail);
                    HttpContext.Session.SetString("OutlookUserEmail", userEmail);
                    if (!string.IsNullOrEmpty(userName))
                    {
                        HttpContext.Session.SetString("UserName", userName);
                    }
                    _logger.LogInformation("Información del usuario obtenida - Email: {UserEmail}, Name: {UserName}", userEmail, userName);
                    
                    // Si action == "login", crear o actualizar usuario en la BD
                    if (action == "login")
                    {
                        try
                        {
                            // Buscar usuario existente por email
                            var existingUser = await _dbContext.Users
                                .FirstOrDefaultAsync(u => u.Email.ToLower() == userEmail.ToLower());
                            
                            int userId;
                            if (existingUser != null)
                            {
                                // Actualizar usuario existente
                                existingUser.Name = userName ?? existingUser.Name;
                                existingUser.LastLoginAt = DateTime.UtcNow;
                                existingUser.UpdatedAt = DateTime.UtcNow;
                                existingUser.IsEmailVerified = true; // Outlook 365 ya verifica el email
                                await _dbContext.SaveChangesAsync();
                                userId = existingUser.Id;
                                _logger.LogInformation("Usuario existente actualizado desde Outlook 365 - Email: {Email}, UserId: {UserId}", userEmail, userId);
                            }
                            else
                            {
                                // Crear nuevo usuario
                                var newUser = new User
                                {
                                    Email = userEmail.ToLower(),
                                    PasswordHash = string.Empty, // No hay contraseña para login con Outlook 365
                                    Name = userName,
                                    PlanType = "free",
                                    IsEmailVerified = true, // Outlook 365 ya verifica el email
                                    IsActive = true,
                                    CreatedAt = DateTime.UtcNow,
                                    UpdatedAt = DateTime.UtcNow,
                                    LastLoginAt = DateTime.UtcNow
                                };
                                
                                _dbContext.Users.Add(newUser);
                                await _dbContext.SaveChangesAsync();
                                userId = newUser.Id;
                                _logger.LogInformation("Nuevo usuario creado desde Outlook 365 - Email: {Email}, UserId: {UserId}", userEmail, userId);
                            }
                            
                            // Iniciar sesión del usuario
                            HttpContext.Session.SetString("UserId", userId.ToString());
                            HttpContext.Session.SetString("UserEmail", userEmail);
                            HttpContext.Session.SetString("UserName", userName ?? userEmail);
                            HttpContext.Session.SetString("IsAuthenticated", "true");
                            
                            // Obtener PlanType del usuario
                            var user = await _dbContext.Users.FindAsync(userId);
                            if (user != null)
                            {
                                HttpContext.Session.SetString("UserPlanType", user.PlanType ?? "free");
                            }
                            
                            // Cargar API Keys del usuario
                            var userApiKeys = await _dbContext.ApiKeys
                                .Where(ak => ak.UserId == userId && ak.IsActive)
                                .OrderByDescending(ak => ak.CreatedAt)
                                .ToListAsync();
                            
                            if (userApiKeys.Any())
                            {
                                var primaryApiKey = userApiKeys.First();
                                _apiKeyStorageService.SaveApiKey(primaryApiKey.Key, HttpContext);
                                HttpContext.Session.SetString("PrimaryApiKey", primaryApiKey.Key);
                                HttpContext.Session.SetString("PrimaryApiKeyId", primaryApiKey.Id.ToString());
                                HttpContext.Session.SetString("UserApiKeysCount", userApiKeys.Count.ToString());
                            }
                            
                            // Guardar refresh token en sesión para uso futuro
                            var refreshToken = HttpContext.Session.GetString("OutlookRefreshToken");
                            
                            // Guardar la cuenta de email automáticamente
                            if (!string.IsNullOrEmpty(refreshToken))
                            {
                                try
                                {
                                    await SaveAccountAutomaticallyAsync(userEmail, "Outlook365", token, refreshToken);
                                    _logger.LogInformation("Cuenta de email guardada automáticamente después de login con Outlook 365");
                                }
                                catch (Exception saveEx)
                                {
                                    _logger.LogError(saveEx, "Error guardando cuenta de email después de login con Outlook 365");
                                }
                            }
                            
                            // Redirigir al dashboard o returnUrl
                            var returnUrl = !string.IsNullOrEmpty(returnUrlFromState)
                                ? returnUrlFromState
                                : (HttpContext.Session.GetString("ReturnUrl") ?? "/home/dashboard");
                            
                            HttpContext.Session.Remove("ReturnUrl");
                            
                            _logger.LogInformation("Login con Outlook 365 exitoso - Email: {Email}, UserId: {UserId}, Redirecting to: {ReturnUrl}", 
                                userEmail, userId, returnUrl);
                            
                            return Redirect(returnUrl);
                        }
                        catch (Exception loginEx)
                        {
                            _logger.LogError(loginEx, "Error procesando login con Outlook 365 - Email: {Email}", userEmail);
                            return RedirectToAction("Login", "Auth", new { error = "Error al procesar el login con Outlook 365. Por favor, intenta nuevamente." });
                        }
                    }
                    else
                    {
                        // Es una conexión de email (no un login)
                        // Guardar tokens en sesión para AddAccount
                        var refreshToken = HttpContext.Session.GetString("OutlookRefreshToken");
                        HttpContext.Session.SetString("PendingAccountEmail", userEmail);
                        HttpContext.Session.SetString("PendingAccountProvider", "Outlook365");
                        HttpContext.Session.SetString("PendingAccountAccessToken", token);
                        if (!string.IsNullOrEmpty(refreshToken))
                        {
                            HttpContext.Session.SetString("PendingAccountRefreshToken", refreshToken);
                        }
                        
                        // Si viene desde settings, guardar automáticamente la cuenta
                        var returnUrl = !string.IsNullOrEmpty(returnUrlFromState)
                            ? returnUrlFromState
                            : (HttpContext.Session.GetString("ReturnUrl") ?? state ?? "/email/inbox");
                        
                        // SIEMPRE guardar la cuenta automáticamente si hay un usuario autenticado
                        var userId = HttpContext.Session.GetString("UserId");
                        if (!string.IsNullOrEmpty(userId))
                        {
                            try
                            {
                                // Guardar la cuenta automáticamente
                                await SaveAccountAutomaticallyAsync(userEmail, "Outlook365", token, refreshToken);
                                _logger.LogInformation("✅ Cuenta guardada automáticamente - Email: {Email}, UserId: {UserId}", userEmail, userId);
                                
                                // Si viene desde onboarding, marcar paso 2 como completado
                                if (returnUrl.Contains("/onboarding/step3"))
                                {
                                    HttpContext.Session.SetString("OnboardingStep2", "completed");
                                    _logger.LogInformation("OnboardingStep2 marcado como completado después de conectar email");
                                }
                            }
                            catch (Exception saveEx)
                            {
                                _logger.LogError(saveEx, "Error guardando cuenta automáticamente - Email: {Email}, UserId: {UserId}", userEmail, userId);
                                // Si viene desde onboarding, aún así marcar el paso 2 como completado si hay tokens en sesión
                                if (returnUrl.Contains("/onboarding/step3"))
                                {
                                    HttpContext.Session.SetString("OnboardingStep2", "completed");
                                }
                            }
                        }
                        else
                        {
                            _logger.LogWarning("No hay UserId en sesión, no se puede guardar cuenta automáticamente - Email: {Email}", userEmail);
                        }
                        
                        _logger.LogInformation("Información de cuenta pendiente guardada en sesión - Email: {Email}, Provider: Outlook365", userEmail);
                    }
                }
                else
                {
                    _logger.LogWarning("No se pudo obtener el email del usuario, pero la autenticación fue exitosa. Continuando...");
                }

                // Determinar URL de retorno (priorizar returnUrl del state decodificado)
                var finalReturnUrl = !string.IsNullOrEmpty(returnUrlFromState)
                    ? returnUrlFromState
                    : (string.IsNullOrEmpty(state) 
                        ? (HttpContext.Session.GetString("ReturnUrl") ?? "/email/inbox")
                        : state);
                
                // Asegurar que la URL de retorno sea válida
                if (string.IsNullOrEmpty(finalReturnUrl) || !finalReturnUrl.StartsWith("/"))
                {
                    finalReturnUrl = "/email/inbox";
                }
                
                // Si viene desde settings, siempre redirigir ahí
                if (finalReturnUrl.Contains("/settings/email-accounts"))
                {
                    finalReturnUrl = "/settings/email-accounts";
                }
                
                HttpContext.Session.Remove("ReturnUrl");
                
                _logger.LogInformation("Autenticación exitosa. Redirigiendo a: {ReturnUrl}", finalReturnUrl);
                return Redirect(finalReturnUrl);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error crítico en callback de Office 365. Mensaje: {Message}, StackTrace: {StackTrace}, InnerException: {InnerException}", 
                    ex.Message, ex.StackTrace, ex.InnerException?.Message);
                
                // Limpiar sesión en caso de error
                try
                {
                    HttpContext.Session.Clear();
                }
                catch (Exception sessionEx)
                {
                    _logger.LogWarning(sessionEx, "Error al limpiar sesión");
                }
                
                // Redirigir con mensaje de error más amigable
                var errorMessage = "Ocurrió un error durante la autenticación. Por favor, intenta nuevamente.";
                if (ex.Message.Contains("redirect_uri") || ex.Message.Contains("redirect"))
                {
                    errorMessage = "Error de configuración de autenticación. Por favor, contacta al administrador.";
                }
                
                return RedirectToAction("Index", "Home", new { error = errorMessage });
            }
        }

        [HttpGet("gmail/callback")]
        public async Task<IActionResult> GmailCallback([FromQuery] string code, [FromQuery] string state, [FromQuery] string error)
        {
            try
            {
                // Decodificar el state si contiene información adicional (provider, returnUrl, action)
                string gmailProvider = null;
                string gmailReturnUrlFromState = null;
                string action = null; // "login" o "connect" (conexión de email)
                
                if (!string.IsNullOrEmpty(state))
                {
                    try
                    {
                        var decodedState = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(state));
                        var stateData = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(decodedState);
                        
                        if (stateData.TryGetProperty("provider", out var providerElement))
                        {
                            gmailProvider = providerElement.GetString();
                        }
                        
                        if (stateData.TryGetProperty("returnUrl", out var returnUrlElement))
                        {
                            gmailReturnUrlFromState = returnUrlElement.GetString();
                        }
                        
                        if (stateData.TryGetProperty("action", out var actionElement))
                        {
                            action = actionElement.GetString();
                        }
                    }
                    catch
                    {
                        // Si no se puede decodificar, el state es un valor simple (comportamiento anterior)
                    }
                }
                
                if (!string.IsNullOrEmpty(error))
                {
                    _logger.LogError($"Error en callback Gmail: {error}");
                    
                    // Si hay returnUrl en el state, redirigir ahí con el error
                    if (!string.IsNullOrEmpty(gmailReturnUrlFromState))
                    {
                        return Redirect($"{gmailReturnUrlFromState}?error={Uri.EscapeDataString(error)}");
                    }
                    
                    var errorMessage = error switch
                    {
                        "access_denied" => "Acceso denegado. Por favor, acepta los permisos para continuar.",
                        "invalid_request" => "Solicitud inválida. Por favor, intenta nuevamente.",
                        _ => $"Error de autenticación: {error}"
                    };
                    return RedirectToAction("Index", "Home", new { error = errorMessage });
                }

                if (string.IsNullOrEmpty(code))
                {
                    // Si no hay código pero ya hay autenticación, redirigir al inbox
                    if (_gmailService.IsUserAuthenticated())
                    {
                        var redirectUrl = string.IsNullOrEmpty(state) 
                            ? (HttpContext.Session.GetString("ReturnUrl") ?? "/email/inbox")
                            : state;
                        HttpContext.Session.Remove("ReturnUrl");
                        return Redirect(redirectUrl);
                    }
                    return RedirectToAction("Index", "Home", new { error = "Código de autorización no recibido" });
                }

                // Protección contra procesamiento duplicado del mismo código
                var processedCodeKey = $"ProcessedGmailCode_{code}";
                if (HttpContext.Session.GetString(processedCodeKey) == "true")
                {
                    _logger.LogWarning("Código de autorización Gmail ya fue procesado: {Code}", code.Substring(0, Math.Min(10, code.Length)) + "...");
                    if (_gmailService.IsUserAuthenticated())
                    {
                        _logger.LogInformation("Usuario Gmail ya autenticado con código procesado, redirigiendo");
                        var redirectUrl = string.IsNullOrEmpty(state) 
                            ? (HttpContext.Session.GetString("ReturnUrl") ?? "/email/inbox")
                            : state;
                        HttpContext.Session.Remove("ReturnUrl");
                        return Redirect(redirectUrl);
                    }
                    return RedirectToAction("Index", "Home", new { error = "Código de autorización ya fue procesado. Por favor, intenta autenticarte nuevamente." });
                }

                // Usar Gmail
                var redirectUri = $"{Request.Scheme}://{Request.Host}/auth/gmail/callback";
                _logger.LogInformation("Iniciando intercambio de código por token de Gmail");
                
                string token = null;
                var codeVerifier = HttpContext.Session.GetString("PKCE_Verifier_Gmail");
                try
                {
                    token = await _gmailService.ExchangeCodeForTokenAsync(code, redirectUri, codeVerifier);
                    _logger.LogInformation("Token de Gmail obtenido exitosamente");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error al intercambiar código por token de Gmail: {Message}", ex.Message);
                    
                    // Si el error es "invalid_grant" (código ya usado), verificar si hay refresh token
                    if (ex.Message.Contains("invalid_grant") || ex.Message.Contains("already redeemed"))
                    {
                        _logger.LogWarning("Código de autorización Gmail ya fue canjeado. Intentando usar refresh token si está disponible.");
                        
                        var refreshToken = HttpContext.Session.GetString("GmailRefreshToken");
                        if (!string.IsNullOrEmpty(refreshToken))
                        {
                            try
                            {
                                token = await _gmailService.RefreshTokenAsync(refreshToken);
                                _logger.LogInformation("Token de Gmail refrescado exitosamente usando refresh token");
                            }
                            catch (Exception refreshEx)
                            {
                                _logger.LogError(refreshEx, "Error al refrescar token de Gmail: {Error}", refreshEx.Message);
                                return RedirectToAction("Index", "Home", new { error = "La sesión expiró. Por favor, autentícate nuevamente." });
                            }
                        }
                        else
                        {
                            _logger.LogWarning("No hay refresh token disponible. El usuario debe autenticarse nuevamente.");
                            return RedirectToAction("Index", "Home", new { error = "La sesión expiró. Por favor, autentícate nuevamente." });
                        }
                    }
                    else
                    {
                        throw;
                    }
                }
                
                if (string.IsNullOrEmpty(token))
                {
                    return RedirectToAction("Index", "Home", new { error = "No se pudo obtener token de Gmail" });
                }

                // Limpiar verifier usado
                if (!string.IsNullOrEmpty(codeVerifier))
                {
                    HttpContext.Session.Remove("PKCE_Verifier_Gmail");
                }

                // Marcar el código como procesado
                HttpContext.Session.SetString(processedCodeKey, "true");

                // Cambiar el proveedor a Gmail
                _providerService.SetSelectedProvider(EmailProvider.Gmail);
                
                // Asegurar que la API Key esté en sesión ANTES de guardar la cuenta
                var gmailApiKey = _apiKeyStorageService.GetSavedApiKey(HttpContext);
                if (string.IsNullOrEmpty(gmailApiKey))
                {
                    // Intentar obtener del device token (UserSession)
                    var userSessionService = HttpContext.RequestServices.GetRequiredService<IUserSessionService>();
                    var deviceToken = HttpContext.Request.Cookies["device_token"] ?? 
                                     HttpContext.Request.Headers["X-Device-Token"].ToString();
                    
                    if (!string.IsNullOrEmpty(deviceToken))
                    {
                        var sessionApiKey = await userSessionService.ValidateDeviceTokenAsync(deviceToken);
                        if (!string.IsNullOrEmpty(sessionApiKey))
                        {
                            gmailApiKey = sessionApiKey;
                            _apiKeyStorageService.SaveApiKey(gmailApiKey, HttpContext);
                            _logger.LogInformation("API Key obtenida de UserSession y guardada en sesión antes de guardar cuenta Gmail");
                        }
                    }
                    
                    // Si aún no hay API Key, generar una demo
                    if (string.IsNullOrEmpty(gmailApiKey))
                    {
                        try
                        {
                            var apiKeyService = HttpContext.RequestServices.GetRequiredService<ApiKeyService>();
                            gmailApiKey = await apiKeyService.GenerateDemoKeyAsync();
                            _apiKeyStorageService.SaveApiKey(gmailApiKey, HttpContext);
                            _logger.LogInformation("API Key demo generada y guardada en sesión antes de guardar cuenta Gmail: {ApiKey}", gmailApiKey?.Substring(0, Math.Min(10, gmailApiKey?.Length ?? 0)) + "...");
                        }
                        catch (Exception keyEx)
                        {
                            _logger.LogError(keyEx, "Error generando API Key demo antes de guardar cuenta Gmail");
                        }
                    }
                }
                else
                {
                    _logger.LogInformation("API Key ya disponible en sesión para Gmail: {ApiKey}", gmailApiKey.Substring(0, Math.Min(10, gmailApiKey.Length)) + "...");
                }

                // Obtener información completa del usuario desde Gmail
                var (userEmail, userName, userPicture) = await _gmailService.GetUserInfoFromTokenAsync(token);
                
                if (!string.IsNullOrEmpty(userEmail))
                {
                    HttpContext.Session.SetString("UserEmail", userEmail);
                    HttpContext.Session.SetString("GmailUserEmail", userEmail);
                    if (!string.IsNullOrEmpty(userName))
                    {
                        HttpContext.Session.SetString("UserName", userName);
                    }
                    _logger.LogInformation("Información del usuario obtenida - Email: {UserEmail}, Name: {UserName}", userEmail, userName);
                    
                    // Si action == "login", crear o actualizar usuario en la BD
                    if (action == "login")
                    {
                        try
                        {
                            // Buscar usuario existente por email
                            var existingUser = await _dbContext.Users
                                .FirstOrDefaultAsync(u => u.Email.ToLower() == userEmail.ToLower());
                            
                            int userId;
                            if (existingUser != null)
                            {
                                // Actualizar usuario existente
                                existingUser.Name = userName ?? existingUser.Name;
                                existingUser.LastLoginAt = DateTime.UtcNow;
                                existingUser.UpdatedAt = DateTime.UtcNow;
                                existingUser.IsEmailVerified = true; // Gmail ya verifica el email
                                await _dbContext.SaveChangesAsync();
                                userId = existingUser.Id;
                                _logger.LogInformation("Usuario existente actualizado desde Gmail - Email: {Email}, UserId: {UserId}", userEmail, userId);
                            }
                            else
                            {
                                // Crear nuevo usuario
                                var newUser = new User
                                {
                                    Email = userEmail.ToLower(),
                                    PasswordHash = string.Empty, // No hay contraseña para login con Gmail
                                    Name = userName,
                                    PlanType = "free",
                                    IsEmailVerified = true, // Gmail ya verifica el email
                                    IsActive = true,
                                    CreatedAt = DateTime.UtcNow,
                                    UpdatedAt = DateTime.UtcNow,
                                    LastLoginAt = DateTime.UtcNow
                                };
                                
                                _dbContext.Users.Add(newUser);
                                await _dbContext.SaveChangesAsync();
                                userId = newUser.Id;
                                _logger.LogInformation("Nuevo usuario creado desde Gmail - Email: {Email}, UserId: {UserId}", userEmail, userId);
                            }
                            
                            // Iniciar sesión del usuario
                            HttpContext.Session.SetString("UserId", userId.ToString());
                            HttpContext.Session.SetString("UserEmail", userEmail);
                            HttpContext.Session.SetString("UserName", userName ?? userEmail);
                            HttpContext.Session.SetString("IsAuthenticated", "true");
                            
                            // Obtener PlanType del usuario
                            var user = await _dbContext.Users.FindAsync(userId);
                            if (user != null)
                            {
                                HttpContext.Session.SetString("UserPlanType", user.PlanType ?? "free");
                            }
                            
                            // Cargar API Keys del usuario
                            var userApiKeys = await _dbContext.ApiKeys
                                .Where(ak => ak.UserId == userId && ak.IsActive)
                                .OrderByDescending(ak => ak.CreatedAt)
                                .ToListAsync();
                            
                            if (userApiKeys.Any())
                            {
                                var primaryApiKey = userApiKeys.First();
                                _apiKeyStorageService.SaveApiKey(primaryApiKey.Key, HttpContext);
                                HttpContext.Session.SetString("PrimaryApiKey", primaryApiKey.Key);
                                HttpContext.Session.SetString("PrimaryApiKeyId", primaryApiKey.Id.ToString());
                                HttpContext.Session.SetString("UserApiKeysCount", userApiKeys.Count.ToString());
                            }
                            
                            // Guardar refresh token en sesión para uso futuro
                            var refreshToken = HttpContext.Session.GetString("GmailRefreshToken");
                            
                            // Guardar la cuenta de email automáticamente
                            if (!string.IsNullOrEmpty(refreshToken))
                            {
                                try
                                {
                                    await SaveAccountAutomaticallyAsync(userEmail, "Gmail", token, refreshToken);
                                    _logger.LogInformation("Cuenta de email guardada automáticamente después de login con Gmail");
                                }
                                catch (Exception saveEx)
                                {
                                    _logger.LogError(saveEx, "Error guardando cuenta de email después de login con Gmail");
                                }
                            }
                            
                            // Redirigir al dashboard o returnUrl
                            var returnUrl = !string.IsNullOrEmpty(gmailReturnUrlFromState)
                                ? gmailReturnUrlFromState
                                : (HttpContext.Session.GetString("ReturnUrl") ?? "/home/dashboard");
                            
                            HttpContext.Session.Remove("ReturnUrl");
                            
                            _logger.LogInformation("Login con Gmail exitoso - Email: {Email}, UserId: {UserId}, Redirecting to: {ReturnUrl}", 
                                userEmail, userId, returnUrl);
                            
                            return Redirect(returnUrl);
                        }
                        catch (Exception loginEx)
                        {
                            _logger.LogError(loginEx, "Error procesando login con Gmail - Email: {Email}", userEmail);
                            return RedirectToAction("Login", "Auth", new { error = "Error al procesar el login con Gmail. Por favor, intenta nuevamente." });
                        }
                    }
                    else
                    {
                        // Es una conexión de email (no un login)
                        // Guardar tokens en sesión para AddAccount
                        var refreshToken = HttpContext.Session.GetString("GmailRefreshToken");
                        HttpContext.Session.SetString("PendingAccountEmail", userEmail);
                        HttpContext.Session.SetString("PendingAccountProvider", "Gmail");
                        HttpContext.Session.SetString("PendingAccountAccessToken", token);
                        if (!string.IsNullOrEmpty(refreshToken))
                        {
                            HttpContext.Session.SetString("PendingAccountRefreshToken", refreshToken);
                        }
                        
                        // Si viene desde settings, guardar automáticamente la cuenta
                        var returnUrl = !string.IsNullOrEmpty(gmailReturnUrlFromState)
                            ? gmailReturnUrlFromState
                            : (HttpContext.Session.GetString("ReturnUrl") ?? state ?? "/email/inbox");
                        
                        // SIEMPRE guardar la cuenta automáticamente si hay un usuario autenticado
                        var userId = HttpContext.Session.GetString("UserId");
                        if (!string.IsNullOrEmpty(userId))
                        {
                            try
                            {
                                // Guardar la cuenta automáticamente
                                await SaveAccountAutomaticallyAsync(userEmail, "Gmail", token, refreshToken);
                                _logger.LogInformation("✅ Cuenta guardada automáticamente - Email: {Email}, UserId: {UserId}", userEmail, userId);
                                
                                // Si viene desde onboarding, marcar paso 2 como completado
                                if (returnUrl.Contains("/onboarding/step3"))
                                {
                                    HttpContext.Session.SetString("OnboardingStep2", "completed");
                                    _logger.LogInformation("OnboardingStep2 marcado como completado después de conectar email");
                                }
                            }
                            catch (Exception saveEx)
                            {
                                _logger.LogError(saveEx, "Error guardando cuenta automáticamente - Email: {Email}, UserId: {UserId}", userEmail, userId);
                                // Si viene desde onboarding, aún así marcar el paso 2 como completado si hay tokens en sesión
                                if (returnUrl.Contains("/onboarding/step3"))
                                {
                                    HttpContext.Session.SetString("OnboardingStep2", "completed");
                                }
                            }
                        }
                        else
                        {
                            _logger.LogWarning("No hay UserId en sesión, no se puede guardar cuenta automáticamente - Email: {Email}", userEmail);
                        }
                        
                        _logger.LogInformation("Información de cuenta pendiente guardada en sesión - Email: {Email}, Provider: Gmail", userEmail);
                    }
                }
                else
                {
                    _logger.LogWarning("No se pudo obtener el email del usuario, pero la autenticación fue exitosa. Continuando...");
                }

                // Determinar URL de retorno (priorizar returnUrl del state decodificado)
                var finalReturnUrl = !string.IsNullOrEmpty(gmailReturnUrlFromState)
                    ? gmailReturnUrlFromState
                    : (string.IsNullOrEmpty(state) 
                        ? (HttpContext.Session.GetString("ReturnUrl") ?? "/email/inbox")
                        : state);
                
                // Asegurar que la URL de retorno sea válida
                if (string.IsNullOrEmpty(finalReturnUrl) || !finalReturnUrl.StartsWith("/"))
                {
                    finalReturnUrl = "/email/inbox";
                }
                
                // Si viene desde settings, siempre redirigir ahí
                if (finalReturnUrl.Contains("/settings/email-accounts"))
                {
                    finalReturnUrl = "/settings/email-accounts";
                }
                
                HttpContext.Session.Remove("ReturnUrl");
                
                return Redirect(finalReturnUrl);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en callback Gmail");
                return RedirectToAction("Index", "Home", new { error = ex.Message });
            }
        }

        private async Task<string> ExchangeCodeForToken(string code, string redirectUri)
        {
            var clientId = _configuration["AzureAd:ClientId"];
            var clientSecret = _configuration["AzureAd:ClientSecret"];
            var tenantId = _configuration["AzureAd:TenantId"] ?? "common";

            using var client = new HttpClient();
            
            var content = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("client_id", clientId),
                new KeyValuePair<string, string>("client_secret", clientSecret),
                new KeyValuePair<string, string>("code", code),
                new KeyValuePair<string, string>("redirect_uri", redirectUri),
                new KeyValuePair<string, string>("grant_type", "authorization_code"),
                new KeyValuePair<string, string>("scope", "User.Read Mail.Read Mail.Send offline_access")
            });

            var response = await client.PostAsync(
                $"https://login.microsoftonline.com/{tenantId}/oauth2/v2.0/token", 
                content);
            
            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadAsStringAsync();
                dynamic result = Newtonsoft.Json.JsonConvert.DeserializeObject(json);
                var accessToken = result?.access_token?.ToString();
                
                if (!string.IsNullOrEmpty(accessToken))
                {
                    // Convertir a string expl?citamente para evitar problemas con m?todos de extensi?n
                    string tokenString = accessToken.ToString();
                    
                    // Guardar token con expiraci?n usando el mismo m?todo que el servicio
                    var expiresIn = result?.expires_in?.ToString();
                    int expiresInSeconds = 3600; // Valor por defecto
                    
                    if (!string.IsNullOrEmpty(expiresIn) && int.TryParse(expiresIn, out expiresInSeconds))
                    {
                        // Guardar token con expiraci?n
                        HttpContext.Session.SetString("AccessToken", tokenString);
                        HttpContext.Session.SetString("TokenExpiry", 
                            DateTime.Now.AddSeconds(expiresInSeconds - 300).ToString("O")); // ISO 8601 format
                        HttpContext.Session.SetString("IsAuthenticated", "true");
                    }
                    else
                    {
                        // Si no hay expires_in, usar valor por defecto
                        HttpContext.Session.SetString("AccessToken", tokenString);
                        HttpContext.Session.SetString("TokenExpiry", 
                            DateTime.Now.AddSeconds(3300).ToString("O")); // 3600 - 300
                        HttpContext.Session.SetString("IsAuthenticated", "true");
                    }
                }
                
                return accessToken;
            }

            return null;
        }

        private async Task<string> GetUserEmail(string accessToken)
        {
            try
            {
                using var client = new HttpClient();
                client.DefaultRequestHeaders.Authorization = 
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
                
                var response = await client.GetAsync("https://graph.microsoft.com/v1.0/me");
                if (response.IsSuccessStatusCode)
                {
                    var json = await response.Content.ReadAsStringAsync();
                    dynamic result = Newtonsoft.Json.JsonConvert.DeserializeObject(json);
                    return result.mail ?? result.userPrincipalName;
                }
            }
            catch
            {
                // Ignorar error, es opcional
            }
            
            return null;
        }

        [HttpGet("logout")]
        public IActionResult Logout()
        {
            // Cerrar sesión de ambos proveedores
            _outlookService.Logout();
            _gmailService.Logout();
            HttpContext.Session.Clear();
            
            // Limpiar cookie de RememberMe
            Response.Cookies.Delete("RememberMe");
            
            return RedirectToAction("Index", "Home", new { message = "Sesión cerrada" });
        }

        private async Task SaveAccountAutomaticallyAsync(string email, string provider, string accessToken, string? refreshToken)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    _logger.LogWarning("No hay userId en sesión para guardar cuenta automáticamente");
                    return;
                }

                // Obtener o crear API Key del usuario
                var dbContext = HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
                var apiKeyEntity = await dbContext.ApiKeys
                    .Where(k => k.UserId == int.Parse(userId) && k.IsActive)
                    .OrderByDescending(k => k.CreatedAt)
                    .FirstOrDefaultAsync();
                
                _logger.LogInformation("🔍 SaveAccountAutomaticallyAsync - Buscando API Key para UserId: {UserId}, Encontrada: {Found}, ApiKeyId: {ApiKeyId}", 
                    userId, apiKeyEntity != null, apiKeyEntity?.Id ?? 0);

                _logger.LogInformation("🔍 SaveAccountAutomaticallyAsync - Buscando API Key para UserId: {UserId}, Encontrada: {Found}, ApiKeyId: {ApiKeyId}", 
                    userId, apiKeyEntity != null, apiKeyEntity?.Id ?? 0);

                if (apiKeyEntity == null)
                {
                    var apiKeyService = HttpContext.RequestServices.GetRequiredService<ApiKeyService>();
                    var apiKeyStorageService = HttpContext.RequestServices.GetRequiredService<IApiKeyStorageService>();
                    var user = await dbContext.Users.FindAsync(int.Parse(userId));
                    if (user != null)
                    {
                        var newKey = await apiKeyService.GenerateApiKeyAsync(
                            user.Email,
                            "standard",
                            credits: 1000,
                            expirationDays: 365
                        );
                        apiKeyEntity = await dbContext.ApiKeys.FirstOrDefaultAsync(k => k.Key == newKey);
                        if (apiKeyEntity != null)
                        {
                            apiKeyEntity.UserId = int.Parse(userId);
                            await dbContext.SaveChangesAsync();
                            
                            // Guardar la API Key en sesión para que GetActiveAccountAsync pueda encontrarla
                            apiKeyStorageService.SaveApiKey(newKey, HttpContext);
                            HttpContext.Session.SetString("PrimaryApiKey", newKey);
                            HttpContext.Session.SetString("PrimaryApiKeyId", apiKeyEntity.Id.ToString());
                            _logger.LogInformation("API Key guardada en sesión después de crear para SaveAccountAutomaticallyAsync");
                        }
                    }
                }
                else
                {
                    // Si ya existe la API Key, guardarla en sesión si no está
                    var apiKeyStorageService = HttpContext.RequestServices.GetRequiredService<IApiKeyStorageService>();
                    var existingApiKey = apiKeyStorageService.GetSavedApiKey(HttpContext);
                    if (string.IsNullOrEmpty(existingApiKey))
                    {
                        apiKeyStorageService.SaveApiKey(apiKeyEntity.Key, HttpContext);
                        HttpContext.Session.SetString("PrimaryApiKey", apiKeyEntity.Key);
                        HttpContext.Session.SetString("PrimaryApiKeyId", apiKeyEntity.Id.ToString());
                        _logger.LogInformation("API Key existente guardada en sesión para SaveAccountAutomaticallyAsync");
                    }
                }

                if (apiKeyEntity == null)
                {
                    _logger.LogWarning("No se pudo obtener o crear API Key para guardar cuenta");
                    return;
                }

                // Verificar si la cuenta ya existe
                var existingAccount = await dbContext.EmailAccounts
                    .FirstOrDefaultAsync(a => a.ApiKeyId == apiKeyEntity.Id && 
                                             a.Email == email && 
                                             a.Provider == provider);

                var tokenExpiresAt = DateTime.UtcNow.AddHours(1); // Tokens suelen durar 1 hora

                if (existingAccount != null)
                {
                    // Actualizar cuenta existente
                    existingAccount.AccessToken = accessToken;
                    existingAccount.RefreshToken = refreshToken ?? existingAccount.RefreshToken;
                    existingAccount.TokenExpiresAt = tokenExpiresAt;
                    existingAccount.IsActive = true;
                    existingAccount.LastUsedAt = DateTime.UtcNow;
                    existingAccount.UpdatedAt = DateTime.UtcNow;
                    await dbContext.SaveChangesAsync();
                    
                    // Establecer como activa en la sesión
                    HttpContext.Session.SetString("ActiveAccountId", existingAccount.Id.ToString());
                    
                    _logger.LogInformation("✅ Cuenta actualizada automáticamente y establecida como activa: {Email}, AccountId: {AccountId}, ApiKeyId: {ApiKeyId}", 
                        email, existingAccount.Id, apiKeyEntity.Id);
                }
                else
                {
                    // Crear nueva cuenta
                    var newAccount = new EmailAIReplyAssistant.Data.Models.EmailAccount
                    {
                        ApiKeyId = apiKeyEntity.Id,
                        Email = email,
                        Provider = provider,
                        ProviderName = provider == "Outlook365" ? "Outlook 365" : "Gmail",
                        AccessToken = accessToken,
                        RefreshToken = refreshToken ?? string.Empty,
                        TokenExpiresAt = tokenExpiresAt,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                        LastUsedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                        DisplayName = email,
                        Icon = provider == "Outlook365" ? "fab fa-microsoft" : "fab fa-google",
                        Color = provider == "Outlook365" ? "bg-blue-500" : "bg-red-500"
                    };

                    dbContext.EmailAccounts.Add(newAccount);
                    await dbContext.SaveChangesAsync();
                    
                    // Establecer la cuenta como activa en la sesión
                    HttpContext.Session.SetString("ActiveAccountId", newAccount.Id.ToString());
                    
                    // También establecer como activa en la BD
                    var allAccounts = await dbContext.EmailAccounts
                        .Where(a => a.ApiKeyId == apiKeyEntity.Id)
                        .ToListAsync();
                    
                    foreach (var acc in allAccounts)
                    {
                        acc.IsActive = (acc.Id == newAccount.Id);
                    }
                    await dbContext.SaveChangesAsync();
                    
                    _logger.LogInformation("✅ Cuenta guardada automáticamente y establecida como activa: {Email}, AccountId: {AccountId}, ApiKeyId: {ApiKeyId}, ActiveAccountId en sesión: {ActiveAccountId}", 
                        email, newAccount.Id, apiKeyEntity.Id, HttpContext.Session.GetString("ActiveAccountId") ?? "NULL");
                    
                    // Verificar que la cuenta se guardó correctamente
                    var savedAccount = await dbContext.EmailAccounts
                        .FirstOrDefaultAsync(a => a.Id == newAccount.Id);
                    
                    if (savedAccount != null)
                    {
                        _logger.LogInformation("✅ Verificación: Cuenta encontrada en BD después de guardar - Email: {Email}, AccountId: {AccountId}, ApiKeyId: {ApiKeyId}, IsActive: {IsActive}", 
                            savedAccount.Email, savedAccount.Id, savedAccount.ApiKeyId, savedAccount.IsActive);
                    }
                    else
                    {
                        _logger.LogError("❌ ERROR: Cuenta NO encontrada en BD después de guardar - AccountId: {AccountId}", newAccount.Id);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error guardando cuenta automáticamente");
                throw;
            }
        }
    }
}