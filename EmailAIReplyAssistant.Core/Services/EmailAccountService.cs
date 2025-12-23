using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using EmailAccountModel = EmailAIReplyAssistant.Models.EmailAccount;
using EmailAccountEntity = EmailAIReplyAssistant.Data.Models.EmailAccount;
using EmailAccount = EmailAIReplyAssistant.Models.EmailAccount;

namespace EmailAIReplyAssistant.Core.Services
{
    /// <summary>
    /// Servicio para gestionar múltiples cuentas de correo electrónico
    /// Almacena las cuentas en la base de datos asociadas a una API Key
    /// </summary>
    public class EmailAccountService : IEmailAccountService
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IApiKeyStorageService _apiKeyStorageService;
        private readonly ILogger<EmailAccountService> _logger;
        private const string ACTIVE_ACCOUNT_SESSION_KEY = "ActiveAccountId";

        public EmailAccountService(
            ApplicationDbContext dbContext,
            IHttpContextAccessor httpContextAccessor,
            IApiKeyStorageService apiKeyStorageService,
            ILogger<EmailAccountService> logger)
        {
            _dbContext = dbContext;
            _httpContextAccessor = httpContextAccessor;
            _apiKeyStorageService = apiKeyStorageService;
            _logger = logger;
        }

        private HttpContext? GetHttpContext()
        {
            return _httpContextAccessor.HttpContext;
        }

        private async Task<int?> GetApiKeyIdAsync()
        {
            var httpContext = GetHttpContext();
            if (httpContext == null) return null;

            var apiKey = _apiKeyStorageService.GetSavedApiKey(httpContext);
            if (!string.IsNullOrEmpty(apiKey))
            {
                _logger.LogInformation("🔑 GetApiKeyIdAsync - API Key encontrada en sesión: {ApiKey}", apiKey.Substring(0, Math.Min(15, apiKey.Length)) + "...");
            }
            
            if (string.IsNullOrEmpty(apiKey))
            {
                // Intentar obtener de query string
                apiKey = httpContext.Request.Query["apiKey"].ToString();
                if (!string.IsNullOrEmpty(apiKey))
                {
                    _logger.LogInformation("🔑 GetApiKeyIdAsync - API Key encontrada en query string");
                }
            }

            // Si no hay API Key en sesión ni query string, intentar obtenerla del usuario autenticado
            if (string.IsNullOrEmpty(apiKey))
            {
                var userId = httpContext.Session.GetString("UserId");
                if (!string.IsNullOrEmpty(userId) && int.TryParse(userId, out var userIdInt))
                {
                    _logger.LogInformation("🔑 GetApiKeyIdAsync - Buscando API Key para UserId: {UserId}", userIdInt);
                    var userApiKey = await _dbContext.ApiKeys
                        .Where(ak => ak.UserId == userIdInt && ak.IsActive)
                        .OrderByDescending(ak => ak.CreatedAt)
                        .FirstOrDefaultAsync();
                    
                    if (userApiKey != null)
                    {
                        apiKey = userApiKey.Key;
                        // Guardar en sesión para futuras peticiones
                        _apiKeyStorageService.SaveApiKey(apiKey, httpContext);
                        httpContext.Session.SetString("PrimaryApiKey", apiKey);
                        httpContext.Session.SetString("PrimaryApiKeyId", userApiKey.Id.ToString());
                        _logger.LogInformation("✅ API Key obtenida de BD para usuario autenticado y guardada en sesión: {ApiKey}, ApiKeyId: {ApiKeyId}", 
                            apiKey.Substring(0, Math.Min(15, apiKey.Length)) + "...", 
                            userApiKey.Id);
                    }
                    else
                    {
                        _logger.LogWarning("⚠️ No se encontró API Key activa para UserId: {UserId}", userIdInt);
                    }
                }
            }

            if (string.IsNullOrEmpty(apiKey))
            {
                _logger.LogWarning("❌ No se encontró API Key en sesión, query string ni BD para EmailAccountService");
                return null;
            }

            var apiKeyEntity = await _dbContext.ApiKeys
                .FirstOrDefaultAsync(k => k.Key == apiKey);

            if (apiKeyEntity == null)
            {
                _logger.LogWarning("❌ API Key no encontrada en base de datos: {ApiKey}", apiKey.Substring(0, Math.Min(15, apiKey.Length)) + "...");
                return null;
            }

            _logger.LogInformation("✅ API Key encontrada para EmailAccountService: {ApiKey} (Id: {ApiKeyId})", 
                apiKey.Substring(0, Math.Min(15, apiKey.Length)) + "...", 
                apiKeyEntity.Id);
            return apiKeyEntity.Id;
        }

