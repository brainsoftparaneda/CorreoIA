using Microsoft.AspNetCore.Mvc;
using EmailAIReplyAssistant.Core.Services;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;
using EmailAIReplyAssistant.Models.Requests;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;

namespace EmailAIReplyAssistant.Controllers
{
    [Route("onboarding")]
    public class OnboardingController : Controller
    {
        private readonly ILogger<OnboardingController> _logger;
        private readonly ApplicationDbContext _dbContext;
        private readonly IEmailAccountService _emailAccountService;
        private readonly IAIModelService _aiModelService;
        private readonly IRuleService _ruleService;
        private readonly Outlook365AuthServiceWeb _outlookService;
        private readonly GmailAuthService _gmailService;
        private readonly ApiKeyService _apiKeyService;
        private readonly ITransactionalEmailService _emailService;
        private readonly IApiKeyStorageService _apiKeyStorageService;

        public OnboardingController(
            ILogger<OnboardingController> logger,
            ApplicationDbContext dbContext,
            IEmailAccountService emailAccountService,
            IAIModelService aiModelService,
            IRuleService ruleService,
            Outlook365AuthServiceWeb outlookService,
            GmailAuthService gmailService,
            ApiKeyService apiKeyService,
            ITransactionalEmailService emailService,
            IApiKeyStorageService apiKeyStorageService)
        {
            _logger = logger;
            _dbContext = dbContext;
            _emailAccountService = emailAccountService;
            _aiModelService = aiModelService;
            _ruleService = ruleService;
            _outlookService = outlookService;
            _gmailService = gmailService;
            _apiKeyService = apiKeyService;
            _emailService = emailService;
            _apiKeyStorageService = apiKeyStorageService;
        }

        [HttpGet("step1")]
        public IActionResult Step1()
        {
            // Verificar autenticación
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth");
            }

            // Verificar si el usuario ya completó el onboarding
            var user = _dbContext.Users.Find(int.Parse(userId));
            if (user != null && user.IsEmailVerified)
            {
                var onboardingCompleted = HttpContext.Session.GetString("OnboardingCompleted");
                if (onboardingCompleted == "true")
                {
                    return RedirectToAction("Dashboard", "Home");
                }
            }

            return View();
        }

        [HttpPost("step1/complete")]
        public IActionResult CompleteStep1()
        {
            HttpContext.Session.SetString("OnboardingStep1", "completed");
            return Json(new { success = true, nextStep = "/onboarding/step2" });
        }

        [HttpGet("step2")]
        public IActionResult Step2()
        {
            // Verificar autenticación
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth");
            }

            // Verificar que completó el paso 1
            if (HttpContext.Session.GetString("OnboardingStep1") != "completed")
            {
                return RedirectToAction("Step1");
            }

            ViewBag.UserId = userId;
            ViewBag.GmailAuthUrl = _gmailService.GetLoginUrl(Url.Action("Callback", "Auth", new { provider = "Gmail" }, Request.Scheme));
            ViewBag.OutlookAuthUrl = _outlookService.GetLoginUrl(Url.Action("Callback", "Auth", new { provider = "Outlook365" }, Request.Scheme));

