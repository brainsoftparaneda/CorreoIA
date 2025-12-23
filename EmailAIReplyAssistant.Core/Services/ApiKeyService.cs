using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using EmailAIReplyAssistant.Models;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;

namespace EmailAIReplyAssistant.Core.Services
{
    public class ApiKeyService
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IConfiguration _configuration;
        private readonly ILogger<ApiKeyService> _logger;

        public ApiKeyService(
            ApplicationDbContext dbContext, 
            IConfiguration configuration,
            ILogger<ApiKeyService> logger)
        {
            _dbContext = dbContext;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task InitializeDemoKeyAsync()
        {
            // Ya no inicializamos una key demo fija
            // Las keys demo se generan automáticamente cuando el usuario entra sin una key
            _logger.LogInformation("Sistema de keys demo dinámicas activado");
        }

        /// <summary>
        /// Genera una key demo aleatoria única con 10 créditos de IA
        /// </summary>
        /// <summary>
        /// Obtiene una key demo válida (no agotada) o retorna null si no hay ninguna
        /// </summary>
        public async Task<string?> GetValidDemoKeyAsync(int maxSuggestions)
        {
            try
            {
                var validDemoKey = await _dbContext.ApiKeys
                    .Where(k => k.KeyType == "demo" 
                             && k.IsActive 
                             && k.ExpirationDate > DateTime.UtcNow
                             && k.AiSuggestionsUsed < maxSuggestions)
                    .OrderByDescending(k => k.CreatedAt) // Obtener la más reciente
                    .Select(k => k.Key)
                    .FirstOrDefaultAsync();
                
                return validDemoKey;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo key demo válida");
                return null;
            }
        }

        public async Task<string> GenerateDemoKeyAsync()
        {
            try
            {
                var demoKey = $"DEMO-{Guid.NewGuid().ToString().ToUpper().Replace("-", "").Substring(0, 16)}";
                var maxSuggestions = _configuration.GetValue<int>("ApiKeySettings:DemoMaxSuggestions", 10);
                
                // Verificar que la key no exista (muy poco probable pero por seguridad)
                var existingKey = await _dbContext.ApiKeys
                    .FirstOrDefaultAsync(k => k.Key == demoKey);
                
                if (existingKey != null)
                {
                    // Si por alguna razón existe, generar otra
                    return await GenerateDemoKeyAsync();
                }

                // Crear key demo con 10 créditos de IA
                var demoKeyEntity = new ApiKey
                {
                    Key = demoKey,
                    CustomerId = null, // Demo no tiene cliente asociado
                    Email = "demo@emailaireplyassistant.com",
                    KeyType = "demo",
                    ExpirationDate = DateTime.UtcNow.AddDays(30), // Demo expira en 30 días
                    IsActive = true,
                    CreditsUsed = 0,
                    CreditsTotal = 0, // Para demo, usamos AiSuggestionsUsed en lugar de CreditsTotal
                    AiSuggestionsUsed = 0, // Inicia en 0, máximo 10
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                _dbContext.ApiKeys.Add(demoKeyEntity);
                await _dbContext.SaveChangesAsync();
                
                _logger.LogInformation("Key demo '{DemoKey}' generada con {MaxSuggestions} créditos de IA", demoKey, maxSuggestions);
                return demoKey;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generando key demo");
                throw;
            }
        }

        public async Task<ApiKeyValidationResult> ValidateApiKeyAsync(string apiKey)
        {
            if (string.IsNullOrEmpty(apiKey))
            {
                return new ApiKeyValidationResult
                {
                    IsValid = false,
                    Message = "API Key es requerida"
                };
            }

            try
            {
                // Ya no hay key demo fija, todas las keys demo son dinámicas
                
                var keyEntity = await _dbContext.ApiKeys
                    .FirstOrDefaultAsync(k => k.Key == apiKey);

                if (keyEntity == null)
                {
                    return new ApiKeyValidationResult
                    {
                        IsValid = false,
                        Message = "API Key inválida"
                    };
                }

                if (!keyEntity.IsActive)
                {
                    return new ApiKeyValidationResult
                    {
                        IsValid = false,
                        Message = "API Key inactiva. Por favor, completa el pago para activarla.",
                        RequiresPurchase = true
                    };
                }

                if (keyEntity.ExpirationDate < DateTime.UtcNow)
                {
                    return new ApiKeyValidationResult
                    {
                        IsValid = false,
                        Message = "API Key ha expirado"
                    };
                }

                // Verificar límite de sugerencias IA para demo
                if (keyEntity.KeyType == "demo")
                {
                    var maxSuggestions = _configuration.GetValue<int>("ApiKeySettings:DemoMaxSuggestions", 10);
                    if (keyEntity.AiSuggestionsUsed >= maxSuggestions)
                    {
                        return new ApiKeyValidationResult
                        {
                            IsValid = false,
                            Message = $"Has alcanzado el límite de {maxSuggestions} sugerencias IA en modo demo. Por favor, adquiere una licencia completa con más créditos.",
                            RequiresPurchase = true,
                            ApiKeyInfo = MapToApiKeyModel(keyEntity)
                        };
                    }
                }
                else
                {
                    // Para keys estándar, verificar créditos
                    if (keyEntity.CreditsUsed >= keyEntity.CreditsTotal)
                    {
                        return new ApiKeyValidationResult
                        {
                            IsValid = false,
                            Message = "Créditos de API Key agotados"
                        };
                    }
                }

                // Actualizar última vez usado
                await UpdateLastUsedAsync(keyEntity.Id);

                return new ApiKeyValidationResult
                {
                    IsValid = true,
                    Message = "API Key válida",
                    ApiKeyInfo = MapToApiKeyModel(keyEntity)
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validando API Key: {ApiKey}", apiKey);
                return new ApiKeyValidationResult
                {
                    IsValid = false,
                    Message = "Error al validar API Key"
                };
            }
        }

        public ApiKeyValidationResult ValidateApiKey(string apiKey)
        {
            // Versión síncrona para compatibilidad
            return ValidateApiKeyAsync(apiKey).GetAwaiter().GetResult();
        }

        public async Task<string> GenerateApiKeyAsync(string email, string keyType = "standard", int? credits = null, int? expirationDays = null, bool activateImmediately = true)
        {
            try
            {
                // Buscar o crear cliente
                var customer = await _dbContext.Customers
                    .FirstOrDefaultAsync(c => c.Email == email);

                if (customer == null)
                {
                    customer = new Customer
                    {
                        Email = email,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    };
                    _dbContext.Customers.Add(customer);
                    await _dbContext.SaveChangesAsync();
                }

                var key = $"KEY-{Guid.NewGuid().ToString().ToUpper().Replace("-", "").Substring(0, 20)}";
                var defaultCredits = credits ?? _configuration.GetValue<int>("ApiKeySettings:DefaultCredits", 1000);
                var defaultExpirationDays = expirationDays ?? _configuration.GetValue<int>("ApiKeySettings:DefaultExpirationDays", 30);

                // Si no se activa inmediatamente (p. ej., para compras pendientes), no asignar créditos aún
                var creditsToAssign = activateImmediately ? (keyType == "demo" ? 0 : defaultCredits) : 0;

                var apiKeyEntity = new ApiKey
                {
                    Key = key,
                    CustomerId = customer.Id,
                    Email = email,
                    KeyType = keyType,
                    ExpirationDate = DateTime.UtcNow.AddDays(defaultExpirationDays),
                    IsActive = activateImmediately,
                    CreditsUsed = 0,
                    CreditsTotal = creditsToAssign,
                    AiSuggestionsUsed = 0,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                _dbContext.ApiKeys.Add(apiKeyEntity);
                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("API Key generada: {Key} para {Email} - Activa: {IsActive}, Créditos: {Credits}", 
                    key, email, activateImmediately, creditsToAssign);
                return key;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generando API Key para {Email}", email);
                throw;
            }
        }

        public string GenerateApiKey(string email)
        {
            return GenerateApiKeyAsync(email).GetAwaiter().GetResult();
        }

        public async Task<ApiKeyModel?> GetApiKeyInfoAsync(string apiKey)
        {
            try
            {
                var keyEntity = await _dbContext.ApiKeys
                    .FirstOrDefaultAsync(k => k.Key == apiKey);

                return keyEntity != null ? MapToApiKeyModel(keyEntity) : null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo información de API Key");
                return null;
            }
        }

        public ApiKeyModel? GetApiKeyInfo(string apiKey)
        {
            return GetApiKeyInfoAsync(apiKey).GetAwaiter().GetResult();
        }

        public async Task<bool> ConsumeCreditAsync(string apiKey, int consumo = 1)
        {
            try
            {
                var keyEntity = await _dbContext.ApiKeys
                    .FirstOrDefaultAsync(k => k.Key == apiKey);

                if (keyEntity == null) return false;

                if (keyEntity.KeyType == "demo")
                {
                    // Para demo, incrementar contador de sugerencias IA
                    var maxSuggestions = _configuration.GetValue<int>("ApiKeySettings:DemoMaxSuggestions", 10);
                    if (keyEntity.AiSuggestionsUsed >= maxSuggestions)
                    {
                        return false;
                    }

                    keyEntity.AiSuggestionsUsed += consumo;
                    keyEntity.UpdatedAt = DateTime.UtcNow;
                    keyEntity.LastUsedAt = DateTime.UtcNow;
                }
                else
                {
                    // Para keys estándar, consumir créditos
                    if (keyEntity.CreditsUsed + consumo > keyEntity.CreditsTotal)
                    {
                        return false;
                    }

                    keyEntity.CreditsUsed += consumo;
                    keyEntity.UpdatedAt = DateTime.UtcNow;
                    keyEntity.LastUsedAt = DateTime.UtcNow;
                }

                await _dbContext.SaveChangesAsync();
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error consumiendo crédito para API Key: {ApiKey}", apiKey);
                return false;
            }
        }

        public bool ConsumeCredit(string apiKey, int consumo = 1)
        {
            return ConsumeCreditAsync(apiKey, consumo).GetAwaiter().GetResult();
        }

        public async Task<bool> ConsumeAiSuggestionAsync(string apiKey)
        {
            return await ConsumeCreditAsync(apiKey, 1);
        }

        public async Task UpdateCreditsAsync(string apiKey, int creditsUsed)
        {
            try
            {
                var keyEntity = await _dbContext.ApiKeys
                    .FirstOrDefaultAsync(k => k.Key == apiKey);

                if (keyEntity != null)
                {
                    keyEntity.CreditsUsed = creditsUsed;
                    keyEntity.UpdatedAt = DateTime.UtcNow;
                    await _dbContext.SaveChangesAsync();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando créditos para API Key: {ApiKey}", apiKey);
            }
        }

        public void UpdateCredits(string apiKey, int creditsUsed)
        {
            UpdateCreditsAsync(apiKey, creditsUsed).Wait();
        }

        private async Task UpdateLastUsedAsync(int apiKeyId)
        {
            try
            {
                var keyEntity = await _dbContext.ApiKeys.FindAsync(apiKeyId);
                if (keyEntity != null)
                {
                    keyEntity.LastUsedAt = DateTime.UtcNow;
                    await _dbContext.SaveChangesAsync();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando última vez usado");
            }
        }

        private ApiKeyModel MapToApiKeyModel(ApiKey entity)
        {
            return new ApiKeyModel
            {
                Key = entity.Key,
                Email = entity.Email,
                ExpirationDate = entity.ExpirationDate,
                IsActive = entity.IsActive,
                CreditsUsed = entity.KeyType == "demo" ? entity.AiSuggestionsUsed : entity.CreditsUsed,
                CreditsTotal = entity.KeyType == "demo" ? 
                    _configuration.GetValue<int>("ApiKeySettings:DemoMaxSuggestions", 10) : 
                    entity.CreditsTotal
            };
        }

        // Métodos para gestionar clientes
        public async Task<Customer?> GetCustomerByEmailAsync(string email)
        {
            try
            {
                return await _dbContext.Customers
                    .FirstOrDefaultAsync(c => c.Email == email);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo cliente por email: {Email}", email);
                return null;
            }
        }

        // Métodos para gestionar compras
        public async Task<Purchase> CreatePurchaseAsync(
            int customerId, 
            string planType, 
            int credits, 
            decimal amount,
            int? apiKeyId = null)
        {
            try
            {
                var purchase = new Purchase
                {
                    CustomerId = customerId,
                    ApiKeyId = apiKeyId,
                    PlanType = planType,
                    Credits = credits,
                    Amount = amount,
                    Currency = "USD",
                    PaymentStatus = "pending",
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                _dbContext.Purchases.Add(purchase);
                await _dbContext.SaveChangesAsync();
                return purchase;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creando compra");
                throw;
            }
        }

        public async Task<bool> CompletePurchaseAsync(int purchaseId, string transactionId)
        {
            try
            {
                var purchase = await _dbContext.Purchases
                    .FirstOrDefaultAsync(p => p.Id == purchaseId);

                if (purchase == null) return false;

                purchase.PaymentStatus = "completed";
                purchase.TransactionId = transactionId;
                purchase.CompletedAt = DateTime.UtcNow;
                purchase.UpdatedAt = DateTime.UtcNow;

                // Si hay ApiKeyId, activar la key y asignar créditos
                if (purchase.ApiKeyId.HasValue)
                {
                    var keyEntity = await _dbContext.ApiKeys.FindAsync(purchase.ApiKeyId.Value);
                    if (keyEntity != null)
                    {
                        var wasInactive = !keyEntity.IsActive;
                        var previousCredits = keyEntity.CreditsTotal;
                        
                        // Activar la API Key
                        keyEntity.IsActive = true;
                        // Asignar créditos de la compra
                        keyEntity.CreditsTotal += purchase.Credits;
                        keyEntity.UpdatedAt = DateTime.UtcNow;
                        
                        _logger.LogInformation("✅ API Key ACTIVADA: {ApiKeyId} - Estado anterior: {WasInactive}, Créditos anteriores: {PreviousCredits}, Créditos asignados: {Credits}, Créditos totales: {CreditsTotal}", 
                            purchase.ApiKeyId.Value, wasInactive, previousCredits, purchase.Credits, keyEntity.CreditsTotal);
                    }
                }

                // Actualizar estadísticas del cliente
                var customer = await _dbContext.Customers.FindAsync(purchase.CustomerId);
                if (customer != null)
                {
                    customer.TotalPurchases += 1;
                    customer.TotalSpent += purchase.Amount;
                    customer.UpdatedAt = DateTime.UtcNow;
                }

                await _dbContext.SaveChangesAsync();
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error completando compra: {PurchaseId}", purchaseId);
                return false;
            }
        }
    }
}