        private EmailAccountModel MapToModel(EmailAccountEntity entity)
        {
            return new EmailAccountModel
            {
                Id = entity.Id.ToString(),
                Email = entity.Email,
                Provider = entity.Provider,
                ProviderName = entity.ProviderName,
                AccessToken = entity.AccessToken,
                RefreshToken = entity.RefreshToken,
                TokenExpiresAt = entity.TokenExpiresAt,
                IsActive = entity.IsActive,
                CreatedAt = entity.CreatedAt,
                LastUsedAt = entity.LastUsedAt,
                DisplayName = entity.DisplayName,
                Icon = entity.Icon,
                Color = entity.Color
            };
        }

        private EmailAccountEntity MapToEntity(EmailAccountModel model, int apiKeyId)
        {
            return new EmailAccountEntity
            {
                Id = int.TryParse(model.Id, out int id) ? id : 0,
                ApiKeyId = apiKeyId,
                Email = model.Email,
                Provider = model.Provider,
                ProviderName = model.ProviderName,
                AccessToken = model.AccessToken,
                RefreshToken = model.RefreshToken,
                TokenExpiresAt = model.TokenExpiresAt,
                IsActive = model.IsActive,
                CreatedAt = model.CreatedAt,
                LastUsedAt = model.LastUsedAt,
                UpdatedAt = DateTime.UtcNow,
                DisplayName = model.DisplayName,
                Icon = model.Icon,
                Color = model.Color
            };
        }

        public async Task<List<EmailAccount>> GetAccountsAsync()
        {
            var apiKeyId = await GetApiKeyIdAsync();
            if (!apiKeyId.HasValue) return new List<EmailAccountModel>().Cast<EmailAccount>().ToList();

            var accounts = await _dbContext.EmailAccounts
                .Where(a => a.ApiKeyId == apiKeyId.Value)
                .OrderByDescending(a => a.IsActive)
                .ThenByDescending(a => a.LastUsedAt)
                .ToListAsync();

            return accounts.Select(MapToModel).Cast<EmailAccount>().ToList();
        }

        public async Task<EmailAccount?> GetAccountAsync(string accountId)
        {
            var apiKeyId = await GetApiKeyIdAsync();
            if (!apiKeyId.HasValue) return null;

            if (!int.TryParse(accountId, out int id)) return null;

            var account = await _dbContext.EmailAccounts
                .FirstOrDefaultAsync(a => a.Id == id && a.ApiKeyId == apiKeyId.Value);

            return account != null ? MapToModel(account) as EmailAccount : null;
        }

