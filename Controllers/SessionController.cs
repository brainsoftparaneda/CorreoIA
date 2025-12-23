using Microsoft.AspNetCore.Mvc;
using EmailAIReplyAssistant.Core.Services;
using System.Security.Cryptography;
using System.Text;

namespace EmailAIReplyAssistant.Controllers
{
    [Route("api/session")]
    public class SessionController : Controller
    {
        private readonly IUserSessionService _sessionService;
        private readonly ApiKeyService _apiKeyService;
        private readonly ILogger<SessionController> _logger;

        public SessionController(
            IUserSessionService sessionService,
            ApiKeyService apiKeyService,
            ILogger<SessionController> logger)
        {
            _sessionService = sessionService;
            _apiKeyService = apiKeyService;
            _logger = logger;
        }

        /// <summary>
        /// Autentica con una API Key y crea/reutiliza una sesión
        /// </summary>
        [HttpPost("authenticate")]
        public async Task<IActionResult> AuthenticateWithKey([FromBody] AuthenticateRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.Key))
                {
                    return Json(new { success = false, error = "API Key es requerida" });
                }

                // Validar KEY y consumos disponibles
                var validation = _apiKeyService.ValidateApiKey(request.Key);
                if (!validation.IsValid)
                {
                    return Json(new { 
                        success = false, 
                        error = validation.Message,
                        requiresPurchase = validation.RequiresPurchase 
                    });
                }

                // Generar o reutilizar device token
                string deviceToken;
                if (!string.IsNullOrWhiteSpace(request.DeviceToken))
                {
                    // Validar token existente
                    var existingApiKey = await _sessionService.ValidateDeviceTokenAsync(request.DeviceToken);
                    if (existingApiKey == request.Key)
                    {
                        // Token válido y corresponde a la misma KEY, reutilizar
                        deviceToken = request.DeviceToken;
                        await _sessionService.UpdateLastUsedAsync(deviceToken);
                        _logger.LogInformation("Device token reutilizado: {Token}", deviceToken.Substring(0, Math.Min(20, deviceToken.Length)) + "...");
                    }
                    else
                    {
                        // Token inválido o corresponde a otra KEY, generar nuevo
                        deviceToken = GenerateDeviceToken();
                    }
                }
                else
                {
                    // Generar nuevo device token
                    deviceToken = GenerateDeviceToken();
                }

                // Crear o reutilizar sesión
                var session = await _sessionService.CreateOrReuseSessionAsync(
                    request.Key,
                    deviceToken,
                    request.DeviceFingerprint,
                    request.BrowserInfo,
                    expirationDays: 30
                );

                return Json(new { 
                    success = true, 
                    deviceToken = session.DeviceToken,
                    expiresAt = session.ExpiresAt,
                    message = "Autenticación exitosa"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error autenticando con KEY");
                return Json(new { success = false, error = "Error al autenticar" });
            }
        }

        /// <summary>
        /// Valida una API Key antes de crear sesión
        /// </summary>
        [HttpPost("validate-key")]
        public IActionResult ValidateKey([FromBody] ValidateKeyRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.Key))
                {
                    return Json(new { success = false, error = "API Key es requerida" });
                }

                var validation = _apiKeyService.ValidateApiKey(request.Key);
                return Json(new { 
                    success = validation.IsValid, 
                    message = validation.Message,
                    requiresPurchase = validation.RequiresPurchase
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validando KEY");
                return Json(new { success = false, error = "Error al validar KEY" });
            }
        }

        /// <summary>
        /// Valida un device token y restaura la sesión
        /// </summary>
        [HttpPost("validate")]
        public async Task<IActionResult> ValidateDeviceToken([FromBody] ValidateTokenRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.DeviceToken))
                {
                    return Json(new { success = false, error = "Device token es requerido" });
                }

                var apiKey = await _sessionService.ValidateDeviceTokenAsync(request.DeviceToken);
                if (string.IsNullOrEmpty(apiKey))
                {
                    return Json(new { success = false, error = "Token inválido o expirado" });
                }

                var session = await _sessionService.GetSessionByDeviceTokenAsync(request.DeviceToken);
                if (session == null)
                {
                    return Json(new { success = false, error = "Sesión no encontrada" });
                }

                return Json(new { 
                    success = true, 
                    apiKey = apiKey,
                    expiresAt = session.ExpiresAt,
                    lastUsed = session.LastUsed
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validando device token");
                return Json(new { success = false, error = "Error al validar token" });
            }
        }

        /// <summary>
        /// Revoca una sesión
        /// </summary>
        [HttpPost("revoke")]
        public async Task<IActionResult> RevokeSession([FromBody] RevokeSessionRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.DeviceToken))
                {
                    return Json(new { success = false, error = "Device token es requerido" });
                }

                var revoked = await _sessionService.RevokeSessionAsync(request.DeviceToken);
                if (!revoked)
                {
                    return Json(new { success = false, error = "No se pudo revocar la sesión" });
                }

                return Json(new { success = true, message = "Sesión revocada exitosamente" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error revocando sesión");
                return Json(new { success = false, error = "Error al revocar sesión" });
            }
        }

        private string GenerateDeviceToken()
        {
            using (var rng = RandomNumberGenerator.Create())
            {
                var bytes = new byte[48];
                rng.GetBytes(bytes);
                var token = Convert.ToBase64String(bytes)
                    .Replace("+", "-")
                    .Replace("/", "_")
                    .Replace("=", "");
                
                return $"SESS-{token}";
            }
        }
    }

    public class AuthenticateRequest
    {
        public string Key { get; set; } = string.Empty;
        public string? DeviceToken { get; set; }
        public string? DeviceFingerprint { get; set; }
        public string? BrowserInfo { get; set; }
    }

    public class ValidateTokenRequest
    {
        public string DeviceToken { get; set; } = string.Empty;
    }

    public class RevokeSessionRequest
    {
        public string DeviceToken { get; set; } = string.Empty;
    }

    public class ValidateKeyRequest
    {
        public string Key { get; set; } = string.Empty;
    }
}

