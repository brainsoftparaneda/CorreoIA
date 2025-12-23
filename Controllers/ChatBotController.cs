using EmailAIReplyAssistant.Models;
using EmailAIReplyAssistant.Core.Services;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace EmailAIReplyAssistant.Controllers
{
    [Route("chatbot")]
    public class ChatBotController : Controller
    {
        private readonly IAIService _aiService;
        private readonly ApiKeyService _apiKeyService;
        private readonly Outlook365AuthServiceWeb _authService;
        private readonly ILogger<ChatBotController> _logger;

        public ChatBotController(
            IAIService aiService,
            ApiKeyService apiKeyService,
            Outlook365AuthServiceWeb authService,
            ILogger<ChatBotController> logger)
        {
            _aiService = aiService;
            _apiKeyService = apiKeyService;
            _authService = authService;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string apiKey = "")
        {
            ViewBag.ApiKey = apiKey;
            ViewBag.IsDemoMode = !string.IsNullOrEmpty(apiKey);
            
            if (!string.IsNullOrEmpty(apiKey))
            {
                var validation = await _apiKeyService.ValidateApiKeyAsync(apiKey);
                if (!validation.IsValid)
                {
                    return RedirectToAction("Index", "Home", new { error = validation.Message });
                }
            }
            else if (!_authService.IsUserAuthenticated())
            {
                return RedirectToAction("Index", "Home");
            }

            return View();
        }

        [HttpGet("partial")]
        public async Task<IActionResult> Partial(string apiKey = "")
        {
            ViewBag.ApiKey = apiKey;
            ViewBag.IsDemoMode = !string.IsNullOrEmpty(apiKey);
            
            if (!string.IsNullOrEmpty(apiKey))
            {
                var validation = await _apiKeyService.ValidateApiKeyAsync(apiKey);
                if (!validation.IsValid)
                {
                    return PartialView("_ChatBotPartial", new { Error = validation.Message });
                }
            }
            else if (!_authService.IsUserAuthenticated())
            {
                // En modo no autenticado, permitir demo
                ViewBag.IsDemoMode = true;
            }

            return PartialView("_ChatBotPartial");
        }

        [HttpPost("send-message")]
        public async Task<IActionResult> SendMessage([FromBody] ChatRequest request)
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
                    
                    // Consumir crédito para chat
                    var consumed = await _apiKeyService.ConsumeAiSuggestionAsync(apiKey);
                    if (!consumed)
                    {
                        return Json(new { 
                            success = false, 
                            error = "Has alcanzado el límite de sugerencias IA. Por favor, adquiere una licencia completa." 
                        });
                    }
                }
                else if (!_authService.IsUserAuthenticated())
                {
                    return Json(new { success = false, error = "No autenticado" });
                }

                if (string.IsNullOrWhiteSpace(request.Message))
                {
                    return Json(new { success = false, error = "El mensaje no puede estar vacío" });
                }

                // Convertir historial de conversación si existe
                List<ChatMessage> conversationHistory = null;
                if (request.ConversationHistory != null && request.ConversationHistory.Any())
                {
                    conversationHistory = request.ConversationHistory.Select(h => new ChatMessage
                    {
                        Role = h.Role,
                        Content = h.Content,
                        Timestamp = h.Timestamp
                    }).ToList();
                }

                var response = await _aiService.ChatAsync(request.Message, conversationHistory);

                return Json(new { 
                    success = true, 
                    response = response,
                    timestamp = DateTime.Now
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error procesando mensaje de chat");
                return Json(new { success = false, error = $"Error: {ex.Message}" });
            }
        }
    }

    public class ChatRequest
    {
        public string Message { get; set; }
        public List<ChatMessageHistory> ConversationHistory { get; set; }
    }

    public class ChatMessageHistory
    {
        public string Role { get; set; }
        public string Content { get; set; }
        public DateTime Timestamp { get; set; }
    }
}