        public async Task<EmailAccount?> GetActiveAccountAsync()
        {
            var httpContext = GetHttpContext();
            if (httpContext == null) return null;

            // Primero intentar obtener ApiKeyId
            var apiKeyId = await GetApiKeyIdAsync();
            _logger.LogInformation("🔍 GetActiveAccountAsync - ApiKeyId desde GetApiKeyIdAsync: {ApiKeyId}", apiKeyId);
            
            // Si no hay ApiKeyId pero el usuario está autenticado, buscar cuentas del usuario directamente
            if (!apiKeyId.HasValue)
            {
                var userId = httpContext.Session.GetString("UserId");
                _logger.LogInformation("🔍 GetActiveAccountAsync - No hay ApiKeyId, buscando por UserId: {UserId}", userId);
                
                if (!string.IsNullOrEmpty(userId) && int.TryParse(userId, out var userIdInt))
                {
                    // Buscar API Key del usuario
                    var userApiKey = await _dbContext.ApiKeys
                        .Where(ak => ak.UserId == userIdInt && ak.IsActive)
                        .OrderByDescending(ak => ak.CreatedAt)
                        .FirstOrDefaultAsync();
                    
                    if (userApiKey != null)
                    {
                        apiKeyId = userApiKey.Id;
                        // Guardar API Key en sesión para futuras peticiones
                        _apiKeyStorageService.SaveApiKey(userApiKey.Key, httpContext);
                        httpContext.Session.SetString("PrimaryApiKey", userApiKey.Key);
                        httpContext.Session.SetString("PrimaryApiKeyId", userApiKey.Id.ToString());
                        _logger.LogInformation("✅ API Key obtenida de BD para GetActiveAccountAsync: {ApiKey}, ApiKeyId: {ApiKeyId}", 
                            userApiKey.Key.Substring(0, Math.Min(15, userApiKey.Key.Length)) + "...", 
                            userApiKey.Id);
                    }
                    else
                    {
                        _logger.LogWarning("⚠️ No se encontró API Key activa para UserId: {UserId}", userIdInt);
                    }
                }
            }

            if (!apiKeyId.HasValue)
            {
                _logger.LogWarning("❌ No se pudo obtener ApiKeyId para GetActiveAccountAsync");
                return null;
            }

            _logger.LogInformation("🔍 GetActiveAccountAsync - Buscando cuenta con ApiKeyId: {ApiKeyId}", apiKeyId.Value);

            var activeAccountId = httpContext.Session.GetString(ACTIVE_ACCOUNT_SESSION_KEY);
            _logger.LogInformation("🔍 GetActiveAccountAsync - ActiveAccountId en sesión: {ActiveAccountId}", activeAccountId ?? "NULL");

            if (!string.IsNullOrEmpty(activeAccountId) && int.TryParse(activeAccountId, out int id))
            {
                var account = await _dbContext.EmailAccounts
                    .FirstOrDefaultAsync(a => a.Id == id && a.ApiKeyId == apiKeyId.Value);

                if (account != null)
                {
                    _logger.LogInformation("✅ Cuenta encontrada por ActiveAccountId: {Email}, AccountId: {AccountId}, ApiKeyId: {ApiKeyId}", 
                        account.Email, account.Id, account.ApiKeyId);
                    return MapToModel(account) as EmailAccount;
                }
                else
                {
                    _logger.LogWarning("⚠️ Cuenta con ActiveAccountId {ActiveAccountId} no encontrada para ApiKeyId {ApiKeyId}", id, apiKeyId.Value);
                }
            }

            // Si no hay cuenta activa, retornar la primera cuenta disponible para esta API Key
            var accounts = await _dbContext.EmailAccounts
                .Where(a => a.ApiKeyId == apiKeyId.Value)
                .OrderByDescending(a => a.IsActive)
                .ThenByDescending(a => a.LastUsedAt)
                .ToListAsync();

            _logger.LogInformation("🔍 GetActiveAccountAsync - Cuentas encontradas para ApiKeyId {ApiKeyId}: {Count}", apiKeyId.Value, accounts.Count);

            var firstAccount = accounts.FirstOrDefault();
            if (firstAccount != null)
            {
                // Establecer como activa si no hay una activa en sesión
                if (string.IsNullOrEmpty(activeAccountId))
                {
                    httpContext.Session.SetString(ACTIVE_ACCOUNT_SESSION_KEY, firstAccount.Id.ToString());
                    _logger.LogInformation("✅ Primera cuenta encontrada establecida como activa: {Email}, AccountId: {AccountId}, ApiKeyId: {ApiKeyId}", 
                        firstAccount.Email, firstAccount.Id, firstAccount.ApiKeyId);
                }
                return MapToModel(firstAccount) as EmailAccount;
            }

            _logger.LogWarning("❌ No se encontraron cuentas para ApiKeyId: {ApiKeyId}", apiKeyId.Value);
            return null;
        }

