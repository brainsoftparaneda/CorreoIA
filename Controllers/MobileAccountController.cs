using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;
using EmailAIReplyAssistant.Models.Responses;
using EmailAIReplyAssistant.Models.Requests;
using EmailAIReplyAssistant.Core.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EmailAccountEntity = EmailAIReplyAssistant.Data.Models.EmailAccount;

namespace EmailAIReplyAssistant.Controllers
{
    /// <summary>
    /// Controlador API REST para gestión de cuentas de email desde aplicación móvil
    /// </summary>
    [Route("api/mobile/accounts")]
    [ApiController]
    [Produces("application/json")]
    public class MobileAccountController : ControllerBase
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ApiKeyService _apiKeyService;
        private readonly ILogger<MobileAccountController> _logger;

        public MobileAccountController(
            ApplicationDbContext dbContext,
            ApiKeyService apiKeyService,
            ILogger<MobileAccountController> logger)
        {
            _dbContext = dbContext;
            _apiKeyService = apiKeyService;
            _logger = logger;
        }

        /// <summary>
        /// Obtiene la API Key del request
        /// </summary>
        private string? GetApiKey()
        {
            return Request.Headers["X-API-Key"].FirstOrDefault()
                ?? Request.Query["apiKey"].FirstOrDefault()
                ?? Request.Cookies["ApiKey"];
        }

        /// <summary>
        /// POST /api/mobile/accounts
        /// Agrega una cuenta de correo cuando el callback móvil fue exitoso
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> AddAccount([FromBody] MobileAddAccountRequest request)
        {
            try
            {
                if (request == null ||
                    string.IsNullOrEmpty(request.ApiKey) ||
                    string.IsNullOrEmpty(request.Email) ||
                    string.IsNullOrEmpty(request.Provider) ||
                    string.IsNullOrEmpty(request.AccessToken))
                {
                    return BadRequest(new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = "ApiKey, Email, Provider y AccessToken son requeridos",
                        StatusCode = 400
                    });
                }

                // Validar API Key
                var validation = await _apiKeyService.ValidateApiKeyAsync(request.ApiKey);
                if (!validation.IsValid || validation.ApiKeyInfo == null)
                {
                    return StatusCode(401, new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = validation.Message ?? "API Key inválida",
                        StatusCode = 401
                    });
                }

                // Obtener ApiKey entity
                var apiKeyEntity = await _dbContext.ApiKeys
                    .FirstOrDefaultAsync(k => k.Key == request.ApiKey);