            return View();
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
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
        }

        [HttpPost("step2/connect")]
        [HttpPost("connect-email")]
        public async Task<IActionResult> ConnectEmail([FromBody] EmailAIReplyAssistant.Models.Requests.ConnectEmailRequest request)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return Json(new { success = false, error = "Usuario no autenticado" });
            }

            try
            {
                // Verificar si ya tiene una cuenta conectada (a través de ApiKey)
                // Primero obtener el ApiKey del usuario
                var userApiKey = await _dbContext.ApiKeys
                    .FirstOrDefaultAsync(ak => ak.UserId == int.Parse(userId));

                if (userApiKey != null)
                {
                    // Luego buscar si tiene cuentas de email asociadas
                    var existingAccount = await _dbContext.EmailAccounts
                        .FirstOrDefaultAsync(ea => ea.ApiKeyId == userApiKey.Id);

                    if (existingAccount != null)
                    {
                        HttpContext.Session.SetString("OnboardingStep2", "completed");
                        return Json(new { success = true, nextStep = "/onboarding/step3", message = "Email ya conectado" });
                    }
                }

                // Si el usuario eligió OAuth, redirigir al proveedor
                if (request.Provider == "Gmail" || request.Provider == "Outlook365")
                {
                    // Obtener returnUrl del request o usar la página actual
                    var returnUrl = "/home/dashboard"; // Default
                    
                    // Intentar obtener returnUrl del header Referer
                    var referer = HttpContext.Request.Headers["Referer"].ToString();
                    if (!string.IsNullOrEmpty(referer))
                    {
                        try
                        {
                            var uri = new Uri(referer);
                            returnUrl = uri.PathAndQuery;
                        }
                        catch
                        {
                            returnUrl = "/home/dashboard";
                        }
                    }
                    
                    // Si el Email field contiene una ruta (hack para pasar returnUrl), usarla
                    if (!string.IsNullOrEmpty(request.Email) && request.Email.StartsWith("/"))
                    {
                        returnUrl = request.Email;
                    }
                    
                    // Generar PKCE para seguridad
                    var codeVerifier = GenerateCodeVerifier();
                    var codeChallenge = GenerateCodeChallenge(codeVerifier);
                    
                    // Guardar verifier en sesión según el proveedor
                    if (request.Provider == "Gmail")
                    {
                        HttpContext.Session.SetString("PKCE_Verifier_Gmail", codeVerifier);
                    }
                    else if (request.Provider == "Outlook365")
                    {
                        HttpContext.Session.SetString("PKCE_Verifier_Outlook", codeVerifier);
                    }
                    
                    // Codificar provider y returnUrl en el parámetro state
                    var stateData = new
                    {
                        provider = request.Provider,
                        returnUrl = returnUrl,
                        action = "connect" // Para diferenciar de login
                    };
                    var stateJson = System.Text.Json.JsonSerializer.Serialize(stateData);
                    var encodedState = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(stateJson));
                    
                    // Usar el callback correcto según el proveedor
                    string callbackUrl;
                    string authUrl;
                    
                    if (request.Provider == "Gmail")
                    {
                        callbackUrl = $"{Request.Scheme}://{Request.Host}/auth/gmail/callback";
                        authUrl = _gmailService.GetLoginUrl(callbackUrl, encodedState, codeChallenge);
                    }
                    else // Outlook365
                    {
                        callbackUrl = $"{Request.Scheme}://{Request.Host}/auth/callback";
                        authUrl = _outlookService.GetLoginUrl(callbackUrl, encodedState, codeChallenge);
                    }

                    _logger.LogInformation("Iniciando conexión de email - Provider: {Provider}, ReturnUrl: {ReturnUrl}", request.Provider, returnUrl);
                    
                    return Json(new { success = true, redirect = authUrl });
                }

                // Para IMAP, mostrar formulario manual (implementar después)
                return Json(new { success = false, error = "Configuración IMAP manual próximamente" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error conectando email en onboarding");
                return Json(new { success = false, error = "Error conectando email: " + ex.Message });
            }
        }

        [HttpGet("step3")]
        public IActionResult Step3(string code = null, string state = null, string error = null, string provider = null)
        {
            // Verificar autenticación
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth");
            }

            // Verificar que completó el paso 2
            if (HttpContext.Session.GetString("OnboardingStep2") != "completed")
            {
                return RedirectToAction("Step2");
            }

            // Si hay parámetros en la URL, pasarlos a la vista para que se envíen como POST
            if (!string.IsNullOrEmpty(code) || !string.IsNullOrEmpty(state) || !string.IsNullOrEmpty(error) || !string.IsNullOrEmpty(provider))
            {
                ViewBag.HasUrlParams = true;
                ViewBag.Code = code;
                ViewBag.State = state;
                ViewBag.Error = error;
                ViewBag.Provider = provider;
            }
            else
            {
                ViewBag.HasUrlParams = false;
            }

            ViewBag.UserId = userId;
            return View();
        }

        [HttpPost("step3")]
        public IActionResult Step3Post([FromForm] string code = null, [FromForm] string state = null, [FromForm] string error = null, [FromForm] string provider = null)
        {
            // Verificar autenticación
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth");
            }

            // Verificar que completó el paso 2 (si no, verificar si hay cuenta conectada)
            if (HttpContext.Session.GetString("OnboardingStep2") != "completed")
            {
                // Verificar si hay cuenta conectada desde el callback
                var pendingEmail = HttpContext.Session.GetString("PendingAccountEmail");
                if (!string.IsNullOrEmpty(pendingEmail))
                {
                    // Si hay cuenta pendiente, marcar paso 2 como completado
                    HttpContext.Session.SetString("OnboardingStep2", "completed");
                    _logger.LogInformation("OnboardingStep2 marcado como completado desde Step3Post (cuenta pendiente encontrada)");
                }
                else
                {
                    // Si no hay cuenta, redirigir al paso 2
                    return RedirectToAction("Step2");
                }
            }

            // Si hay error, mostrarlo
            if (!string.IsNullOrEmpty(error))
            {
                ViewBag.Error = error;
            }

            // Si hay código y estado, procesarlos (esto se puede usar para verificar el OAuth)
            if (!string.IsNullOrEmpty(code) && !string.IsNullOrEmpty(state))
            {
                // Aquí se podría procesar el código OAuth si es necesario
                _logger.LogInformation("Step3 recibió código OAuth: {Code}, Estado: {State}, Proveedor: {Provider}", code, state, provider);
            }

            ViewBag.UserId = userId;
            ViewBag.HasUrlParams = false; // Ya procesamos los parámetros, no mostrar el formulario automático
            return View("Step3");
        }

        [HttpPost("step3/train")]
        public async Task<IActionResult> StartTraining([FromBody] EmailAIReplyAssistant.Models.Requests.TrainingOptionRequest request)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return Json(new { success = false, error = "Usuario no autenticado" });
            }

            try
            {
                if (request.Mode == "automatic")
                {
                    // Iniciar análisis automático de emails históricos
                    // Esto debería ser un background job
                    _logger.LogInformation("Iniciando análisis automático de emails para usuario {UserId}", userId);
                    
                    // Por ahora, simulamos el proceso
                    HttpContext.Session.SetString("OnboardingStep3", "completed");
                    HttpContext.Session.SetString("TrainingInProgress", "true");
                    
                    return Json(new { 
                        success = true, 
                        showApiKeyModal = true,
                        message = "Análisis iniciado. Puedes continuar mientras se procesan tus emails."
                    });
                }
                else
                {
                    // Modo manual - el usuario entrenará después
                    HttpContext.Session.SetString("OnboardingStep3", "completed");
                    return Json(new { success = true, showApiKeyModal = true });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error iniciando entrenamiento");
                return Json(new { success = false, error = "Error iniciando entrenamiento: " + ex.Message });
            }
        }

        [HttpPost("step3/generate-demo-key")]
        public async Task<IActionResult> GenerateDemoKey()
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

                // Verificar si ya tiene una demo key activa
                var existingDemoKey = await _dbContext.ApiKeys
                    .FirstOrDefaultAsync(k => k.UserId == userIdInt && k.KeyType == "demo" && k.IsActive && k.ExpirationDate > DateTime.UtcNow);

                string apiKey;
                if (existingDemoKey != null)
                {
                    // Usar la key existente
                    apiKey = existingDemoKey.Key;
                    _logger.LogInformation("Usuario {UserId} ya tiene demo key activa: {ApiKey}", userIdInt, apiKey);
                }
                else
                {
                    // Generar nueva demo key usando GenerateApiKeyAsync con tipo demo
                    apiKey = await _apiKeyService.GenerateApiKeyAsync(
                        user.Email,
                        "demo",
                        credits: 0, // Demo no usa CreditsTotal, usa AiSuggestionsUsed
                        expirationDays: 14,
                        activateImmediately: true
                    );
                    
                    // Asociar con el usuario
                    var keyEntity = await _dbContext.ApiKeys
                        .FirstOrDefaultAsync(k => k.Key == apiKey);
                    
                    if (keyEntity != null)
                    {
                        keyEntity.UserId = userIdInt;
                        // Asegurar que tenga los valores correctos para demo
                        keyEntity.KeyType = "demo";
                        keyEntity.ExpirationDate = DateTime.UtcNow.AddDays(14);
                        keyEntity.AiSuggestionsUsed = 0; // Inicia en 0, máximo 100 por día
                        await _dbContext.SaveChangesAsync();
                        _logger.LogInformation("Demo key generada y asociada al usuario {UserId}: {ApiKey}", userIdInt, apiKey);
                        
                        // Enviar email de confirmación
                        try
                        {
                            await _emailService.SendApiKeyActivationEmailAsync(
                                user.Email,
                                apiKey,
                                "demo",
                                100, // 100 peticiones/día para demo
                                user.Name
                            );
                            _logger.LogInformation("📧 Email de activación de demo key enviado a {Email}", user.Email);
                        }
                        catch (Exception emailEx)
                        {
                            _logger.LogError(emailEx, "Error enviando email de activación a {Email}", user.Email);
                            // No fallar la activación si el email falla
                        }
                        
                        // Guardar en sesión
                        HttpContext.Session.SetString("ApiKey", apiKey);
                        _apiKeyStorageService.SaveApiKey(apiKey, HttpContext);
                        HttpContext.Session.SetString("PrimaryApiKey", apiKey);
                        HttpContext.Session.SetString("PrimaryApiKeyId", keyEntity.Id.ToString());
                        
                        // Marcar paso 4 como completado
                        HttpContext.Session.SetString("OnboardingStep4", "completed");
                        
                        // Establecer la cuenta de email como activa si existe
                        try
                        {
                            var activeAccount = await _emailAccountService.GetActiveAccountAsync();
                            if (activeAccount != null)
                            {
                                await _emailAccountService.SetActiveAccountAsync(activeAccount.Id);
                                _logger.LogInformation("Cuenta de email establecida como activa después de generar demo key");
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Error estableciendo cuenta como activa después de generar demo key");
                        }
                    }
                }
                
                // Marcar paso 4 como completado
                HttpContext.Session.SetString("OnboardingStep4", "completed");
                
                // Establecer la cuenta de email como activa si existe
                try
                {
                    var activeAccount = await _emailAccountService.GetActiveAccountAsync();
                    if (activeAccount != null)
                    {
                        await _emailAccountService.SetActiveAccountAsync(activeAccount.Id);
                        _logger.LogInformation("Cuenta de email establecida como activa después de generar demo key");
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error estableciendo cuenta como activa después de generar demo key");
                }
                
                // Retornar con redirect para que el JavaScript redirija inmediatamente
                return Json(new { 
                    success = true, 
                    apiKey = apiKey,
                    redirect = "/home/dashboard"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generando demo key");
                return Json(new { success = false, error = "Error generando clave demo: " + ex.Message });
            }
        }

        [HttpPost("step3/activate-pro")]
        public async Task<IActionResult> ActivatePro()
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return Json(new { success = false, error = "Usuario no autenticado" });
            }

            try
            {
                // Redirigir al flujo de pago
                var returnUrl = "/home/dashboard?plan=pro";
                var paymentUrl = $"/payment/plans?plan=pro&returnUrl={Uri.EscapeDataString(returnUrl)}";
                
                return Json(new { 
                    success = true, 
                    redirect = paymentUrl,
                    message = "Redirigiendo al flujo de pago..."
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error activando plan Pro");
                return Json(new { success = false, error = "Error activando plan Pro: " + ex.Message });
            }
        }

        [HttpPost("step3/contact-enterprise")]
        public async Task<IActionResult> ContactEnterprise([FromBody] dynamic? request = null)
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

                // Aquí podrías guardar una solicitud de contacto en la base de datos
                // o enviar un email al equipo de ventas
                _logger.LogInformation("Solicitud Enterprise recibida de usuario {UserId} ({Email})", userIdInt, user.Email);

                // Por ahora, redirigir a una página de contacto o mostrar mensaje
                return Json(new { 
                    success = true, 
                    message = "Gracias por tu interés. Nuestro equipo de ventas se pondrá en contacto contigo pronto.",
                    redirect = "/home/dashboard?enterprise=contacted"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error procesando solicitud Enterprise");
                return Json(new { success = false, error = "Error procesando solicitud: " + ex.Message });
            }
        }

        [HttpGet("step4")]
        public async Task<IActionResult> Step4()
        {
            // Verificar autenticación
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth");
            }

            // Verificar que completó el paso 3
            if (HttpContext.Session.GetString("OnboardingStep3") != "completed")
            {
                return RedirectToAction("Step3");
            }

            try
            {
                var userIdInt = int.Parse(userId);
                
                // Obtener emails recientes para sugerir reglas (a través de ApiKey)
                // Primero obtener el ApiKey del usuario
                var userApiKey = await _dbContext.ApiKeys
                    .FirstOrDefaultAsync(ak => ak.UserId == userIdInt);
                
                EmailAIReplyAssistant.Data.Models.EmailAccount? emailAccount = null;
                if (userApiKey != null)
                {
                    // Luego buscar la cuenta de email asociada
                    // No necesitamos Include ya que solo usamos ApiKeyId
                    emailAccount = await _dbContext.EmailAccounts
                        .FirstOrDefaultAsync(ea => ea.ApiKeyId == userApiKey.Id);
                }

                var suggestedRules = new List<EmailAIReplyAssistant.Models.Requests.SuggestedRule>();

                if (emailAccount != null)
                {
                    // Aquí deberías analizar los emails para sugerir reglas
                    // Por ahora, sugerimos reglas básicas
                    suggestedRules.Add(new EmailAIReplyAssistant.Models.Requests.SuggestedRule
                    {
                        RuleId = "auto-read-known",
                        Name = "Marcar como leído automáticamente",
                        Description = "Marca como leído los emails de remitentes conocidos",
                        IsEnabled = false
                    });

                    suggestedRules.Add(new EmailAIReplyAssistant.Models.Requests.SuggestedRule
                    {
                        RuleId = "archive-newsletters",
                        Name = "Archivar newsletters",
                        Description = "Archiva automáticamente los boletines informativos",
                        IsEnabled = false
                    });

                    suggestedRules.Add(new EmailAIReplyAssistant.Models.Requests.SuggestedRule
                    {
                        RuleId = "tag-important",
                        Name = "Etiquetar emails importantes",
                        Description = "Etiqueta automáticamente emails con palabras clave importantes",
                        IsEnabled = false
                    });
                }

                ViewBag.SuggestedRules = suggestedRules;
                ViewBag.UserId = userId;
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cargando paso 4 del onboarding");
                ViewBag.Error = "Error cargando sugerencias de reglas";
                return View();
            }
        }

        [HttpPost("step4/complete")]
        public async Task<IActionResult> CompleteOnboarding([FromBody] EmailAIReplyAssistant.Models.Requests.CompleteOnboardingRequest request)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return Json(new { success = false, error = "Usuario no autenticado" });
            }

            try
            {
                var userIdInt = int.Parse(userId);

                // Crear reglas seleccionadas por el usuario
                if (request.SelectedRules != null && request.SelectedRules.Any())
                {
                    foreach (var ruleId in request.SelectedRules)
                    {
                        // Aquí deberías crear las reglas reales basadas en las sugerencias
                        // Por ahora solo marcamos como completado
                    }
                }

                // Marcar onboarding como completado
                HttpContext.Session.SetString("OnboardingCompleted", "true");
                HttpContext.Session.SetString("OnboardingStep4", "completed");

                // Actualizar usuario si es necesario
                var user = await _dbContext.Users.FindAsync(userIdInt);
                if (user != null)
                {
                    // Puedes agregar un campo OnboardingCompleted al modelo User si lo necesitas
                }

                return Json(new { success = true, redirect = "/home/dashboard" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error completando onboarding");
                return Json(new { success = false, error = "Error completando onboarding: " + ex.Message });
            }
        }

        [HttpGet("progress")]
        public IActionResult GetProgress()
        {
            var progress = new
            {
                step1 = HttpContext.Session.GetString("OnboardingStep1") == "completed",
                step2 = HttpContext.Session.GetString("OnboardingStep2") == "completed",
                step3 = HttpContext.Session.GetString("OnboardingStep3") == "completed",
                step4 = HttpContext.Session.GetString("OnboardingStep4") == "completed",
                trainingInProgress = HttpContext.Session.GetString("TrainingInProgress") == "true"
            };

            return Json(progress);
        }
    }
}

