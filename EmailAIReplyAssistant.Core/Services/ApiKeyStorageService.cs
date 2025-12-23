using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using EmailAIReplyAssistant.Data;

namespace EmailAIReplyAssistant.Core.Services
{
    public interface IApiKeyStorageService
    {
        void SaveApiKey(string apiKey, HttpContext httpContext);
        string? GetSavedApiKey(HttpContext httpContext);
        void ClearApiKey(HttpContext httpContext);
        bool HasSavedApiKey(HttpContext httpContext);
        Task<string?> GetApiKeyFromDeviceTokenAsync(HttpContext httpContext);
        Task<string?> SaveApiKeyAsDeviceTokenAsync(string apiKey, HttpContext httpContext);
    }

    public class ApiKeyStorageService : IApiKeyStorageService
    {
        private const string SESSION_KEY = "SavedApiKey";
        private const string DEVICE_TOKEN_COOKIE = "DeviceToken";
        private readonly IDeviceTokenService? _deviceTokenService;
        private readonly IHttpContextAccessor? _httpContextAccessor;

        public ApiKeyStorageService(
            IDeviceTokenService? deviceTokenService = null,
            IHttpContextAccessor? httpContextAccessor = null)
        {
            _deviceTokenService = deviceTokenService;
            _httpContextAccessor = httpContextAccessor;
        }

        public void SaveApiKey(string apiKey, HttpContext httpContext)
        {
            if (string.IsNullOrWhiteSpace(apiKey))
                return;

            // Guardar en sesión
            httpContext.Session.SetString(SESSION_KEY, apiKey);
        }

        public string? GetSavedApiKey(HttpContext httpContext)
        {
            // Primero intentar obtener de la sesión
            var sessionKey = httpContext.Session.GetString(SESSION_KEY);
            if (!string.IsNullOrWhiteSpace(sessionKey))
            {
                return sessionKey;
            }

            // Si no hay en sesión, intentar obtener del token de dispositivo
            var deviceTokenApiKey = GetApiKeyFromDeviceTokenAsync(httpContext).GetAwaiter().GetResult();
            if (!string.IsNullOrWhiteSpace(deviceTokenApiKey))
            {
                // Guardar en sesión para futuras peticiones
                SaveApiKey(deviceTokenApiKey, httpContext);
                return deviceTokenApiKey;
            }

            return null;
        }

        public async Task<string?> GetApiKeyFromDeviceTokenAsync(HttpContext httpContext)
        {
            try
            {
                // Usar UserSessionService en lugar de DeviceTokenService directamente
                var userSessionService = httpContext.RequestServices.GetService<IUserSessionService>();
                if (userSessionService == null)
                    return null;

                // Intentar obtener token de dispositivo de cookies (nombre correcto: device_token)
                var deviceToken = httpContext.Request.Cookies["device_token"] ?? 
                                 httpContext.Request.Headers["X-Device-Token"].ToString();
                
                if (string.IsNullOrWhiteSpace(deviceToken))
                    return null;

                // Validar token y obtener API Key desde UserSession
                var apiKey = await userSessionService.ValidateDeviceTokenAsync(deviceToken);
            
                if (!string.IsNullOrWhiteSpace(apiKey))
                {
                    // Actualizar última vez usado
                    await userSessionService.UpdateLastUsedAsync(deviceToken);
                    return apiKey;
                }
            }
            catch (Exception)
            {
                // Silenciar errores y retornar null
            }
            
            return null;
        }

