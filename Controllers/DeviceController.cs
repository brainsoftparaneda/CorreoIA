using EmailAIReplyAssistant.Models;
using EmailAIReplyAssistant.Core.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using EmailAIReplyAssistant.Data;

namespace EmailAIReplyAssistant.Controllers
{
    [Route("api/device")]
    public class DeviceController : Controller
    {
        private readonly IDeviceTokenService _deviceTokenService;
        private readonly ApiKeyService _apiKeyService;
        private readonly IApiKeyStorageService _apiKeyStorageService;
        private readonly ILogger<DeviceController> _logger;

        public DeviceController(
            IDeviceTokenService deviceTokenService,
            ApiKeyService apiKeyService,
            IApiKeyStorageService apiKeyStorageService,
            ILogger<DeviceController> logger)
        {
            _deviceTokenService = deviceTokenService;
            _apiKeyService = apiKeyService;
            _apiKeyStorageService = apiKeyStorageService;
            _logger = logger;
        }

        /// <summary>
        /// Obtiene todos los dispositivos asociados a la API Key actual
        /// </summary>
        [HttpGet("list")]
        public async Task<IActionResult> GetDevices()
        {
            try
            {
                var apiKey = _apiKeyStorageService.GetSavedApiKey(HttpContext);
                if (string.IsNullOrEmpty(apiKey))
                {
                    return Json(new { success = false, error = "API Key no encontrada" });
                }

                var apiKeyInfo = await _apiKeyService.GetApiKeyInfoAsync(apiKey);
                if (apiKeyInfo == null)
                {
                    return Json(new { success = false, error = "API Key inválida" });
                }

                // Obtener ApiKeyId desde la base de datos
                var dbContext = HttpContext.RequestServices.GetRequiredService<Data.ApplicationDbContext>();
                var apiKeyEntity = await dbContext.ApiKeys
                    .FirstOrDefaultAsync(k => k.Key == apiKey);

                if (apiKeyEntity == null)
                {
                    return Json(new { success = false, error = "API Key no encontrada en base de datos" });
                }

                var devices = await _deviceTokenService.GetDeviceTokensAsync(apiKeyEntity.Id);
                
                return Json(new { success = true, devices });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo dispositivos");
                return Json(new { success = false, error = "Error al obtener dispositivos" });
            }
        }

