using Microsoft.AspNetCore.Mvc;
using EmailAIReplyAssistant.Core.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using EmailAIReplyAssistant.Models.Requests;
using EmailAIReplyAssistant.Data;
using Microsoft.EntityFrameworkCore;

namespace EmailAIReplyAssistant.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApiKeyService _apiKeyService;
        private readonly Outlook365AuthServiceWeb _outlookService;
        private readonly EmailProviderService _providerService;
        private readonly IConfiguration _configuration;
        private readonly ILogger<HomeController> _logger;

        public HomeController(
            ApiKeyService apiKeyService, 
            Outlook365AuthServiceWeb outlookService,
            EmailProviderService providerService,
            IConfiguration configuration,
            ILogger<HomeController> logger)
        {
            _apiKeyService = apiKeyService;
            _outlookService = outlookService;
            _providerService = providerService;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<IActionResult> Index(string error = "", string message = "", string apiKey = "")
        {
            try
            {
                _logger.LogInformation("HomeController.Index llamado - Error: {Error}, Message: {Message}, ApiKey presente: {HasApiKey}", 
                    error, message, !string.IsNullOrEmpty(apiKey));
                
                // Si hay API key en la URL, usar la vista original
                if (!string.IsNullOrEmpty(apiKey))
            {
                var validation = _apiKeyService.ValidateApiKey(apiKey);
                if (validation.IsValid)
                {
                    return RedirectToAction("Inbox", "Email", new { apiKey });
                }
                else
                {
                    ViewBag.Error = validation.Message;
                }
            }
            
            // Verificar si el usuario ya está autenticado
            var isAuthenticated = HttpContext.Session.GetString("IsAuthenticated") == "true" ||
                                 HttpContext.Session.GetString("GmailIsAuthenticated") == "true";
            
            // Si está autenticado, mostrar landing page
            if (isAuthenticated)
            {
                return View("Landing");
            }
            
            // Si no está autenticado y no hay API key, mostrar landing page
            _logger.LogInformation("Retornando vista Landing");
            return View("Landing");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error en HomeController.Index");
                throw;
            }
        }
        
        [HttpGet("landing")]
        public IActionResult Landing()
        {
            return View();
        }
        
        private async Task<string> GetOrCreateValidDemoKeyAsync()
        {
            try
            {
                // Buscar una key demo válida (no agotada) en la base de datos
                var maxSuggestions = _configuration.GetValue<int>("ApiKeySettings:DemoMaxSuggestions", 10);
                
                var validDemoKey = await _apiKeyService.GetValidDemoKeyAsync(maxSuggestions);
                
                if (!string.IsNullOrEmpty(validDemoKey))
                {
                    return validDemoKey;
                }
                
                // Si no hay key válida, generar una nueva
                return await _apiKeyService.GenerateDemoKeyAsync();
            }
            catch (Exception)
            {
                // Si hay error, generar una nueva key
                return await _apiKeyService.GenerateDemoKeyAsync();
            }
        }

        [HttpPost("select-provider")]
        public async Task<IActionResult> SelectProvider([FromBody] SelectProviderRequest? request = null)
        {
            try
            {
                string? providerString = null;
                
                // Intentar obtener el proveedor del body JSON
                if (request != null && !string.IsNullOrEmpty(request.Provider))
                {
                    providerString = request.Provider;
                }
                
                // Si no viene en el body, intentar del form data
                if (string.IsNullOrEmpty(providerString))
                {
                    providerString = Request.Form["provider"].ToString();
                }
                
                // Normalizar el nombre del proveedor
                var normalizedProvider = providerString?.Trim();
                
                if (string.IsNullOrEmpty(normalizedProvider))
                {
                    return Json(new { success = false, error = "Proveedor no especificado" });
                }
                
                // Intentar parsear el enum (acepta "Outlook365" o "Gmail")
                if (Enum.TryParse<EmailProvider>(normalizedProvider, true, out var emailProvider))
                {
                    // Guardar en sesión
                    _providerService.SetSelectedProvider(emailProvider);
                    
                    // Forzar guardado de sesión
                    await HttpContext.Session.CommitAsync();
                    
                    // Verificar que se guardó correctamente leyendo directamente de la sesión
                    var sessionProvider = HttpContext.Session.GetString("EmailProvider");
                    var savedProvider = _providerService.GetSelectedProvider();
                    
                    _logger.LogInformation("Proveedor guardado en sesión: {Provider}, Sesión: {SessionProvider}, Verificado: {SavedProvider}", 
                        emailProvider, sessionProvider, savedProvider);
                    
                    return Json(new { 
                        success = true, 
                        provider = emailProvider.ToString(),
                        savedProvider = savedProvider.ToString(),
                        sessionProvider = sessionProvider,
                        message = $"Proveedor cambiado a {emailProvider}"
                    });
                }
                
                return Json(new { success = false, error = $"Proveedor inválido: {providerString}. Valores válidos: Outlook365, Gmail" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cambiar proveedor");
                return Json(new { success = false, error = $"Error al cambiar proveedor: {ex.Message}" });
            }
        }

        [HttpGet("choose-mode")]
        public IActionResult ChooseMode()
        {
            var isAuthenticated = HttpContext.Session.GetString("IsAuthenticated") == "true";
            
            if (isAuthenticated)
            {
                return RedirectToAction("Inbox", "Email");
            }
            
            return View();
        }

        [HttpGet("demo")]
        public IActionResult Demo()
        {
            // Forzar modo demo
            HttpContext.Session.SetString("UseDemoMode", "true");
            return RedirectToAction("Index", new { 
                message = "Modo demo activado. Usa la clave DEMO-12345-67890" 
            });
        }

        public IActionResult Privacy()
        {
            return View();
        }

        public IActionResult About()
        {
            return View();
        }

        [HttpGet("ai")]
        public IActionResult AI()
        {
            // Obtener información de configuración de DeepSeek
            var deepSeekConfig = new
            {
                ApiUrl = _configuration["DeepSeek:ApiUrl"] ?? "https://api.deepseek.com/v1/chat/completions",
                Model = _configuration["DeepSeek:Model"] ?? "deepseek-chat",
                MaxTokens = _configuration.GetValue<int>("DeepSeek:MaxTokens", 1500),
                Temperature = _configuration.GetValue<double>("DeepSeek:Temperature", 0.7),
                IsConfigured = !string.IsNullOrEmpty(_configuration["DeepSeek:ApiKey"])
            };

            ViewBag.DeepSeekConfig = deepSeekConfig;
            return View();
        }

        [Route("error")]
        public IActionResult Error()
        {
            return View(new Models.ErrorViewModel { 
                RequestId = HttpContext.TraceIdentifier,
                Message = "Ha ocurrido un error procesando tu solicitud."
            });
        }

        [HttpGet]
        [Route("home/dashboard")]
        [Route("dashboard")]
        public IActionResult Dashboard()
        {
            // Verificar autenticación
            var userId = HttpContext.Session.GetString("UserId");
            var userEmail = HttpContext.Session.GetString("UserEmail");
            var userName = HttpContext.Session.GetString("UserName");
            var planType = HttpContext.Session.GetString("UserPlanType");

            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth", new { returnUrl = "/home/dashboard" });
            }

            ViewBag.UserId = userId;
            ViewBag.UserEmail = userEmail;
            ViewBag.UserName = userName ?? userEmail;
            ViewBag.PlanType = planType ?? "free";

            return View();
        }

    }
}