        public async Task<EmailAccount> AddAccountAsync(EmailAccount account)
        {
            _logger.LogInformation("=== INICIO AddAccountAsync ===");
            _logger.LogInformation("Cuenta recibida - Email: {Email}, Provider: {Provider}, DisplayName: {DisplayName}", 
                account.Email, account.Provider, account.DisplayName);
            
            var apiKeyId = await GetApiKeyIdAsync();
            if (!apiKeyId.HasValue)
            {
                _logger.LogWarning("No se encontró ApiKeyId en sesión, intentando obtener/generar API Key");
                
                // Si no hay API Key, intentar obtenerla de la sesión o generar una demo
                var httpContext = GetHttpContext();
                if (httpContext != null)
                {
                    var apiKey = _apiKeyStorageService.GetSavedApiKey(httpContext);
                    _logger.LogDebug("API Key obtenida de sesión: {ApiKey}", string.IsNullOrEmpty(apiKey) ? "NINGUNA" : apiKey.Substring(0, Math.Min(10, apiKey.Length)) + "...");
                    
                    if (string.IsNullOrEmpty(apiKey))
                    {
                        apiKey = httpContext.Request.Query["apiKey"].ToString();
                        _logger.LogDebug("API Key obtenida de query string: {ApiKey}", string.IsNullOrEmpty(apiKey) ? "NINGUNA" : apiKey.Substring(0, Math.Min(10, apiKey.Length)) + "...");
                    }
                    
                    // Si aún no hay API Key, generar una demo automáticamente
                    if (string.IsNullOrEmpty(apiKey))
                    {
                        _logger.LogInformation("No se encontró API Key, generando demo key automáticamente");
                        try
                        {
                            var apiKeyService = httpContext.RequestServices.GetRequiredService<ApiKeyService>();
                            var demoKey = await apiKeyService.GenerateDemoKeyAsync();
                            _logger.LogInformation("Demo key generada exitosamente: {DemoKey}", demoKey.Substring(0, Math.Min(10, demoKey.Length)) + "...");
                            
                            // Guardar la demo key en sesión
                            _apiKeyStorageService.SaveApiKey(demoKey, httpContext);
                            apiKey = demoKey;
                            _logger.LogInformation("Demo key guardada en sesión");
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Error generando demo key para guardar cuenta. Exception: {Exception}", ex.ToString());
                            throw new InvalidOperationException("No se pudo obtener o generar una API Key para guardar la cuenta");
                        }
                    }
                    
                    // Obtener ApiKeyId de la key encontrada o generada
                    _logger.LogDebug("Buscando API Key en base de datos: {ApiKey}", apiKey.Substring(0, Math.Min(10, apiKey.Length)) + "...");
                    
                    // Esperar un momento para asegurar que la key se haya guardado en BD si fue generada
                    if (apiKey != null && apiKey.Length > 0)
                    {
                        await Task.Delay(100); // Pequeña pausa para asegurar persistencia
                    }
                    
                    var apiKeyEntity = await _dbContext.ApiKeys
                        .FirstOrDefaultAsync(k => k.Key == apiKey);
                    
                    if (apiKeyEntity == null)
                    {
                        _logger.LogError("API Key no encontrada en BD después de generarla: {ApiKey}", apiKey.Substring(0, Math.Min(10, apiKey.Length)) + "...");
                        
                        // Intentar una vez más después de otra pausa
                        await Task.Delay(200);
                        apiKeyEntity = await _dbContext.ApiKeys
                            .FirstOrDefaultAsync(k => k.Key == apiKey);
                        
                        if (apiKeyEntity == null)
                        {
                            _logger.LogError("API Key aún no encontrada después de segunda búsqueda. Verificando todas las keys en BD...");
                            var allKeys = await _dbContext.ApiKeys.Select(k => k.Key.Substring(0, Math.Min(10, k.Key.Length)) + "...").ToListAsync();
                            _logger.LogError("Keys encontradas en BD: {Keys}", string.Join(", ", allKeys));
                            throw new InvalidOperationException($"Error al obtener API Key de la base de datos. Key buscada: {apiKey.Substring(0, Math.Min(10, apiKey.Length))}...");
                        }
                    }
                    
                    apiKeyId = apiKeyEntity.Id;
                    _logger.LogInformation("API Key encontrada en BD - Key: {ApiKey}, Id: {ApiKeyId}", 
                        apiKey.Substring(0, Math.Min(10, apiKey.Length)) + "...", apiKeyId);
                }
                else
                {
                    _logger.LogError("No se pudo obtener el contexto HTTP para guardar la cuenta");
                    throw new InvalidOperationException("No se pudo obtener el contexto HTTP para guardar la cuenta");
                }
            }
            else
            {
                _logger.LogInformation("ApiKeyId encontrado en sesión: {ApiKeyId}", apiKeyId.Value);
            }
            
            _logger.LogInformation("Procediendo a guardar cuenta con ApiKeyId: {ApiKeyId}", apiKeyId.Value);
            var result = await AddAccountInternalAsync(account, apiKeyId.Value);
            _logger.LogInformation("=== FIN AddAccountAsync - Cuenta guardada con ID: {AccountId} ===", result.Id);
            return result;
        }
        
