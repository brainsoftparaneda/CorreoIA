using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;
using EmailAIReplyAssistant.Core.Services;
using EmailAIReplyAssistant.Models.Requests;
using EmailAIReplyAssistant.Models.Responses;
using EmailAIReplyAssistant.Filters;

namespace EmailAIReplyAssistant.Controllers
{
    /// <summary>
    /// Controlador de administración para gestión de API Keys (API REST)
    /// </summary>
    [Route("admin/api/api-keys")]
    [AdminAuthorize]
    public class AdminApiKeyController : Controller
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ApiKeyService _apiKeyService;
        private readonly ILogger<AdminApiKeyController> _logger;

        public AdminApiKeyController(
            ApplicationDbContext dbContext,
            ApiKeyService apiKeyService,
            ILogger<AdminApiKeyController> logger)
        {
            _dbContext = dbContext;
            _apiKeyService = apiKeyService;
            _logger = logger;
        }

        /// <summary>
        /// Obtiene todas las API Keys con paginación y filtros
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetAll(
            int page = 1,
            int pageSize = 20,
            string? search = null,
            string? keyType = null,
            bool? isActive = null,
            string? sortBy = "createdAt",
            string? sortOrder = "desc")
        {
            try
            {
                var query = _dbContext.ApiKeys
                    .Include(k => k.Customer)
                    .Include(k => k.DeviceTokens)
                    .Include(k => k.EmailAccounts)
                    .AsQueryable();

                // Filtros
                if (!string.IsNullOrEmpty(search))
                {
                    query = query.Where(k => 
                        k.Key.Contains(search) ||
                        k.Email.Contains(search) ||
                        (k.Customer != null && k.Customer.Email.Contains(search)));
                }

                if (!string.IsNullOrEmpty(keyType))
                {
                    query = query.Where(k => k.KeyType == keyType);
                }

                if (isActive.HasValue)
                {
                    query = query.Where(k => k.IsActive == isActive.Value);
                }

                // Ordenamiento
                query = sortBy?.ToLower() switch
                {
                    "key" => sortOrder == "asc" ? query.OrderBy(k => k.Key) : query.OrderByDescending(k => k.Key),
                    "email" => sortOrder == "asc" ? query.OrderBy(k => k.Email) : query.OrderByDescending(k => k.Email),
                    "createdat" => sortOrder == "asc" ? query.OrderBy(k => k.CreatedAt) : query.OrderByDescending(k => k.CreatedAt),
                    "expirationdate" => sortOrder == "asc" ? query.OrderBy(k => k.ExpirationDate) : query.OrderByDescending(k => k.ExpirationDate),
                    "lastusedat" => sortOrder == "asc" ? query.OrderBy(k => k.LastUsedAt ?? DateTime.MinValue) : query.OrderByDescending(k => k.LastUsedAt ?? DateTime.MinValue),
                    _ => query.OrderByDescending(k => k.CreatedAt)
                };

                var totalCount = await query.CountAsync();
                var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

                var apiKeys = await query
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(k => new
                    {
                        k.Id,
                        k.Key,
                        k.Email,
                        k.KeyType,
                        k.ExpirationDate,
                        k.IsActive,
                        k.CreditsUsed,
                        k.CreditsTotal,
                        k.AiSuggestionsUsed,
                        k.CreatedAt,
                        k.UpdatedAt,
                        k.LastUsedAt,
                        CustomerId = k.CustomerId,
                        CustomerEmail = k.Customer != null ? k.Customer.Email : null,
                        DeviceTokensCount = k.DeviceTokens.Count(dt => dt.IsActive),
                        EmailAccountsCount = k.EmailAccounts.Count,
                        IsExpired = k.ExpirationDate < DateTime.UtcNow,
                        RemainingCredits = k.KeyType == "demo" ? 
                            (10 - k.AiSuggestionsUsed) : 
                            (k.CreditsTotal - k.CreditsUsed)
                    })
                    .ToListAsync();

                return Json(new ApiResponse<object>
                {
                    Success = true,
                    Data = new
                    {
                        apiKeys,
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
                _logger.LogError(ex, "Error obteniendo API Keys");
                return Json(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Error al obtener API Keys: " + ex.Message
                });
            }
        }

        /// <summary>
        /// Obtiene una API Key por ID
        /// </summary>
        [HttpGet("{id}")]
        [Produces("application/json")]
        public async Task<IActionResult> GetById(int id)
        {
            try
            {
                var apiKey = await _dbContext.ApiKeys
                    .Include(k => k.Customer)
                    .Include(k => k.DeviceTokens)
                    .Include(k => k.EmailAccounts)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(k => k.Id == id);

                if (apiKey == null)
                {
                    return Json(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "API Key no encontrada"
                    });
                }

                var result = new
                {
                    id = apiKey.Id,
                    key = apiKey.Key,
                    email = apiKey.Email,
                    keyType = apiKey.KeyType,
                    expirationDate = apiKey.ExpirationDate,
                    isActive = apiKey.IsActive,
                    creditsUsed = apiKey.CreditsUsed,
                    creditsTotal = apiKey.CreditsTotal,
                    aiSuggestionsUsed = apiKey.AiSuggestionsUsed,
                    createdAt = apiKey.CreatedAt,
                    updatedAt = apiKey.UpdatedAt,
                    lastUsedAt = apiKey.LastUsedAt,
                    customerId = apiKey.CustomerId,
                    customerEmail = apiKey.Customer?.Email,
                    deviceTokens = apiKey.DeviceTokens.Select(dt => new
                    {
                        id = dt.Id,
                        token = dt.Token,
                        deviceName = dt.DeviceName,
                        deviceInfo = dt.DeviceInfo,
                        ipAddress = dt.IpAddress,
                        createdAt = dt.CreatedAt,
                        lastUsedAt = dt.LastUsedAt,
                        expiresAt = dt.ExpiresAt,
                        isActive = dt.IsActive,
                        revokedAt = dt.RevokedAt
                    }).ToList(),
                    emailAccounts = apiKey.EmailAccounts.Select(ea => new
                    {
                        id = ea.Id,
                        email = ea.Email,
                        provider = ea.Provider,
                        providerName = ea.ProviderName,
                        isActive = ea.IsActive,
                        createdAt = ea.CreatedAt,
                        lastUsedAt = ea.LastUsedAt
                    }).ToList(),
                    isExpired = apiKey.ExpirationDate < DateTime.UtcNow,
                    remainingCredits = apiKey.KeyType == "demo" ?
                        (10 - apiKey.AiSuggestionsUsed) :
                        (apiKey.CreditsTotal - apiKey.CreditsUsed)
                };

                return Json(new ApiResponse<object>
                {
                    Success = true,
                    Data = result
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo API Key {Id}", id);
                return Json(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Error al obtener API Key: " + ex.Message
                });
            }
        }

        /// <summary>
        /// Crea una nueva API Key
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] AdminCreateApiKeyRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request.Email))
                {
                    return Json(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "Email es requerido"
                    });
                }

                string apiKey;
                if (request.KeyType == "demo")
                {
                    apiKey = await _apiKeyService.GenerateDemoKeyAsync();
                }
                else
                {
                    apiKey = await _apiKeyService.GenerateApiKeyAsync(request.Email, request.KeyType ?? "standard");
                }

                // Obtener la entidad de la key generada para actualizar campos adicionales
                var keyEntity = await _dbContext.ApiKeys
                    .FirstOrDefaultAsync(k => k.Key == apiKey);
                
                if (keyEntity != null)
                {
                    // Si se especificaron créditos, actualizar
                    if (request.CreditsTotal.HasValue && request.KeyType != "demo")
                    {
                        keyEntity.CreditsTotal = request.CreditsTotal.Value;
                    }

                    // Si se especificó fecha de expiración personalizada
                    if (request.ExpirationDate.HasValue)
                    {
                        keyEntity.ExpirationDate = request.ExpirationDate.Value;
                    }
                    
                    await _dbContext.SaveChangesAsync();
                }

                _logger.LogInformation("API Key creada por administrador: {ApiKey} para {Email}", apiKey, request.Email);
                
                return Json(new ApiResponse<object>
                {
                    Success = true,
                    Message = "API Key creada exitosamente",
                    Data = new { 
                        apiKey = apiKey,
                        id = keyEntity?.Id ?? 0
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creando API Key");
                return Json(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Error al crear API Key: " + ex.Message
                });
            }
        }

        /// <summary>
        /// Actualiza una API Key
        /// </summary>
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] AdminUpdateApiKeyRequest? request)
        {
            try
            {
                if (request == null)
                {
                    return Json(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "Request inválido"
                    });
                }

                var apiKey = await _dbContext.ApiKeys.FindAsync(id);
                if (apiKey == null)
                {
                    return Json(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "API Key no encontrada"
                    });
                }

                // Actualizar campos permitidos
                if (request.IsActive.HasValue)
                {
                    apiKey.IsActive = request.IsActive.Value;
                }

                if (request.CreditsTotal.HasValue && apiKey.KeyType != "demo")
                {
                    apiKey.CreditsTotal = request.CreditsTotal.Value;
                }

                if (request.ExpirationDate.HasValue)
                {
                    apiKey.ExpirationDate = request.ExpirationDate.Value;
                }

                if (!string.IsNullOrEmpty(request.Email))
                {
                    apiKey.Email = request.Email;
                }
                
                // Resetear créditos usados si se solicita
                if (request.ResetCreditsUsed == true)
                {
                    apiKey.CreditsUsed = 0;
                    if (apiKey.KeyType == "demo")
                    {
                        apiKey.AiSuggestionsUsed = 0;
                    }
                }

                apiKey.UpdatedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("API Key {Id} actualizada por administrador", id);

                return Json(new ApiResponse<object>
                {
                    Success = true,
                    Message = "API Key actualizada exitosamente"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando API Key {Id}", id);
                return Json(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Error al actualizar API Key: " + ex.Message
                });
            }
        }

        /// <summary>
        /// Activa o desactiva una API Key
        /// </summary>
        [HttpPost("{id}/toggle-active")]
        public async Task<IActionResult> ToggleActive(int id)
        {
            try
            {
                var apiKey = await _dbContext.ApiKeys.FindAsync(id);
                if (apiKey == null)
                {
                    return Json(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "API Key no encontrada"
                    });
                }

                apiKey.IsActive = !apiKey.IsActive;
                apiKey.UpdatedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("API Key {Id} {Status} por administrador", 
                    id, apiKey.IsActive ? "activada" : "desactivada");

                return Json(new ApiResponse<object>
                {
                    Success = true,
                    Message = $"API Key {(apiKey.IsActive ? "activada" : "desactivada")} exitosamente",
                    Data = new { isActive = apiKey.IsActive }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cambiando estado de API Key {Id}", id);
                return Json(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Error al cambiar estado: " + ex.Message
                });
            }
        }

        /// <summary>
        /// Elimina una API Key
        /// </summary>
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var apiKey = await _dbContext.ApiKeys.FindAsync(id);
                if (apiKey == null)
                {
                    return Json(new ApiResponse<object>
                    {
                        Success = false,
                        Message = "API Key no encontrada"
                    });
                }

                _dbContext.ApiKeys.Remove(apiKey);
                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("API Key {Id} eliminada por administrador", id);

                return Json(new ApiResponse<object>
                {
                    Success = true,
                    Message = "API Key eliminada exitosamente"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando API Key {Id}", id);
                return Json(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Error al eliminar API Key: " + ex.Message
                });
            }
        }

        /// <summary>
        /// Obtiene estadísticas de API Keys
        /// </summary>
        [HttpGet("stats")]
        public async Task<IActionResult> GetStats()
        {
            try
            {
                var totalKeys = await _dbContext.ApiKeys.CountAsync();
                var activeKeys = await _dbContext.ApiKeys.CountAsync(k => k.IsActive);
                var demoKeys = await _dbContext.ApiKeys.CountAsync(k => k.KeyType == "demo");
                var standardKeys = await _dbContext.ApiKeys.CountAsync(k => k.KeyType == "standard");
                var expiredKeys = await _dbContext.ApiKeys.CountAsync(k => k.ExpirationDate < DateTime.UtcNow);
                var totalCreditsUsed = await _dbContext.ApiKeys.SumAsync(k => k.CreditsUsed);
                var totalCreditsTotal = await _dbContext.ApiKeys.SumAsync(k => k.CreditsTotal);
                var totalAiSuggestionsUsed = await _dbContext.ApiKeys.SumAsync(k => k.AiSuggestionsUsed);

                var stats = new
                {
                    total = totalKeys,
                    active = activeKeys,
                    inactive = totalKeys - activeKeys,
                    demo = demoKeys,
                    standard = standardKeys,
                    expired = expiredKeys,
                    credits = new
                    {
                        used = totalCreditsUsed,
                        total = totalCreditsTotal,
                        remaining = totalCreditsTotal - totalCreditsUsed
                    },
                    aiSuggestions = new
                    {
                        used = totalAiSuggestionsUsed,
                        total = demoKeys * 10, // Cada demo tiene 10 sugerencias
                        remaining = (demoKeys * 10) - totalAiSuggestionsUsed
                    }
                };

                return Json(new ApiResponse<object>
                {
                    Success = true,
                    Data = stats
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo estadísticas de API Keys");
                return Json(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Error al obtener estadísticas: " + ex.Message
                });
            }
        }

        /// <summary>
        /// Revoca todas las API Keys expiradas
        /// </summary>
        [HttpPost("revoke-expired")]
        public async Task<IActionResult> RevokeExpired()
        {
            try
            {
                var expiredKeys = await _dbContext.ApiKeys
                    .Where(k => k.ExpirationDate < DateTime.UtcNow && k.IsActive)
                    .ToListAsync();

                foreach (var key in expiredKeys)
                {
                    key.IsActive = false;
                    key.UpdatedAt = DateTime.UtcNow;
                }

                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("{Count} API Keys expiradas revocadas", expiredKeys.Count);

                return Json(new ApiResponse<object>
                {
                    Success = true,
                    Message = $"{expiredKeys.Count} API Keys expiradas revocadas",
                    Data = new { revokedCount = expiredKeys.Count }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error revocando API Keys expiradas");
                return Json(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Error al revocar API Keys: " + ex.Message
                });
            }
        }
    }
}