        /// <summary>
        /// Registra el dispositivo actual y genera un token persistente
        /// </summary>
        [HttpPost("register")]
        public async Task<IActionResult> RegisterDevice([FromBody] RegisterDeviceRequest request)
        {
            try
            {
                var apiKey = _apiKeyStorageService.GetSavedApiKey(HttpContext);
                if (string.IsNullOrEmpty(apiKey))
                {
                    return Json(new { success = false, error = "API Key no encontrada" });
                }

                // Obtener ApiKeyId desde la base de datos
                var dbContext = HttpContext.RequestServices.GetRequiredService<Data.ApplicationDbContext>();
                var apiKeyEntity = await dbContext.ApiKeys
                    .FirstOrDefaultAsync(k => k.Key == apiKey);

                if (apiKeyEntity == null)
                {
                    return Json(new { success = false, error = "API Key no encontrada en base de datos" });
                }

                var deviceName = request.DeviceName ?? GetDeviceName(HttpContext);
                var deviceInfo = GetDeviceInfo(HttpContext);
                var ipAddress = GetClientIpAddress(HttpContext);

                var deviceToken = await _deviceTokenService.GenerateDeviceTokenAsync(
                    apiKeyEntity.Id,
                    deviceName,
                    deviceInfo,
                    ipAddress);

                // Guardar token en cookie
                await _apiKeyStorageService.SaveApiKeyAsDeviceTokenAsync(apiKey, HttpContext);

                return Json(new { 
                    success = true, 
                    deviceToken = deviceToken.Token,
                    message = "Dispositivo registrado exitosamente" 
                });
            }
            catch (InvalidOperationException ex)
            {
                return Json(new { success = false, error = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error registrando dispositivo");
                return Json(new { success = false, error = "Error al registrar dispositivo" });
            }
        }

        /// <summary>
        /// Revoca un dispositivo específico
        /// </summary>
        [HttpPost("revoke/{tokenId}")]
        public async Task<IActionResult> RevokeDevice(int tokenId)
        {
            try
            {
                var apiKey = _apiKeyStorageService.GetSavedApiKey(HttpContext);
                if (string.IsNullOrEmpty(apiKey))
                {
                    return Json(new { success = false, error = "API Key no encontrada" });
                }

                var revoked = await _deviceTokenService.RevokeDeviceTokenAsync(tokenId);
                if (!revoked)
                {
                    return Json(new { success = false, error = "No se pudo revocar el dispositivo" });
                }

                return Json(new { success = true, message = "Dispositivo revocado exitosamente" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error revocando dispositivo");
                return Json(new { success = false, error = "Error al revocar dispositivo" });
            }
        }

        /// <summary>
        /// Limpia tokens duplicados o expirados para la API Key actual
        /// </summary>
        [HttpPost("cleanup")]
        public async Task<IActionResult> CleanupTokens()
        {
            try
            {
                var apiKey = _apiKeyStorageService.GetSavedApiKey(HttpContext);
                if (string.IsNullOrEmpty(apiKey))
                {
                    return Json(new { success = false, error = "API Key no encontrada" });
                }

                // Obtener ApiKeyId desde la base de datos
                var dbContext = HttpContext.RequestServices.GetRequiredService<Data.ApplicationDbContext>();
                var apiKeyEntity = await dbContext.ApiKeys
                    .FirstOrDefaultAsync(k => k.Key == apiKey);

                if (apiKeyEntity == null)
                {
                    return Json(new { success = false, error = "API Key no encontrada en base de datos" });
                }

                // Limpiar tokens expirados
                var cleanedCount = await _deviceTokenService.CleanupExpiredTokensAsync();
                
                // Obtener tokens activos para esta API Key
                var activeTokens = await _deviceTokenService.GetDeviceTokensAsync(apiKeyEntity.Id);
                
                // Identificar tokens duplicados (mismo dispositivo)
                var deviceGroups = activeTokens
                    .Where(t => t.IsActive && t.ExpiresAt > DateTime.UtcNow)
                    .GroupBy(t => new { t.DeviceName, t.IpAddress })
                    .Where(g => g.Count() > 1)
                    .ToList();
                
                int revokedDuplicates = 0;
                foreach (var group in deviceGroups)
                {
                    // Mantener el más reciente, revocar los demás
                    var tokensToRevoke = group.OrderByDescending(t => t.LastUsedAt).Skip(1);
                    foreach (var token in tokensToRevoke)
                    {
                        await _deviceTokenService.RevokeDeviceTokenAsync(token.Id);
                        revokedDuplicates++;
                    }
                }

                return Json(new { 
                    success = true, 
                    message = $"Limpieza completada: {cleanedCount} tokens expirados eliminados, {revokedDuplicates} duplicados revocados",
                    expiredRemoved = cleanedCount,
                    duplicatesRevoked = revokedDuplicates
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error limpiando tokens");
                return Json(new { success = false, error = "Error al limpiar tokens" });
            }
        }

        /// <summary>
        /// Revoca todos los dispositivos excepto el actual
        /// </summary>
        [HttpPost("revoke-all")]
        public async Task<IActionResult> RevokeAllDevices()
        {
            try
            {
                var apiKey = _apiKeyStorageService.GetSavedApiKey(HttpContext);
                if (string.IsNullOrEmpty(apiKey))
                {
                    return Json(new { success = false, error = "API Key no encontrada" });
                }

                // Obtener ApiKeyId desde la base de datos
                var dbContext = HttpContext.RequestServices.GetRequiredService<Data.ApplicationDbContext>();
                var apiKeyEntity = await dbContext.ApiKeys
                    .FirstOrDefaultAsync(k => k.Key == apiKey);

                if (apiKeyEntity == null)
                {
                    return Json(new { success = false, error = "API Key no encontrada en base de datos" });
                }

                // Obtener token actual del dispositivo
                var currentDeviceToken = HttpContext.Request.Cookies["DeviceToken"];
                
                // Obtener todos los dispositivos
                var devices = await _deviceTokenService.GetDeviceTokensAsync(apiKeyEntity.Id);
                
                // Revocar todos excepto el actual
                foreach (var device in devices)
                {
                    if (device.Token != currentDeviceToken)
                    {
                        await _deviceTokenService.RevokeDeviceTokenAsync(device.Id);
                    }
                }

                return Json(new { success = true, message = "Todos los dispositivos han sido revocados excepto el actual" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error revocando todos los dispositivos");
                return Json(new { success = false, error = "Error al revocar dispositivos" });
            }
        }

        private string GetDeviceName(HttpContext httpContext)
        {
            var userAgent = httpContext.Request.Headers["User-Agent"].ToString();
            
            if (userAgent.Contains("Windows"))
                return "Windows PC";
            if (userAgent.Contains("Mac"))
                return "Mac";
            if (userAgent.Contains("Linux"))
                return "Linux PC";
            if (userAgent.Contains("Android"))
                return "Android Device";
            if (userAgent.Contains("iPhone") || userAgent.Contains("iPad"))
                return "iOS Device";
            
            return "Unknown Device";
        }

        private string GetDeviceInfo(HttpContext httpContext)
        {
            return httpContext.Request.Headers["User-Agent"].ToString();
        }

        private string GetClientIpAddress(HttpContext httpContext)
        {
            var ipAddress = httpContext.Request.Headers["X-Forwarded-For"].FirstOrDefault();
            if (string.IsNullOrEmpty(ipAddress))
            {
                ipAddress = httpContext.Request.Headers["X-Real-IP"].FirstOrDefault();
            }
            if (string.IsNullOrEmpty(ipAddress))
            {
                ipAddress = httpContext.Connection.RemoteIpAddress?.ToString();
            }
            
            return ipAddress ?? "Unknown";
        }
    }

    public class RegisterDeviceRequest
    {
        public string? DeviceName { get; set; }
    }
}