        private async Task<EmailAccount> AddAccountInternalAsync(EmailAccount account, int apiKeyId)
        {
            var accountModel = account as EmailAccountModel ?? new EmailAccountModel
            {
                Id = account.Id,
                Email = account.Email,
                Provider = account.Provider,
                ProviderName = account.ProviderName,
                AccessToken = account.AccessToken,
                RefreshToken = account.RefreshToken,
                TokenExpiresAt = account.TokenExpiresAt,
                IsActive = account.IsActive,
                CreatedAt = account.CreatedAt,
                LastUsedAt = account.LastUsedAt,
                DisplayName = account.DisplayName,
                Icon = account.Icon,
                Color = account.Color
            };
            
            return await AddAccountAsyncInternal(accountModel, apiKeyId);
        }
        
        private async Task<EmailAccount> AddAccountAsyncInternal(EmailAccountModel account, int apiKeyId)
        {
            _logger.LogInformation("--- INICIO AddAccountAsyncInternal ---");
            _logger.LogInformation("Parámetros - Email: {Email}, Provider: {Provider}, ApiKeyId: {ApiKeyId}", 
                account.Email, account.Provider, apiKeyId);
            
            // Verificar si ya existe una cuenta con el mismo email y proveedor para esta API Key
            _logger.LogDebug("Buscando cuenta existente - ApiKeyId: {ApiKeyId}, Email: {Email}, Provider: {Provider}", 
                apiKeyId, account.Email, account.Provider);
            
            // Usar comparación que MySQL puede traducir directamente
            var existingAccount = await _dbContext.EmailAccounts
                .FirstOrDefaultAsync(a => 
                    a.ApiKeyId == apiKeyId &&
                    a.Email.ToLower() == account.Email.ToLower() && 
                    a.Provider == account.Provider);
            
            if (existingAccount != null)
            {
                _logger.LogInformation("Cuenta existente encontrada - Id: {AccountId}, Email: {Email}", 
                    existingAccount.Id, existingAccount.Email);
                
                // Actualizar la cuenta existente
                _logger.LogDebug("Actualizando cuenta existente - Id: {AccountId}", existingAccount.Id);
                existingAccount.AccessToken = account.AccessToken;
                existingAccount.RefreshToken = account.RefreshToken;
                existingAccount.TokenExpiresAt = account.TokenExpiresAt;
                existingAccount.DisplayName = account.DisplayName;
                existingAccount.LastUsedAt = DateTime.UtcNow;
                existingAccount.UpdatedAt = DateTime.UtcNow;
                
                _logger.LogDebug("Guardando cambios en BD para cuenta existente");
                var saveResult = await _dbContext.SaveChangesAsync();
                _logger.LogInformation("Cuenta existente actualizada exitosamente - Id: {AccountId}, Email: {Email}, Filas afectadas: {RowsAffected}", 
                    existingAccount.Id, account.Email, saveResult);
                _logger.LogInformation("--- FIN AddAccountAsyncInternal (Actualización) ---");
                return MapToModel(existingAccount) as EmailAccount;
            }

            _logger.LogInformation("No se encontró cuenta existente, creando nueva cuenta");
            
            // Validar datos antes de crear
            if (string.IsNullOrWhiteSpace(account.Email))
            {
                _logger.LogError("ERROR: Email está vacío o nulo");
                throw new ArgumentException("El email no puede estar vacío", nameof(account.Email));
            }
            
            if (string.IsNullOrWhiteSpace(account.Provider))
            {
                _logger.LogError("ERROR: Provider está vacío o nulo");
                throw new ArgumentException("El proveedor no puede estar vacío", nameof(account.Provider));
            }
            
            if (string.IsNullOrWhiteSpace(account.AccessToken))
            {
                _logger.LogError("ERROR: AccessToken está vacío o nulo");
                throw new ArgumentException("El access token no puede estar vacío", nameof(account.AccessToken));
            }
            
            // Verificar que ApiKeyId existe en la base de datos
            var apiKeyExists = await _dbContext.ApiKeys.AnyAsync(k => k.Id == apiKeyId);
            if (!apiKeyExists)
            {
                _logger.LogError("ERROR: ApiKeyId {ApiKeyId} no existe en la base de datos", apiKeyId);
                throw new InvalidOperationException($"La API Key con Id {apiKeyId} no existe en la base de datos");
            }
            
            // Agregar nueva cuenta
            var newAccount = MapToEntity(account, apiKeyId);
            newAccount.CreatedAt = DateTime.UtcNow;
            newAccount.LastUsedAt = DateTime.UtcNow;
            newAccount.UpdatedAt = DateTime.UtcNow;
            
            _logger.LogDebug("Objeto EmailAccount creado - Email: {Email}, Provider: {Provider}, ApiKeyId: {ApiKeyId}, AccessTokenLength: {AccessTokenLength}", 
                newAccount.Email, newAccount.Provider, newAccount.ApiKeyId, newAccount.AccessToken?.Length ?? 0);
            
            // Si es la primera cuenta para esta API Key, establecerla como activa
            var accountCount = await _dbContext.EmailAccounts
                .CountAsync(a => a.ApiKeyId == apiKeyId);
            
            _logger.LogInformation("Cuentas existentes para ApiKeyId {ApiKeyId}: {Count}", apiKeyId, accountCount);
            
            if (accountCount == 0)
            {
                newAccount.IsActive = true;
                _logger.LogInformation("Primera cuenta para esta API Key, marcada como activa");
            }
            else
            {
                newAccount.IsActive = false;
                _logger.LogInformation("No es la primera cuenta, marcada como inactiva");
            }
            
            _logger.LogDebug("Agregando cuenta al DbContext - Estado: {State}", _dbContext.Entry(newAccount).State);
            _dbContext.EmailAccounts.Add(newAccount);
            _logger.LogDebug("Cuenta agregada al DbContext - Estado después de Add: {State}", _dbContext.Entry(newAccount).State);
            
            try
            {
                _logger.LogDebug("Guardando cambios en BD (SaveChangesAsync)");
                var rowsAffected = await _dbContext.SaveChangesAsync();
                _logger.LogInformation("Cambios guardados en BD - Filas afectadas: {RowsAffected}, AccountId generado: {AccountId}", 
                    rowsAffected, newAccount.Id);
                
                // Verificar que realmente se guardó
                if (newAccount.Id == 0)
                {
                    _logger.LogError("ERROR CRÍTICO: AccountId sigue siendo 0 después de SaveChangesAsync. La cuenta NO se guardó.");
                    throw new InvalidOperationException("La cuenta no se guardó correctamente en la base de datos");
                }
                
                // Verificar que existe en la BD
                var savedAccount = await _dbContext.EmailAccounts
                    .FirstOrDefaultAsync(a => a.Id == newAccount.Id && a.ApiKeyId == apiKeyId);
                
                if (savedAccount == null)
                {
                    _logger.LogError("ERROR CRÍTICO: La cuenta con Id {AccountId} no se encuentra en la base de datos después de guardar", newAccount.Id);
                    throw new InvalidOperationException($"La cuenta con Id {newAccount.Id} no se encuentra en la base de datos después de guardar");
                }
                
                _logger.LogInformation("VERIFICACIÓN EXITOSA: La cuenta se guardó correctamente - Id: {AccountId}, Email: {Email}", 
                    savedAccount.Id, savedAccount.Email);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ERROR al guardar cuenta en BD - Email: {Email}, Provider: {Provider}, ApiKeyId: {ApiKeyId}", 
                    account.Email, account.Provider, apiKeyId);
                _logger.LogError(ex, "Exception Type: {ExceptionType}, Message: {Message}, StackTrace: {StackTrace}", 
                    ex.GetType().Name, ex.Message, ex.StackTrace);
                if (ex.InnerException != null)
                {
                    _logger.LogError(ex, "InnerException - Type: {InnerExceptionType}, Message: {InnerExceptionMessage}", 
                        ex.InnerException.GetType().Name, ex.InnerException.Message);
                }
                throw;
            }

