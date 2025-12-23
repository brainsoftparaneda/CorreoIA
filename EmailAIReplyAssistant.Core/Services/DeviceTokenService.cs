using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;
using EmailAIReplyAssistant.Models;
using System.Security.Cryptography;
using System.Text;

namespace EmailAIReplyAssistant.Core.Services
{
    public class DeviceTokenService : IDeviceTokenService
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IConfiguration _configuration;
        private readonly ILogger<DeviceTokenService> _logger;
        private const int DEFAULT_TOKEN_EXPIRATION_DAYS = 365; // 1 año
        private const int MAX_DEVICES_PER_API_KEY = 10; // Límite de dispositivos por API Key

        public DeviceTokenService(
            ApplicationDbContext dbContext,
            IConfiguration configuration,
            ILogger<DeviceTokenService> logger)
        {
            _dbContext = dbContext;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<DeviceTokenModel> GenerateDeviceTokenAsync(int apiKeyId, string deviceName, string deviceInfo, string ipAddress)
        {
            try
            {
                // PRIMERO: Verificar si ya existe un token activo para este dispositivo y API Key
                var existingTokens = await GetDeviceTokensAsync(apiKeyId);
                
                // Buscar token que coincida por dispositivo
                // Prioridad 1: Mismo nombre de dispositivo Y misma IP (coincidencia exacta)
                var matchingToken = existingTokens
                    .FirstOrDefault(t => t.IsActive && 
                                        t.ExpiresAt > DateTime.UtcNow &&
                                        t.DeviceName == deviceName &&
                                        t.IpAddress == ipAddress);
                
                // Prioridad 2: Mismo nombre de dispositivo (mismo computador, diferente red/IP)
                if (matchingToken == null)
                {
                    matchingToken = existingTokens
                        .FirstOrDefault(t => t.IsActive && 
                                            t.ExpiresAt > DateTime.UtcNow &&
                                            t.DeviceName == deviceName);
                }
                
                // Prioridad 3: Misma IP (mismo dispositivo, nombre detectado diferente)
                if (matchingToken == null && !string.IsNullOrEmpty(ipAddress) && ipAddress != "Unknown")
                {
                    matchingToken = existingTokens
                        .FirstOrDefault(t => t.IsActive && 
                                            t.ExpiresAt > DateTime.UtcNow &&
                                            t.IpAddress == ipAddress);
                }
                
                if (matchingToken != null)
                {
                    _logger.LogInformation("Token de dispositivo existente encontrado para dispositivo {DeviceName}, reutilizando: {Token}", 
                        deviceName, matchingToken.Token.Substring(0, Math.Min(20, matchingToken.Token.Length)) + "...");
                    
                    // Actualizar última vez usado
                    var tokenEntity = await _dbContext.DeviceTokens.FindAsync(matchingToken.Id);
                    if (tokenEntity != null)
                    {
                        tokenEntity.LastUsedAt = DateTime.UtcNow;
                        await _dbContext.SaveChangesAsync();
                    }
                    
                    return matchingToken;
                }
                
                // Verificar límite de dispositivos solo si vamos a crear uno nuevo
                if (await HasReachedDeviceLimitAsync(apiKeyId))
                {
                    throw new InvalidOperationException($"Se ha alcanzado el límite de {MAX_DEVICES_PER_API_KEY} dispositivos para esta API Key. Por favor, revoca un dispositivo existente.");
                }

                // Generar token único seguro solo si no existe uno válido
                var token = GenerateSecureToken();

                // Verificar que el token no exista (muy poco probable pero por seguridad)
                var existingToken = await _dbContext.DeviceTokens
                    .FirstOrDefaultAsync(dt => dt.Token == token);
                
                if (existingToken != null)
                {
                    // Si por alguna razón existe, generar otro
                    return await GenerateDeviceTokenAsync(apiKeyId, deviceName, deviceInfo, ipAddress);
                }

                var expirationDays = _configuration.GetValue<int>("DeviceTokenSettings:ExpirationDays", DEFAULT_TOKEN_EXPIRATION_DAYS);
                var expiresAt = DateTime.UtcNow.AddDays(expirationDays);

                var deviceToken = new DeviceToken
                {
                    ApiKeyId = apiKeyId,
                    Token = token,
                    DeviceName = deviceName,
                    DeviceInfo = deviceInfo,
                    IpAddress = ipAddress,
                    CreatedAt = DateTime.UtcNow,
                    LastUsedAt = DateTime.UtcNow,
                    ExpiresAt = expiresAt,
                    IsActive = true
                };

                _dbContext.DeviceTokens.Add(deviceToken);
                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("Token de dispositivo generado para API Key {ApiKeyId}: {Token}", apiKeyId, token);

                return MapToModel(deviceToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generando token de dispositivo para API Key {ApiKeyId}", apiKeyId);
                throw;
            }
        }

        public async Task<string?> ValidateDeviceTokenAsync(string token)
        {
            try
            {
                var deviceToken = await _dbContext.DeviceTokens
                    .Include(dt => dt.ApiKey)
                    .FirstOrDefaultAsync(dt => dt.Token == token);

                if (deviceToken == null)
                {
                    _logger.LogWarning("Token de dispositivo no encontrado: {Token}", token);
                    return null;
                }

                // Verificar si está activo
                if (!deviceToken.IsActive)
                {
                    _logger.LogWarning("Token de dispositivo revocado: {Token}", token);
                    return null;
                }

                // Verificar si está expirado
                if (deviceToken.ExpiresAt < DateTime.UtcNow)
                {
                    _logger.LogWarning("Token de dispositivo expirado: {Token}", token);
                    return null;
                }

                // Verificar que la API Key asociada esté activa
                if (deviceToken.ApiKey == null || !deviceToken.ApiKey.IsActive)
                {
                    _logger.LogWarning("API Key asociada al token no está activa: {Token}", token);
                    return null;
                }

                // Actualizar última vez usado
                deviceToken.LastUsedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();

                return deviceToken.ApiKey.Key;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validando token de dispositivo: {Token}", token);
                return null;
            }
        }

        public async Task<List<DeviceTokenModel>> GetDeviceTokensAsync(int apiKeyId)
        {
            try
            {
                var tokens = await _dbContext.DeviceTokens
                    .Include(dt => dt.ApiKey)
                    .Where(dt => dt.ApiKeyId == apiKeyId)
                    .OrderByDescending(dt => dt.LastUsedAt)
                    .ToListAsync();

                return tokens.Select(MapToModel).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo tokens de dispositivo para API Key {ApiKeyId}", apiKeyId);
                return new List<DeviceTokenModel>();
            }
        }

        public async Task<bool> RevokeDeviceTokenAsync(int tokenId)
        {
            try
            {
                var deviceToken = await _dbContext.DeviceTokens.FindAsync(tokenId);
                if (deviceToken == null)
                {
                    return false;
                }

                deviceToken.IsActive = false;
                deviceToken.RevokedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("Token de dispositivo revocado: {TokenId}", tokenId);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error revocando token de dispositivo: {TokenId}", tokenId);
                return false;
            }
        }

        public async Task<bool> RevokeAllDeviceTokensAsync(int apiKeyId)
        {
            try
            {
                var tokens = await _dbContext.DeviceTokens
                    .Where(dt => dt.ApiKeyId == apiKeyId && dt.IsActive)
                    .ToListAsync();

                foreach (var token in tokens)
                {
                    token.IsActive = false;
                    token.RevokedAt = DateTime.UtcNow;
                }

                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("Todos los tokens de dispositivo revocados para API Key {ApiKeyId}", apiKeyId);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error revocando todos los tokens de dispositivo para API Key {ApiKeyId}", apiKeyId);
                return false;
            }
        }

        public async Task<bool> RenewDeviceTokenAsync(string token)
        {
            try
            {
                var deviceToken = await _dbContext.DeviceTokens
                    .FirstOrDefaultAsync(dt => dt.Token == token);

                if (deviceToken == null || !deviceToken.IsActive)
                {
                    return false;
                }

                // Extender expiración
                var expirationDays = _configuration.GetValue<int>("DeviceTokenSettings:ExpirationDays", DEFAULT_TOKEN_EXPIRATION_DAYS);
                deviceToken.ExpiresAt = DateTime.UtcNow.AddDays(expirationDays);
                deviceToken.LastUsedAt = DateTime.UtcNow;

                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("Token de dispositivo renovado: {Token}", token);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error renovando token de dispositivo: {Token}", token);
                return false;
            }
        }

        public async Task<int> CleanupExpiredTokensAsync()
        {
            try
            {
                var expiredTokens = await _dbContext.DeviceTokens
                    .Where(dt => dt.ExpiresAt < DateTime.UtcNow || (!dt.IsActive && dt.RevokedAt.HasValue && dt.RevokedAt.Value < DateTime.UtcNow.AddDays(-30)))
                    .ToListAsync();

                var count = expiredTokens.Count;
                _dbContext.DeviceTokens.RemoveRange(expiredTokens);
                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("Limpiados {Count} tokens de dispositivo expirados o revocados antiguos", count);
                return count;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error limpiando tokens de dispositivo expirados");
                return 0;
            }
        }

        public async Task<bool> HasReachedDeviceLimitAsync(int apiKeyId)
        {
            try
            {
                var activeTokensCount = await _dbContext.DeviceTokens
                    .CountAsync(dt => dt.ApiKeyId == apiKeyId && dt.IsActive && dt.ExpiresAt > DateTime.UtcNow);

                var maxDevices = _configuration.GetValue<int>("DeviceTokenSettings:MaxDevicesPerApiKey", MAX_DEVICES_PER_API_KEY);
                return activeTokensCount >= maxDevices;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error verificando límite de dispositivos para API Key {ApiKeyId}", apiKeyId);
                return true; // Por seguridad, asumir que se alcanzó el límite si hay error
            }
        }

        public async Task<DeviceTokenModel?> GetDeviceTokenInfoAsync(string token)
        {
            try
            {
                var deviceToken = await _dbContext.DeviceTokens
                    .Include(dt => dt.ApiKey)
                    .FirstOrDefaultAsync(dt => dt.Token == token);

                return deviceToken != null ? MapToModel(deviceToken) : null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo información de token de dispositivo: {Token}", token);
                return null;
            }
        }

        private string GenerateSecureToken()
        {
            // Generar token seguro de 64 caracteres
            using (var rng = RandomNumberGenerator.Create())
            {
                var bytes = new byte[48]; // 48 bytes = 64 caracteres en base64
                rng.GetBytes(bytes);
                var token = Convert.ToBase64String(bytes)
                    .Replace("+", "-")
                    .Replace("/", "_")
                    .Replace("=", "");
                
                return $"DEV-{token}";
            }
        }

        private DeviceTokenModel MapToModel(DeviceToken entity)
        {
            return new DeviceTokenModel
            {
                Id = entity.Id,
                ApiKeyId = entity.ApiKeyId,
                Token = entity.Token,
                DeviceName = entity.DeviceName,
                DeviceInfo = entity.DeviceInfo,
                IpAddress = entity.IpAddress,
                CreatedAt = entity.CreatedAt,
                LastUsedAt = entity.LastUsedAt,
                ExpiresAt = entity.ExpiresAt,
                IsActive = entity.IsActive,
                RevokedAt = entity.RevokedAt,
                ApiKey = entity.ApiKey?.Key
            };
        }
    }
}

