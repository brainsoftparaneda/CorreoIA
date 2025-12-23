using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;
using EmailAIReplyAssistant.Core.Services;
using EmailAIReplyAssistant.Models.Responses;
using EmailAIReplyAssistant.Filters;

namespace EmailAIReplyAssistant.Controllers
{
    /// <summary>
    /// Controlador de administración para gestión de Device Tokens (API REST)
    /// </summary>
    [Route("admin/api/device-tokens")]
    [AdminAuthorize]
    public class AdminDeviceTokenController : Controller
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IDeviceTokenService _deviceTokenService;
        private readonly ILogger<AdminDeviceTokenController> _logger;

        public AdminDeviceTokenController(
            ApplicationDbContext dbContext,
            IDeviceTokenService deviceTokenService,
            ILogger<AdminDeviceTokenController> logger)
        {
            _dbContext = dbContext;
            _deviceTokenService = deviceTokenService;
            _logger = logger;
        }

        /// <summary>
        /// Obtiene todos los Device Tokens con paginación y filtros
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetAll(
            int page = 1,
            int pageSize = 20,
            string? search = null,
            int? apiKeyId = null,
            bool? isActive = null,
            bool? isExpired = null,
            string? sortBy = "lastUsedAt",
            string? sortOrder = "desc")
        {
            try
            {
                var query = _dbContext.DeviceTokens
                    .Include(dt => dt.ApiKey)
                    .AsQueryable();

                // Filtros
                if (!string.IsNullOrEmpty(search))
                {
                    query = query.Where(dt => 
                        dt.Token.Contains(search) ||
                        dt.DeviceName.Contains(search) ||
                        dt.DeviceInfo.Contains(search) ||
                        dt.IpAddress.Contains(search) ||
                        dt.ApiKey.Key.Contains(search));
                }

                if (apiKeyId.HasValue)
                {
                    query = query.Where(dt => dt.ApiKeyId == apiKeyId.Value);
                }

                if (isActive.HasValue)
                {
                    query = query.Where(dt => dt.IsActive == isActive.Value);
                }

                if (isExpired.HasValue)
                {
                    if (isExpired.Value)
                    {
                        query = query.Where(dt => dt.ExpiresAt < DateTime.UtcNow);
                    }
                    else
                    {
                        query = query.Where(dt => dt.ExpiresAt >= DateTime.UtcNow);
                    }
                }

                // Ordenamiento
                query = sortBy?.ToLower() switch
                {
                    "devicename" => sortOrder == "asc" ? query.OrderBy(dt => dt.DeviceName) : query.OrderByDescending(dt => dt.DeviceName),
                    "createdat" => sortOrder == "asc" ? query.OrderBy(dt => dt.CreatedAt) : query.OrderByDescending(dt => dt.CreatedAt),
                    "lastusedat" => sortOrder == "asc" ? query.OrderBy(dt => dt.LastUsedAt) : query.OrderByDescending(dt => dt.LastUsedAt),
                    "expiresat" => sortOrder == "asc" ? query.OrderBy(dt => dt.ExpiresAt) : query.OrderByDescending(dt => dt.ExpiresAt),
                    _ => query.OrderByDescending(dt => dt.LastUsedAt)
                };

                var totalCount = await query.CountAsync();
                var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

                var deviceTokens = await query
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(dt => new
                    {
                        dt.Id,
                        dt.Token,
                        dt.DeviceName,
                        dt.DeviceInfo,
                        dt.IpAddress,
                        dt.CreatedAt,
                        dt.LastUsedAt,
                        dt.ExpiresAt,
                        dt.IsActive,
                        dt.RevokedAt,
                        ApiKeyId = dt.ApiKeyId,
                        ApiKey = dt.ApiKey.Key,
                        ApiKeyEmail = dt.ApiKey.Email,
                        IsExpired = dt.ExpiresAt < DateTime.UtcNow,
                        DaysUntilExpiry = dt.ExpiresAt >= DateTime.UtcNow ? 
                            (dt.ExpiresAt - DateTime.UtcNow).Days : 0
                    })
                    .ToListAsync();

                return Json(new ApiResponse<object>
                {
                    Success = true,
                    Data = new
                    {
                        deviceTokens,
                        pagination = new
                        {
                            page,
                            pageSize,
                            totalCount,
                            totalPages,
                            hasPrevious = page > 1,
                            hasNext = page < totalPages
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo Device Tokens");
                return Json(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Error al obtener Device Tokens: " + ex.Message
                });
            }
        }

        /// <summary>
        /// Obtiene un Device Token por ID
        /// </summary>
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            try
            {
                var deviceToken = await _dbContext.DeviceTokens
                    .Include(dt => dt.ApiKey)
                    .FirstOrDefaultAsync(dt => dt.Id == id);

                if (deviceToken == null)
                {
                    return Json(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "Device Token no encontrado"
                    });
                }

                var result = new
                {
                    deviceToken.Id,
                    deviceToken.Token,
                    deviceToken.DeviceName,
                    deviceToken.DeviceInfo,
                    deviceToken.IpAddress,
                    deviceToken.CreatedAt,
                    deviceToken.LastUsedAt,
                    deviceToken.ExpiresAt,
                    deviceToken.IsActive,
                    deviceToken.RevokedAt,
                    ApiKeyId = deviceToken.ApiKeyId,
                    ApiKey = deviceToken.ApiKey.Key,
                    ApiKeyEmail = deviceToken.ApiKey.Email,
                    IsExpired = deviceToken.ExpiresAt < DateTime.UtcNow,
                    DaysUntilExpiry = deviceToken.ExpiresAt >= DateTime.UtcNow ? 
                        (deviceToken.ExpiresAt - DateTime.UtcNow).Days : 0
                };

                return Json(new ApiResponse<object>
                {
                    Success = true,
                    Data = result
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo Device Token {Id}", id);
                return Json(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Error al obtener Device Token: " + ex.Message
                });
            }
        }

        /// <summary>
        /// Obtiene Device Tokens por API Key ID
        /// </summary>
        [HttpGet("by-api-key/{apiKeyId}")]
        public async Task<IActionResult> GetByApiKeyId(int apiKeyId)
        {
            try
            {
                var deviceTokens = await _deviceTokenService.GetDeviceTokensAsync(apiKeyId);

                return Json(new ApiResponse<object>
                {
                    Success = true,
                    Data = deviceTokens.Select(dt => new
                    {
                        dt.Id,
                        dt.Token,
                        dt.DeviceName,
                        dt.DeviceInfo,
                        dt.IpAddress,
                        dt.CreatedAt,
                        dt.LastUsedAt,
                        dt.ExpiresAt,
                        dt.IsActive,
                        dt.RevokedAt,
                        IsExpired = dt.ExpiresAt < DateTime.UtcNow
                    })
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo Device Tokens para API Key {ApiKeyId}", apiKeyId);
                return Json(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Error al obtener Device Tokens: " + ex.Message
                });
            }
        }

        /// <summary>
        /// Revoca un Device Token
        /// </summary>
        [HttpPost("{id}/revoke")]
        public async Task<IActionResult> Revoke(int id)
        {
            try
            {
                var result = await _deviceTokenService.RevokeDeviceTokenAsync(id);
                
                if (!result)
                {
                    return Json(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "Device Token no encontrado"
                    });
                }

                _logger.LogInformation("Device Token {Id} revocado por administrador", id);

                return Json(new ApiResponse<object>
                {
                    Success = true,
                    Message = "Device Token revocado exitosamente"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error revocando Device Token {Id}", id);
                return Json(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Error al revocar Device Token: " + ex.Message
                });
            }
        }

        /// <summary>
        /// Revoca todos los Device Tokens de una API Key
        /// </summary>
        [HttpPost("revoke-all/{apiKeyId}")]
        public async Task<IActionResult> RevokeAll(int apiKeyId)
        {
            try
            {
                var result = await _deviceTokenService.RevokeAllDeviceTokensAsync(apiKeyId);

                if (!result)
                {
                    return Json(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "No se pudieron revocar los Device Tokens"
                    });
                }

                _logger.LogInformation("Todos los Device Tokens de API Key {ApiKeyId} revocados por administrador", apiKeyId);

                return Json(new ApiResponse<object>
                {
                    Success = true,
                    Message = "Todos los Device Tokens revocados exitosamente"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error revocando Device Tokens de API Key {ApiKeyId}", apiKeyId);
                return Json(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Error al revocar Device Tokens: " + ex.Message
                });
            }
        }

        /// <summary>
        /// Limpia Device Tokens expirados
        /// </summary>
        [HttpPost("cleanup-expired")]
        public async Task<IActionResult> CleanupExpired()
        {
            try
            {
                var cleanedCount = await _deviceTokenService.CleanupExpiredTokensAsync();

                _logger.LogInformation("{Count} Device Tokens expirados eliminados", cleanedCount);

                return Json(new ApiResponse<object>
                {
                    Success = true,
                    Message = $"{cleanedCount} Device Tokens expirados eliminados",
                    Data = new { cleanedCount }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error limpiando Device Tokens expirados");
                return Json(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Error al limpiar Device Tokens: " + ex.Message
                });
            }
        }

        /// <summary>
        /// Obtiene estadísticas de Device Tokens
        /// </summary>
        [HttpGet("stats")]
        public async Task<IActionResult> GetStats()
        {
            try
            {
                var totalTokens = await _dbContext.DeviceTokens.CountAsync();
                var activeTokens = await _dbContext.DeviceTokens.CountAsync(dt => dt.IsActive);
                var expiredTokens = await _dbContext.DeviceTokens.CountAsync(dt => dt.ExpiresAt < DateTime.UtcNow);
                var revokedTokens = await _dbContext.DeviceTokens.CountAsync(dt => dt.RevokedAt.HasValue);
                var tokensByApiKey = await _dbContext.DeviceTokens
                    .GroupBy(dt => dt.ApiKeyId)
                    .Select(g => new { ApiKeyId = g.Key, Count = g.Count() })
                    .ToListAsync();

                var stats = new
                {
                    total = totalTokens,
                    active = activeTokens,
                    inactive = totalTokens - activeTokens,
                    expired = expiredTokens,
                    revoked = revokedTokens,
                    averagePerApiKey = tokensByApiKey.Any() ? 
                        tokensByApiKey.Average(g => g.Count) : 0,
                    maxPerApiKey = tokensByApiKey.Any() ? 
                        tokensByApiKey.Max(g => g.Count) : 0
                };

                return Json(new ApiResponse<object>
                {
                    Success = true,
                    Data = stats
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo estadísticas de Device Tokens");
                return Json(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Error al obtener estadísticas: " + ex.Message
                });
            }
        }
    }
}