            // Si es la primera cuenta, guardar en sesión
            if (accountCount == 0)
            {
                var httpContext = GetHttpContext();
                if (httpContext != null)
                {
                    httpContext.Session.SetString(ACTIVE_ACCOUNT_SESSION_KEY, newAccount.Id.ToString());
                    _logger.LogInformation("Cuenta activa guardada en sesión - AccountId: {AccountId}", newAccount.Id);
                }
                else
                {
                    _logger.LogWarning("No se pudo obtener HttpContext para guardar cuenta activa en sesión");
                }
            }
            
            _logger.LogInformation("Cuenta guardada exitosamente en BD - Email: {Email}, Provider: {Provider}, ApiKeyId: {ApiKeyId}, AccountId: {AccountId}, IsActive: {IsActive}", 
                newAccount.Email, newAccount.Provider, apiKeyId, newAccount.Id, newAccount.IsActive);
            _logger.LogInformation("--- FIN AddAccountAsyncInternal (Nueva cuenta) ---");
            
            return MapToModel(newAccount) as EmailAccount;
        }

        public async Task<bool> UpdateAccountAsync(EmailAccount account)
        {
            var accountModel = account as EmailAccountModel ?? new EmailAccountModel
            {
                Id = account.Id,
                Email = account.Email,
                Provider = account.Provider,
                ProviderName = account.ProviderName,
                AccessToken = account.AccessToken,
                RefreshToken = account.RefreshToken,
                TokenExpiresAt = account.TokenExpiresAt,
                IsActive = account.IsActive,
                CreatedAt = account.CreatedAt,
                LastUsedAt = account.LastUsedAt,
                DisplayName = account.DisplayName,
                Icon = account.Icon,
                Color = account.Color
            };
            
            return await UpdateAccountAsyncInternal(accountModel);
        }
        
        private async Task<bool> UpdateAccountAsyncInternal(EmailAccountModel account)
        {
            var apiKeyId = await GetApiKeyIdAsync();
            if (!apiKeyId.HasValue) return false;

            if (!int.TryParse(account.Id, out int id)) return false;

            var existingAccount = await _dbContext.EmailAccounts
                .FirstOrDefaultAsync(a => a.Id == id && a.ApiKeyId == apiKeyId.Value);
            
            if (existingAccount == null) return false;

            existingAccount.Email = account.Email;
            existingAccount.AccessToken = account.AccessToken;
            existingAccount.RefreshToken = account.RefreshToken;
            existingAccount.TokenExpiresAt = account.TokenExpiresAt;
            existingAccount.DisplayName = account.DisplayName;
            existingAccount.LastUsedAt = DateTime.UtcNow;
            existingAccount.UpdatedAt = DateTime.UtcNow;
            
            await _dbContext.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeleteAccountAsync(string accountId)
        {
            var apiKeyId = await GetApiKeyIdAsync();
            if (!apiKeyId.HasValue) return false;

            if (!int.TryParse(accountId, out int id)) return false;

            var accountToDelete = await _dbContext.EmailAccounts
                .FirstOrDefaultAsync(a => a.Id == id && a.ApiKeyId == apiKeyId.Value);
            
            if (accountToDelete == null) return false;

            var wasActive = accountToDelete.IsActive;
            _dbContext.EmailAccounts.Remove(accountToDelete);
            await _dbContext.SaveChangesAsync();

            // Si se eliminó la cuenta activa, establecer otra como activa
            if (wasActive)
            {
                var remainingAccounts = await _dbContext.EmailAccounts
                    .Where(a => a.ApiKeyId == apiKeyId.Value)
                    .ToListAsync();

                if (remainingAccounts.Count > 0)
                {
                    var newActiveAccount = remainingAccounts.First();
                    newActiveAccount.IsActive = true;
                    await _dbContext.SaveChangesAsync();
                    
                    var httpContext = GetHttpContext();
                    if (httpContext != null)
                    {
                        httpContext.Session.SetString(ACTIVE_ACCOUNT_SESSION_KEY, newActiveAccount.Id.ToString());
                    }
                }
                else
                {
                    // Si no quedan cuentas, limpiar la cuenta activa
                    var httpContext = GetHttpContext();
                    httpContext?.Session.Remove(ACTIVE_ACCOUNT_SESSION_KEY);
                }
            }
            
            return true;
        }

        public async Task<bool> SetActiveAccountAsync(string accountId)
        {
            var apiKeyId = await GetApiKeyIdAsync();
            if (!apiKeyId.HasValue) return false;

            if (!int.TryParse(accountId, out int id)) return false;

            var account = await _dbContext.EmailAccounts
                .FirstOrDefaultAsync(a => a.Id == id && a.ApiKeyId == apiKeyId.Value);
            
            if (account == null) return false;

            // Desactivar todas las cuentas de esta API Key
            var allAccounts = await _dbContext.EmailAccounts
                .Where(a => a.ApiKeyId == apiKeyId.Value)
                .ToListAsync();

            foreach (var acc in allAccounts)
            {
                acc.IsActive = false;
            }

            // Activar la cuenta seleccionada
            account.IsActive = true;
            account.LastUsedAt = DateTime.UtcNow;
            account.UpdatedAt = DateTime.UtcNow;

            await _dbContext.SaveChangesAsync();

            var httpContext = GetHttpContext();
            if (httpContext != null)
            {
                httpContext.Session.SetString(ACTIVE_ACCOUNT_SESSION_KEY, accountId);
            }

            return true;
        }

        public async Task<List<EmailAccount>> GetAccountsByProviderAsync(string provider)
        {
            var apiKeyId = await GetApiKeyIdAsync();
            if (!apiKeyId.HasValue) return new List<EmailAccountModel>();

            var accounts = await _dbContext.EmailAccounts
                .Where(a => a.ApiKeyId == apiKeyId.Value && a.Provider == provider)
                .OrderByDescending(a => a.IsActive)
                .ThenByDescending(a => a.LastUsedAt)
                .ToListAsync();

            return accounts.Select(a => MapToModel(a) as EmailAccount).ToList();
        }
    }
}
