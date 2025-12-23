using Microsoft.AspNetCore.Mvc;
using EmailAIReplyAssistant.Core.Services;
using EmailAIReplyAssistant.Models;
using EmailAIReplyAssistant.Data.Models;

namespace EmailAIReplyAssistant.Controllers
{
    [Route("integrations")]
    public class IntegrationController : Controller
    {
        private readonly IIntegrationService _integrationService;
        private readonly ILogger<IntegrationController> _logger;

        public IntegrationController(
            IIntegrationService integrationService,
            ILogger<IntegrationController> logger)
        {
            _integrationService = integrationService;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth", new { returnUrl = "/integrations" });
            }

            try
            {
                var catalog = await _integrationService.GetAvailableIntegrationsAsync();
                var integrations = await _integrationService.GetUserIntegrationsAsync(int.Parse(userId));
                
                ViewBag.Catalog = catalog;
                ViewBag.Integrations = integrations;
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cargando integraciones");
                ViewBag.Error = "Error al cargar las integraciones";
                return View();
            }
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> Details(string id)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth");
            }

            try
            {
                var integration = await _integrationService.GetIntegrationAsync(int.Parse(userId), id);
                if (integration == null)
                {
                    return RedirectToAction("Index");
                }

                var logs = await _integrationService.GetIntegrationLogsAsync(int.Parse(userId), id);
                ViewBag.Integration = integration;
                ViewBag.Logs = logs;
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cargando detalles de integración");
                return RedirectToAction("Index");
            }
        }

        [HttpGet("oauth/{integrationType}")]
        public async Task<IActionResult> OAuth(string integrationType)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth");
            }

            try
            {
                var oauthUrl = await _integrationService.GetOAuthUrlAsync(int.Parse(userId), integrationType);
                return Redirect(oauthUrl);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo URL OAuth");
                return RedirectToAction("Index", new { error = "Error al iniciar OAuth" });
            }
        }

        [HttpGet("oauth/callback")]
        public async Task<IActionResult> OAuthCallback([FromQuery] string type, [FromQuery] string code, [FromQuery] string? state, [FromQuery] string? error)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth");
            }

            if (!string.IsNullOrEmpty(error))
            {
                return RedirectToAction("Index", new { error = $"Error en OAuth: {error}" });
            }

            try
            {
                var success = await _integrationService.HandleOAuthCallbackAsync(int.Parse(userId), type, code, state);
                if (success)
                {
                    return RedirectToAction("Index", new { success = true, message = "Integración configurada exitosamente" });
                }
                else
                {
                    return RedirectToAction("Index", new { error = "Error al configurar la integración" });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en callback OAuth");
                return RedirectToAction("Index", new { error = "Error al procesar la autorización" });
            }
        }

        [HttpPost("api/integrations")]
        public async Task<IActionResult> CreateIntegrationApi([FromBody] CreateIntegrationRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var integration = await _integrationService.CreateIntegrationAsync(int.Parse(userId), request);
                return Ok(new { success = true, integration });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creando integración");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPut("api/integrations/{id}")]
        public async Task<IActionResult> UpdateIntegrationApi(string id, [FromBody] UpdateIntegrationRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                request.Id = id;
                var integration = await _integrationService.UpdateIntegrationAsync(int.Parse(userId), request);
                return Ok(new { success = true, integration });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando integración");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpDelete("api/integrations/{id}")]
        public async Task<IActionResult> DeleteIntegrationApi(string id)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var success = await _integrationService.DeleteIntegrationAsync(int.Parse(userId), id);
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando integración");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/integrations/{id}/activate")]
        public async Task<IActionResult> ActivateIntegrationApi(string id)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var success = await _integrationService.ActivateIntegrationAsync(int.Parse(userId), id);
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error activando integración");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/integrations/{id}/deactivate")]
        public async Task<IActionResult> DeactivateIntegrationApi(string id)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var success = await _integrationService.DeactivateIntegrationAsync(int.Parse(userId), id);
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error desactivando integración");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/integrations/{id}/test")]
        public async Task<IActionResult> TestConnectionApi(string id)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var success = await _integrationService.TestConnectionAsync(int.Parse(userId), id);
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error probando conexión");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/integrations/{id}/sync")]
        public async Task<IActionResult> SyncIntegrationApi(string id, [FromBody] SyncRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                request.IntegrationId = id;
                var success = await _integrationService.SyncIntegrationAsync(int.Parse(userId), request);
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sincronizando integración");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/webhooks")]
        public async Task<IActionResult> CreateWebhookApi([FromBody] WebhookRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var success = await _integrationService.CreateWebhookAsync(int.Parse(userId), request);
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creando webhook");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpDelete("api/webhooks/{id}")]
        public async Task<IActionResult> DeleteWebhookApi(int id)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var success = await _integrationService.DeleteWebhookAsync(int.Parse(userId), id);
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando webhook");
                return StatusCode(500, new { error = ex.Message });
            }
        }
    }
}

