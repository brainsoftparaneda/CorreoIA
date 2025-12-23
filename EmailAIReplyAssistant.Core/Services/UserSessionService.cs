using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;
using EmailAIReplyAssistant.Models;
using System.Security.Cryptography;

namespace EmailAIReplyAssistant.Core.Services
{
    public class UserSessionService : IUserSessionService
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<UserSessionService> _logger;

        public UserSessionService(
            ApplicationDbContext dbContext,
            ILogger<UserSessionService> logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        public async Task<UserSessionModel> CreateOrReuseSessionAsync(string userKey, string deviceToken, string? deviceFingerprint, string? browserInfo, int expirationDays = 30)
        {
            try
            {
                // Buscar sesión existente por device token
                var existingSession = await _dbContext.UserSessions
                    .FirstOrDefaultAsync(s => s.DeviceToken == deviceToken && s.IsActive);

                if (existingSession != null)
                {
                    // Verificar si la sesión expiró
                    if (existingSession.ExpiresAt > DateTime.UtcNow)
                    {
                        // Reutilizar sesión existente
                        if (existingSession.UserKey != userKey)
                        {
                            // Actualizar la API Key si cambió
                            existingSession.UserKey = userKey;
                            var existingApiKeyEntity = await _dbContext.ApiKeys.FirstOrDefaultAsync(k => k.Key == userKey);
                            existingSession.ApiKeyId = existingApiKeyEntity?.Id;
                        }
                        
                        existingSession.LastUsed = DateTime.UtcNow;
                        existingSession.DeviceFingerprint = deviceFingerprint ?? existingSession.DeviceFingerprint;
                        existingSession.BrowserInfo = browserInfo ?? existingSession.BrowserInfo;
                        
                        await _dbContext.SaveChangesAsync();
                        
                        _logger.LogInformation("Sesión existente reutilizada para device token: {Token}", deviceToken.Substring(0, Math.Min(20, deviceToken.Length)) + "...");
                        
                        return MapToModel(existingSession);
                    }
                    else
                    {
                        // Sesión expirada, marcar como inactiva
                        existingSession.IsActive = false;
                    }
                }

                // Buscar API Key en la base de datos
                var newApiKeyEntity = await _dbContext.ApiKeys.FirstOrDefaultAsync(k => k.Key == userKey);
                if (newApiKeyEntity == null)
                {
                    throw new InvalidOperationException($"API Key no encontrada: {userKey}");
                }

                // Crear nueva sesión
                var expiresAt = DateTime.UtcNow.AddDays(expirationDays);
                var newSession = new UserSession
                {
                    UserKey = userKey,
                    DeviceToken = deviceToken,
                    DeviceFingerprint = deviceFingerprint,
                    BrowserInfo = browserInfo,
                    ApiKeyId = newApiKeyEntity.Id,
                    CreatedAt = DateTime.UtcNow,
                    LastUsed = DateTime.UtcNow,
                    ExpiresAt = expiresAt,
                    IsActive = true
                };

                _dbContext.UserSessions.Add(newSession);
                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("Nueva sesión creada para API Key: {ApiKey}", userKey.Substring(0, Math.Min(15, userKey.Length)) + "...");

                return MapToModel(newSession);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creando/reutilizando sesión para API Key: {ApiKey}", userKey);
                throw;
            }
        }

        public async Task<string?> ValidateDeviceTokenAsync(string deviceToken)
        {
            try
            {
                var session = await _dbContext.UserSessions
                    .FirstOrDefaultAsync(s => s.DeviceToken == deviceToken && 
                                             s.IsActive && 
                                             s.ExpiresAt > DateTime.UtcNow);

                if (session != null)
                {
                    // Actualizar última vez usado
                    session.LastUsed = DateTime.UtcNow;
                    await _dbContext.SaveChangesAsync();
                    
                    return session.UserKey;
                }

                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validando device token");
                return null;
            }
        }

        public async Task<UserSessionModel?> GetSessionByDeviceTokenAsync(string deviceToken)
        {
            try
            {
                var session = await _dbContext.UserSessions
                    .Include(s => s.ApiKey)
                    .FirstOrDefaultAsync(s => s.DeviceToken == deviceToken && s.IsActive);

                return session != null ? MapToModel(session) : null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo sesión por device token");
                return null;
            }
        }

        public async Task UpdateLastUsedAsync(string deviceToken)
        {
            try
            {
                var session = await _dbContext.UserSessions
                    .FirstOrDefaultAsync(s => s.DeviceToken == deviceToken && s.IsActive);

                if (session != null)
                {
                    session.LastUsed = DateTime.UtcNow;
                    await _dbContext.SaveChangesAsync();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando última vez usado");
            }
        }

        public async Task<bool> RevokeSessionAsync(string deviceToken)
        {
            try
            {
                var session = await _dbContext.UserSessions
                    .FirstOrDefaultAsync(s => s.DeviceToken == deviceToken && s.IsActive);

                if (session != null)
                {
                    session.IsActive = false;
                    await _dbContext.SaveChangesAsync();
                    return true;
                }

                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error revocando sesión");
                return false;
            }
        }

        public async Task<int> CleanupExpiredSessionsAsync()
        {
            try
            {
                var expiredSessions = await _dbContext.UserSessions
                    .Where(s => s.IsActive && s.ExpiresAt <= DateTime.UtcNow)
                    .ToListAsync();

                foreach (var session in expiredSessions)
                {
                    session.IsActive = false;
                }

                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("Limpieza de sesiones: {Count} sesiones expiradas desactivadas", expiredSessions.Count);

                return expiredSessions.Count;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error limpiando sesiones expiradas");
                return 0;
            }
        }

        private UserSessionModel MapToModel(UserSession entity)
        {
            return new UserSessionModel
            {
                Id = entity.Id,
                UserKey = entity.UserKey,
                DeviceToken = entity.DeviceToken,
                DeviceFingerprint = entity.DeviceFingerprint,
                BrowserInfo = entity.BrowserInfo,
                CreatedAt = entity.CreatedAt,
                LastUsed = entity.LastUsed,
                ExpiresAt = entity.ExpiresAt,
                IsActive = entity.IsActive,
                ApiKeyId = entity.ApiKeyId
            };
        }
    }
}