                if (apiKeyEntity == null)
                {
                    return StatusCode(404, new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = "API Key no encontrada",
                        StatusCode = 404
                    });
                }

                // Normalizar provider
                var provider = request.Provider.Equals("gmail", StringComparison.OrdinalIgnoreCase)
                    ? "Gmail"
                    : request.Provider.Equals("outlook365", StringComparison.OrdinalIgnoreCase)
                        ? "Outlook365"
                        : request.Provider;

                // Evitar duplicados: misma ApiKey + email + provider
                var existing = await _dbContext.EmailAccounts
                    .FirstOrDefaultAsync(a => a.ApiKeyId == apiKeyEntity.Id 
                                              && a.Email == request.Email 
                                              && a.Provider == provider);

                if (existing != null)
                {
                    // Actualizar tokens si ya existe
                    existing.AccessToken = request.AccessToken;
                    existing.RefreshToken = request.RefreshToken ?? existing.RefreshToken;
                    existing.TokenExpiresAt = request.TokenExpiresAt ?? existing.TokenExpiresAt;
                    existing.IsActive = true;
                    existing.LastUsedAt = DateTime.UtcNow;
                    existing.UpdatedAt = DateTime.UtcNow;
                    if (!string.IsNullOrEmpty(request.DisplayName)) existing.DisplayName = request.DisplayName;
                    if (!string.IsNullOrEmpty(request.Icon)) existing.Icon = request.Icon;
                    if (!string.IsNullOrEmpty(request.Color)) existing.Color = request.Color;

                    await _dbContext.SaveChangesAsync();

                    return Ok(new MobileApiResponse<object>
                    {
                        Success = true,
                        Message = "Cuenta actualizada exitosamente",
                        Data = new { existing.Id, existing.Email, existing.Provider, existing.IsActive }
                    });
                }

                // Crear cuenta nueva
                var account = new EmailAccountEntity
                {
                    ApiKeyId = apiKeyEntity.Id,
                    Email = request.Email,
                    Provider = provider,
                    ProviderName = string.IsNullOrEmpty(request.ProviderName)
                        ? (provider == "Gmail" ? "Gmail" : "Outlook 365")
                        : request.ProviderName,
                    AccessToken = request.AccessToken,
                    RefreshToken = request.RefreshToken ?? string.Empty,
                    TokenExpiresAt = request.TokenExpiresAt,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    LastUsedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                    DisplayName = request.DisplayName ?? request.Email,
                    Icon = request.Icon ?? (provider == "Gmail" ? "fab fa-google" : "fab fa-microsoft"),
                    Color = request.Color ?? (provider == "Gmail" ? "bg-red-500" : "bg-blue-600")
                };

                // Desactivar otras cuentas activas del mismo provider para esta API Key
                var sameProviderAccounts = await _dbContext.EmailAccounts
                    .Where(a => a.ApiKeyId == apiKeyEntity.Id && a.Provider == provider && a.IsActive)
                    .ToListAsync();

                foreach (var acc in sameProviderAccounts)
                {
                    acc.IsActive = false;
                }

                _dbContext.EmailAccounts.Add(account);
                await _dbContext.SaveChangesAsync();

                return Ok(new MobileApiResponse<object>
                {
                    Success = true,
                    Message = "Cuenta agregada exitosamente",
                    Data = new { account.Id, account.Email, account.Provider, account.IsActive }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error agregando cuenta móvil");
                return StatusCode(500, new MobileApiResponse<object>
                {
                    Success = false,
                    Message = "Error interno del servidor",
                    Error = ex.Message,
                    StatusCode = 500
                });
            }
        }

        /// <summary>
        /// GET /api/mobile/accounts
        /// Lista todas las cuentas de email configuradas para la API Key
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetAccounts()
        {
            try
            {
                var apiKey = GetApiKey();
                
                if (string.IsNullOrEmpty(apiKey))
                {
                    return StatusCode(401, new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = "API Key requerida",
                        StatusCode = 401
                    });
                }

                // Validar API Key
                var validation = await _apiKeyService.ValidateApiKeyAsync(apiKey);
                if (!validation.IsValid)
                {
                    return StatusCode(401, new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = validation.Message ?? "API Key inválida",
                        StatusCode = 401
                    });
                }

                // Obtener API Key entity
                var apiKeyEntity = await _dbContext.ApiKeys
                    .FirstOrDefaultAsync(k => k.Key == apiKey);

                if (apiKeyEntity == null)
                {
                    return StatusCode(404, new MobileApiResponse<object>
                    {
                        Success = false,
                        Message = "API Key no encontrada",
                        StatusCode = 404
                    });
                }

                // Obtener cuentas
                var accounts = await _dbContext.EmailAccounts
                    .Where(a => a.ApiKeyId == apiKeyEntity.Id)
                    .OrderByDescending(a => a.IsActive)
                    .ThenByDescending(a => a.LastUsedAt)
                    .Select(a => new
                    {
                        id = a.Id,
                        email = a.Email,
                        provider = a.Provider,
                        providerName = a.ProviderName,
                        isActive = a.IsActive,
                        createdAt = a.CreatedAt,
                        lastUsedAt = a.LastUsedAt,
                        displayName = a.DisplayName,
                        icon = a.Icon,
                        color = a.Color
                    })
                    .ToListAsync();

                return Ok(new MobileApiResponse<List<object>>
                {
                    Success = true,
                    Data = accounts.Cast<object>().ToList()
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo cuentas");
                return StatusCode(500, new MobileApiResponse<object>
                {
                    Success = false,
                    Message = "Error interno del servidor",
                    Error = ex.Message,
                    StatusCode = 500
                });
            }
        }
    }
}
