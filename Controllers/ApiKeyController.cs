using Microsoft.AspNetCore.Mvc;
using EmailAIReplyAssistant.Models.Requests; 

namespace EmailAIReplyAssistant.Controllers
{
    [Route("api-key")]
    public class ApiKeyController : Controller
    {
        private readonly ApiKeyService _apiKeyService;
        private readonly ILogger<ApiKeyController> _logger;

        public ApiKeyController(ApiKeyService apiKeyService, ILogger<ApiKeyController> logger)
        {
            _apiKeyService = apiKeyService;
            _logger = logger;
        }

        [HttpGet("validate")]
        public async Task<IActionResult> Validate(string key)
        {
            var result = await _apiKeyService.ValidateApiKeyAsync(key);
            return Json(result);
        }

        [HttpPost("generate")]
        public async Task<IActionResult> Generate([FromBody] GenerateKeyRequest request)
        {
            if (string.IsNullOrEmpty(request.Email))
                return Json(new { success = false, message = "Email es requerido" });

            try
            {
                var key = await _apiKeyService.GenerateApiKeyAsync(request.Email, "standard");
                
                return Json(new 
                { 
                    success = true, 
                    key,
                    message = "API Key generada exitosamente. Válida por 30 días."
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generando API Key");
                return Json(new { success = false, message = "Error al generar API Key" });
            }
        }

        [HttpGet("dashboard")]
        public async Task<IActionResult> Dashboard(string key)
        {
            var result = await _apiKeyService.ValidateApiKeyAsync(key);
            
            if (!result.IsValid)
                return RedirectToAction("Index", "Home", new { error = result.Message });

            return View(result.ApiKeyInfo);
        }

        [HttpGet("info")]
        public async Task<IActionResult> GetInfo(string key)
        {
            var info = await _apiKeyService.GetApiKeyInfoAsync(key);
            
            if (info == null)
            {
                return Json(new { success = false, error = "API Key no encontrada" });
            }

            return Json(new { 
                success = true, 
                apiKey = info,
                remainingCredits = info.CreditsTotal - info.CreditsUsed,
                isDemo = info.KeyType == "demo"
            });
        }
    }
}