        public async Task<string?> SaveApiKeyAsDeviceTokenAsync(string apiKey, HttpContext httpContext)
        {
            if (_deviceTokenService == null || string.IsNullOrWhiteSpace(apiKey))
                return null;

            try
            {
                // PRIMERO: Verificar si ya existe un device token válido para esta API Key
                var existingDeviceToken = httpContext.Request.Cookies[DEVICE_TOKEN_COOKIE];
                if (!string.IsNullOrWhiteSpace(existingDeviceToken))
                {
                    // Validar el token existente
                    var existingApiKey = await _deviceTokenService.ValidateDeviceTokenAsync(existingDeviceToken);
                    if (!string.IsNullOrWhiteSpace(existingApiKey) && existingApiKey == apiKey)
                    {
                        // El token existente es válido y corresponde a la misma API Key
                        var logger = httpContext.RequestServices.GetService<ILogger<ApiKeyStorageService>>();
                        logger?.LogInformation("Device token existente es válido, reutilizando: {Token}", existingDeviceToken.Substring(0, Math.Min(20, existingDeviceToken.Length)) + "...");
                        
                        // Renovar el token si está habilitado
                        var config = httpContext.RequestServices.GetService<IConfiguration>();
                        if (config?.GetValue<bool>("DeviceTokenSettings:EnableAutoRenewal", true) == true)
                        {
                            await _deviceTokenService.RenewDeviceTokenAsync(existingDeviceToken);
                        }
                        
                        return existingDeviceToken;
                    }
                    else
                    {
                        // El token existente es inválido o corresponde a otra API Key, eliminarlo
                        httpContext.Response.Cookies.Delete(DEVICE_TOKEN_COOKIE);
                    }
                }

                // Si no hay token válido, generar uno nuevo
                // Obtener ApiKeyId desde la base de datos
                var dbContext = httpContext.RequestServices.GetRequiredService<Data.ApplicationDbContext>();
                var apiKeyEntity = await dbContext.ApiKeys
                    .FirstOrDefaultAsync(k => k.Key == apiKey);

                if (apiKeyEntity == null)
                {
                    var logger = httpContext.RequestServices.GetService<ILogger<ApiKeyStorageService>>();
                    logger?.LogWarning("API Key no encontrada en BD para crear device token: {ApiKey}", apiKey?.Substring(0, Math.Min(15, apiKey?.Length ?? 0)) + "...");
                    return null;
                }

                // Verificar si ya existe un device token activo para esta API Key y dispositivo
                var deviceName = GetDeviceName(httpContext);
                var deviceInfo = GetDeviceInfo(httpContext);
                var ipAddress = GetClientIpAddress(httpContext);
                
                var existingTokens = await _deviceTokenService.GetDeviceTokensAsync(apiKeyEntity.Id);
                
                // Buscar token que coincida por dispositivo (más flexible: mismo nombre de dispositivo, no requiere IP exacta)
                // Esto permite reutilizar tokens aunque cambie la IP (mismo computador, diferente red)
                var matchingToken = existingTokens
                    .FirstOrDefault(t => t.IsActive && 
                                        t.ExpiresAt > DateTime.UtcNow &&
                                        t.DeviceName == deviceName);
                
                // Si no hay coincidencia exacta por nombre, buscar por IP (mismo dispositivo, diferente nombre detectado)
                if (matchingToken == null && !string.IsNullOrEmpty(ipAddress) && ipAddress != "Unknown")
                {
                    matchingToken = existingTokens
                        .FirstOrDefault(t => t.IsActive && 
                                            t.ExpiresAt > DateTime.UtcNow &&
                                            t.IpAddress == ipAddress);
                }
                
                // Si aún no hay coincidencia, buscar cualquier token activo reciente para esta API Key (último usado)
                if (matchingToken == null)
                {
                    matchingToken = existingTokens
                        .Where(t => t.IsActive && t.ExpiresAt > DateTime.UtcNow)
                        .OrderByDescending(t => t.LastUsedAt)
                        .FirstOrDefault();
                }
                
                if (matchingToken != null)
                {
                    // Reutilizar token existente
                    var logger = httpContext.RequestServices.GetService<ILogger<ApiKeyStorageService>>();
                    logger?.LogInformation("Reutilizando device token existente para dispositivo: {DeviceName}", deviceName);
                    
                    // Guardar token en cookie
                    var config = httpContext.RequestServices.GetService<IConfiguration>();
                    var isDevelopment = config?.GetValue<string>("ASPNETCORE_ENVIRONMENT") == "Development" ||
                                      httpContext.Request.Scheme == "http";
                    
                    var cookieOptions = new CookieOptions
                    {
                        HttpOnly = true,
                        Secure = !isDevelopment, // Solo HTTPS en producción
                        SameSite = SameSiteMode.Lax,
                        Expires = matchingToken.ExpiresAt,
                        Path = "/"
                    };

                    httpContext.Response.Cookies.Append(DEVICE_TOKEN_COOKIE, matchingToken.Token, cookieOptions);
                    
                    // Renovar si está habilitado
                    if (config?.GetValue<bool>("DeviceTokenSettings:EnableAutoRenewal", true) == true)
                    {
                        await _deviceTokenService.RenewDeviceTokenAsync(matchingToken.Token);
                    }
                    
                    return matchingToken.Token;
                }

                // Generar nuevo token de dispositivo solo si no existe uno válido
                var deviceTokenModel = await _deviceTokenService.GenerateDeviceTokenAsync(
                    apiKeyEntity.Id,
                    deviceName,
                    deviceInfo,
                    ipAddress);

                var logger2 = httpContext.RequestServices.GetService<ILogger<ApiKeyStorageService>>();
                logger2?.LogInformation("Nuevo device token generado para dispositivo: {DeviceName}", deviceName);

                // Guardar token en cookie (persistente, expira en 1 año)
                var configForCookie = httpContext.RequestServices.GetService<IConfiguration>();
                var isDevForCookie = configForCookie?.GetValue<string>("ASPNETCORE_ENVIRONMENT") == "Development" ||
                                    httpContext.Request.Scheme == "http";
                
                var newCookieOptions = new CookieOptions
                {
                    HttpOnly = true,
                    Secure = !isDevForCookie, // Solo HTTPS en producción
                    SameSite = SameSiteMode.Lax,
                    Expires = deviceTokenModel.ExpiresAt,
                    Path = "/"
                };

                httpContext.Response.Cookies.Append(DEVICE_TOKEN_COOKIE, deviceTokenModel.Token, newCookieOptions);

                // También guardar en sesión
                SaveApiKey(apiKey, httpContext);

                return deviceTokenModel.Token;
            }
            catch (Exception ex)
            {
                var logger = httpContext.RequestServices.GetService<ILogger<ApiKeyStorageService>>();
                logger?.LogError(ex, "Error guardando API Key como token de dispositivo");
                return null;
            }
        }

        public void ClearApiKey(HttpContext httpContext)
        {
            httpContext.Session.Remove(SESSION_KEY);
            
            // Eliminar cookie de token de dispositivo
            if (httpContext.Request.Cookies.ContainsKey(DEVICE_TOKEN_COOKIE))
            {
                httpContext.Response.Cookies.Delete(DEVICE_TOKEN_COOKIE);
            }
        }

        public bool HasSavedApiKey(HttpContext httpContext)
        {
            return !string.IsNullOrWhiteSpace(GetSavedApiKey(httpContext));
        }

        private string GetDeviceName(HttpContext httpContext)
        {
            var userAgent = httpContext.Request.Headers["User-Agent"].ToString();
            
            // Intentar detectar el sistema operativo y navegador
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
            // Intentar obtener IP real (considerando proxies)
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
}
