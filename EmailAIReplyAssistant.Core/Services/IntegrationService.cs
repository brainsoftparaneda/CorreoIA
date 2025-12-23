using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;
using EmailAIReplyAssistant.Models;
using System.Text.Json;
using System.Net.Http.Json;

namespace EmailAIReplyAssistant.Core.Services
{
    public class IntegrationService : IIntegrationService
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<IntegrationService> _logger;
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILoggerFactory _loggerFactory;
        private readonly Dictionary<string, IIntegrationProvider> _providers;

        // Catálogo de integraciones disponibles
        private static readonly List<IntegrationCatalogModel> _catalog = new List<IntegrationCatalogModel>
        {
            new IntegrationCatalogModel
            {
                Id = "slack",
                Name = "Slack",
                Description = "Envía notificaciones y mensajes a canales de Slack",
                Icon = "fab fa-slack",
                Color = "bg-purple-500",
                RequiresOAuth = true,
                Features = new List<string>
                {
                    "Notificaciones de emails importantes",
                    "Envío de respuestas a canales",
                    "Alertas de reglas ejecutadas"
                },
                IsAvailable = true
            },
            new IntegrationCatalogModel
            {
                Id = "trello",
                Name = "Trello",
                Description = "Crea tarjetas en Trello desde emails",
                Icon = "fab fa-trello",
                Color = "bg-blue-500",
                RequiresOAuth = true,
                Features = new List<string>
                {
                    "Crear tarjetas desde emails",
                    "Sincronizar comentarios",
                    "Actualizar estados"
                },
                IsAvailable = true
            },
            new IntegrationCatalogModel
            {
                Id = "google_calendar",
                Name = "Google Calendar",
                Description = "Sincroniza eventos y reuniones con Google Calendar",
                Icon = "fab fa-google",
                Color = "bg-red-500",
                RequiresOAuth = true,
                Features = new List<string>
                {
                    "Crear eventos desde emails",
                    "Sincronizar calendarios",
                    "Recordatorios automáticos"
                },
                IsAvailable = true
            }
        };

        public IntegrationService(
            ApplicationDbContext dbContext,
            ILogger<IntegrationService> logger,
            IConfiguration configuration,
            IHttpClientFactory httpClientFactory,
            ILoggerFactory loggerFactory)
        {
            _dbContext = dbContext;
            _logger = logger;
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _loggerFactory = loggerFactory;
            _providers = new Dictionary<string, IIntegrationProvider>
            {
                ["slack"] = new SlackIntegrationProvider(_configuration, _httpClientFactory, _loggerFactory.CreateLogger<SlackIntegrationProvider>()),
                ["trello"] = new TrelloIntegrationProvider(_configuration, _httpClientFactory, _loggerFactory.CreateLogger<TrelloIntegrationProvider>()),
                ["google_calendar"] = new GoogleCalendarIntegrationProvider(_configuration, _httpClientFactory, _loggerFactory.CreateLogger<GoogleCalendarIntegrationProvider>())
            };
        }

        public async Task<List<IntegrationCatalogModel>> GetAvailableIntegrationsAsync()
        {
            return await Task.FromResult(_catalog.Where(i => i.IsAvailable).ToList());
        }

        public async Task<List<IntegrationModel>> GetUserIntegrationsAsync(int userId)
        {
            try
            {
                var integrations = await _dbContext.Integrations
                    .Where(i => i.UserId == userId)
                    .OrderByDescending(i => i.CreatedAt)
                    .ToListAsync();

                return integrations.Select(i => MapToIntegrationModel(i)).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo integraciones para usuario {UserId}", userId);
                return new List<IntegrationModel>();
            }
        }

        public async Task<IntegrationModel?> GetIntegrationAsync(int userId, string integrationId)
        {
            try
            {
                if (!int.TryParse(integrationId, out var id))
                {
                    return null;
                }

                var integration = await _dbContext.Integrations
                    .FirstOrDefaultAsync(i => i.Id == id && i.UserId == userId);

                return integration != null ? MapToIntegrationModel(integration) : null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo integración {IntegrationId}", integrationId);
                return null;
            }
        }

        public async Task<IntegrationModel> CreateIntegrationAsync(int userId, CreateIntegrationRequest request)
        {
            try
            {
                if (!_providers.ContainsKey(request.IntegrationType))
                {
                    throw new ArgumentException($"Tipo de integración no soportado: {request.IntegrationType}");
                }

                var integration = new Integration
                {
                    UserId = userId,
                    IntegrationType = request.IntegrationType,
                    Name = request.Name,
                    Status = "pending",
                    ConfigurationJson = JsonSerializer.Serialize(request.Configuration),
                    IsActive = false,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                _dbContext.Integrations.Add(integration);
                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("Integración creada: {IntegrationId} para usuario {UserId}", integration.Id, userId);

                return MapToIntegrationModel(integration);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creando integración para usuario {UserId}", userId);
                throw;
            }
        }

        public async Task<IntegrationModel> UpdateIntegrationAsync(int userId, UpdateIntegrationRequest request)
        {
            try
            {
                if (!int.TryParse(request.Id, out var id))
                {
                    throw new ArgumentException("ID de integración inválido");
                }

                var integration = await _dbContext.Integrations
                    .FirstOrDefaultAsync(i => i.Id == id && i.UserId == userId);

                if (integration == null)
                {
                    throw new KeyNotFoundException("Integración no encontrada");
                }

                integration.Name = request.Name;
                integration.ConfigurationJson = JsonSerializer.Serialize(request.Configuration);
                integration.UpdatedAt = DateTime.UtcNow;

                await _dbContext.SaveChangesAsync();

                return MapToIntegrationModel(integration);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando integración {IntegrationId}", request.Id);
                throw;
            }
        }

        public async Task<bool> DeleteIntegrationAsync(int userId, string integrationId)
        {
            try
            {
                if (!int.TryParse(integrationId, out var id))
                {
                    return false;
                }

                var integration = await _dbContext.Integrations
                    .Include(i => i.Logs)
                    .Include(i => i.Webhooks)
                    .FirstOrDefaultAsync(i => i.Id == id && i.UserId == userId);

                if (integration == null)
                {
                    return false;
                }

                _dbContext.Integrations.Remove(integration);
                await _dbContext.SaveChangesAsync();

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando integración {IntegrationId}", integrationId);
                return false;
            }
        }

        public async Task<bool> ActivateIntegrationAsync(int userId, string integrationId)
        {
            try
            {
                if (!int.TryParse(integrationId, out var id))
                {
                    return false;
                }

                var integration = await _dbContext.Integrations
                    .FirstOrDefaultAsync(i => i.Id == id && i.UserId == userId);

                if (integration == null)
                {
                    return false;
                }

                // Probar conexión antes de activar
                var testResult = await TestConnectionAsync(userId, integrationId);
                if (!testResult)
                {
                    return false;
                }

                integration.IsActive = true;
                integration.Status = "active";
                integration.UpdatedAt = DateTime.UtcNow;

                await _dbContext.SaveChangesAsync();
                await LogIntegrationEventAsync(id, "activation", "success", "Integración activada exitosamente");

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error activando integración {IntegrationId}", integrationId);
                return false;
            }
        }

        public async Task<bool> DeactivateIntegrationAsync(int userId, string integrationId)
        {
            try
            {
                if (!int.TryParse(integrationId, out var id))
                {
                    return false;
                }

                var integration = await _dbContext.Integrations
                    .FirstOrDefaultAsync(i => i.Id == id && i.UserId == userId);

                if (integration == null)
                {
                    return false;
                }

                integration.IsActive = false;
                integration.Status = "inactive";
                integration.UpdatedAt = DateTime.UtcNow;

                await _dbContext.SaveChangesAsync();
                await LogIntegrationEventAsync(id, "deactivation", "success", "Integración desactivada");

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error desactivando integración {IntegrationId}", integrationId);
                return false;
            }
        }

        public async Task<bool> TestConnectionAsync(int userId, string integrationId)
        {
            try
            {
                if (!int.TryParse(integrationId, out var id))
                {
                    return false;
                }

                var integration = await _dbContext.Integrations
                    .FirstOrDefaultAsync(i => i.Id == id && i.UserId == userId);

                if (integration == null)
                {
                    return false;
                }

                if (!_providers.ContainsKey(integration.IntegrationType))
                {
                    return false;
                }

                var provider = _providers[integration.IntegrationType];
                var testResult = await provider.TestConnectionAsync(integration);

                if (testResult)
                {
                    integration.Status = "active";
                    integration.LastError = null;
                    integration.RetryCount = 0;
                }
                else
                {
                    integration.Status = "error";
                    integration.LastError = "Error en prueba de conexión";
                }

                integration.UpdatedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();

                await LogIntegrationEventAsync(id, "test_connection", testResult ? "success" : "error", 
                    testResult ? "Conexión exitosa" : "Error en conexión");

                return testResult;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error probando conexión de integración {IntegrationId}", integrationId);
                return false;
            }
        }

        public async Task<bool> SyncIntegrationAsync(int userId, SyncRequest request)
        {
            try
            {
                if (!int.TryParse(request.IntegrationId, out var id))
                {
                    return false;
                }

                var integration = await _dbContext.Integrations
                    .FirstOrDefaultAsync(i => i.Id == id && i.UserId == userId && i.IsActive);

                if (integration == null)
                {
                    return false;
                }

                if (!_providers.ContainsKey(integration.IntegrationType))
                {
                    return false;
                }

                var provider = _providers[integration.IntegrationType];
                var syncResult = await provider.SyncAsync(integration, request.SyncType);

                integration.LastSyncAt = DateTime.UtcNow;
                integration.UpdatedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();

                await LogIntegrationEventAsync(id, "sync", syncResult ? "success" : "error",
                    syncResult ? $"Sincronización {request.SyncType} exitosa" : "Error en sincronización");

                return syncResult;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sincronizando integración {IntegrationId}", request.IntegrationId);
                return false;
            }
        }

        public async Task<string> GetOAuthUrlAsync(int userId, string integrationType)
        {
            if (!_providers.ContainsKey(integrationType))
            {
                throw new ArgumentException($"Tipo de integración no soportado: {integrationType}");
            }

            var provider = _providers[integrationType];
            var baseUrl = _configuration["AppSettings:BaseUrl"] ?? "https://localhost:8080";
            var redirectUri = $"{baseUrl}/integrations/oauth/callback?type={integrationType}&userId={userId}";

            return await provider.GetOAuthUrlAsync(redirectUri, userId.ToString());
        }

        public async Task<bool> HandleOAuthCallbackAsync(int userId, string integrationType, string code, string? state)
        {
            try
            {
                if (!_providers.ContainsKey(integrationType))
                {
                    return false;
                }

                var provider = _providers[integrationType];
                var baseUrl = _configuration["AppSettings:BaseUrl"] ?? "https://localhost:8080";
                var redirectUri = $"{baseUrl}/integrations/oauth/callback?type={integrationType}&userId={userId}";

                var tokens = await provider.ExchangeCodeForTokensAsync(code, redirectUri);

                if (tokens == null)
                {
                    return false;
                }

                // Buscar o crear integración
                var integration = await _dbContext.Integrations
                    .FirstOrDefaultAsync(i => i.UserId == userId && i.IntegrationType == integrationType);

                if (integration == null)
                {
                    var catalogItem = _catalog.FirstOrDefault(c => c.Id == integrationType);
                    integration = new Integration
                    {
                        UserId = userId,
                        IntegrationType = integrationType,
                        Name = catalogItem?.Name ?? integrationType,
                        Status = "active",
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    };
                    _dbContext.Integrations.Add(integration);
                }

                integration.AccessToken = tokens.AccessToken;
                integration.RefreshToken = tokens.RefreshToken;
                integration.TokenExpiresAt = tokens.ExpiresAt;
                integration.Status = "active";
                integration.IsActive = true;
                integration.UpdatedAt = DateTime.UtcNow;

                await _dbContext.SaveChangesAsync();
                await LogIntegrationEventAsync(integration.Id, "oauth_callback", "success", "OAuth completado exitosamente");

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error manejando callback OAuth para {IntegrationType}", integrationType);
                return false;
            }
        }

        public async Task<List<EmailAIReplyAssistant.Data.Models.IntegrationLog>> GetIntegrationLogsAsync(int userId, string integrationId, int limit = 50)
        {
            try
            {
                if (!int.TryParse(integrationId, out var id))
                {
                    return new List<IntegrationLog>();
                }

                var logs = await _dbContext.IntegrationLogs
                    .Where(l => l.IntegrationId == id && l.Integration.UserId == userId)
                    .OrderByDescending(l => l.CreatedAt)
                    .Take(limit)
                    .ToListAsync();

                return logs;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo logs de integración");
                return new List<IntegrationLog>();
            }
        }

        public async Task<bool> CreateWebhookAsync(int userId, WebhookRequest request)
        {
            try
            {
                var integration = await _dbContext.Integrations
                    .FirstOrDefaultAsync(i => i.Id == request.IntegrationId && i.UserId == userId);

                if (integration == null)
                {
                    return false;
                }

                var webhook = new Webhook
                {
                    IntegrationId = request.IntegrationId,
                    WebhookUrl = request.WebhookUrl,
                    EventType = request.EventType,
                    Secret = request.Secret,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                _dbContext.Webhooks.Add(webhook);
                await _dbContext.SaveChangesAsync();

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creando webhook");
                return false;
            }
        }

        public async Task<bool> DeleteWebhookAsync(int userId, int webhookId)
        {
            try
            {
                var webhook = await _dbContext.Webhooks
                    .Include(w => w.Integration)
                    .FirstOrDefaultAsync(w => w.Id == webhookId && w.Integration.UserId == userId);

                if (webhook == null)
                {
                    return false;
                }

                _dbContext.Webhooks.Remove(webhook);
                await _dbContext.SaveChangesAsync();

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando webhook");
                return false;
            }
        }

        public async Task<bool> TriggerWebhookAsync(int integrationId, string eventType, Dictionary<string, object> payload)
        {
            try
            {
                var webhooks = await _dbContext.Webhooks
                    .Where(w => w.IntegrationId == integrationId && 
                               w.EventType == eventType && 
                               w.IsActive)
                    .ToListAsync();

                if (!webhooks.Any())
                {
                    return true; // No hay webhooks, no es un error
                }

                var httpClient = _httpClientFactory.CreateClient();
                var tasks = new List<Task<bool>>();

                foreach (var webhook in webhooks)
                {
                    tasks.Add(SendWebhookAsync(httpClient, webhook, payload));
                }

                var results = await Task.WhenAll(tasks);
                var successCount = results.Count(r => r);

                // Actualizar estadísticas
                foreach (var webhook in webhooks)
                {
                    webhook.LastTriggeredAt = DateTime.UtcNow;
                    if (results[webhooks.IndexOf(webhook)])
                    {
                        webhook.SuccessCount++;
                    }
                    else
                    {
                        webhook.FailureCount++;
                    }
                    webhook.UpdatedAt = DateTime.UtcNow;
                }

                await _dbContext.SaveChangesAsync();

                return successCount > 0;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error disparando webhooks");
                return false;
            }
        }

        private async Task<bool> SendWebhookAsync(HttpClient httpClient, Webhook webhook, Dictionary<string, object> payload)
        {
            try
            {
                var request = new HttpRequestMessage(HttpMethod.Post, webhook.WebhookUrl)
                {
                    Content = JsonContent.Create(payload)
                };

                if (!string.IsNullOrEmpty(webhook.Secret))
                {
                    // Agregar header de autenticación si hay secret
                    request.Headers.Add("X-Webhook-Secret", webhook.Secret);
                }

                var response = await httpClient.SendAsync(request);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error enviando webhook a {WebhookUrl}", webhook.WebhookUrl);
                return false;
            }
        }

        private async Task LogIntegrationEventAsync(int integrationId, string eventType, string status, string message)
        {
            try
            {
                var log = new IntegrationLog
                {
                    IntegrationId = integrationId,
                    EventType = eventType,
                    Status = status,
                    Message = message,
                    CreatedAt = DateTime.UtcNow
                };

                _dbContext.IntegrationLogs.Add(log);
                await _dbContext.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error registrando log de integración");
            }
        }

        private IntegrationModel MapToIntegrationModel(Integration integration)
        {
            var config = new Dictionary<string, object>();
            if (!string.IsNullOrEmpty(integration.ConfigurationJson))
            {
                try
                {
                    config = JsonSerializer.Deserialize<Dictionary<string, object>>(integration.ConfigurationJson) ?? new Dictionary<string, object>();
                }
                catch { }
            }

            return new IntegrationModel
            {
                Id = integration.Id.ToString(),
                IntegrationType = integration.IntegrationType,
                Name = integration.Name,
                Status = integration.Status,
                IsActive = integration.IsActive,
                CreatedAt = integration.CreatedAt,
                UpdatedAt = integration.UpdatedAt,
                LastSyncAt = integration.LastSyncAt,
                LastError = integration.LastError,
                Configuration = config
            };
        }
    }

    // Interfaces y proveedores de integración
    public interface IIntegrationProvider
    {
        Task<string> GetOAuthUrlAsync(string redirectUri, string state);
        Task<OAuthTokens?> ExchangeCodeForTokensAsync(string code, string redirectUri);
        Task<bool> TestConnectionAsync(Integration integration);
        Task<bool> SyncAsync(Integration integration, string syncType);
    }

    public class OAuthTokens
    {
        public string AccessToken { get; set; } = string.Empty;
        public string? RefreshToken { get; set; }
        public DateTime? ExpiresAt { get; set; }
    }

    public class SlackIntegrationProvider : IIntegrationProvider
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<SlackIntegrationProvider> _logger;

        public SlackIntegrationProvider(IConfiguration configuration, IHttpClientFactory httpClientFactory, ILogger<SlackIntegrationProvider> logger)
        {
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        public async Task<string> GetOAuthUrlAsync(string redirectUri, string state)
        {
            var clientId = _configuration["Slack:ClientId"] ?? "";
            var scopes = "chat:write,channels:read,users:read";
            return $"https://slack.com/oauth/v2/authorize?client_id={clientId}&scope={scopes}&redirect_uri={Uri.EscapeDataString(redirectUri)}&state={state}";
        }

        public async Task<OAuthTokens?> ExchangeCodeForTokensAsync(string code, string redirectUri)
        {
            try
            {
                var clientId = _configuration["Slack:ClientId"] ?? "";
                var clientSecret = _configuration["Slack:ClientSecret"] ?? "";
                var httpClient = _httpClientFactory.CreateClient();

                var response = await httpClient.PostAsync("https://slack.com/api/oauth.v2.access", new FormUrlEncodedContent(new[]
                {
                    new KeyValuePair<string, string>("code", code),
                    new KeyValuePair<string, string>("client_id", clientId),
                    new KeyValuePair<string, string>("client_secret", clientSecret),
                    new KeyValuePair<string, string>("redirect_uri", redirectUri)
                }));

                var content = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<JsonElement>(content);

                if (result.TryGetProperty("ok", out var ok) && ok.GetBoolean())
                {
                    var accessToken = result.GetProperty("authed_user").GetProperty("access_token").GetString();
                    return new OAuthTokens
                    {
                        AccessToken = accessToken ?? "",
                        ExpiresAt = DateTime.UtcNow.AddDays(90) // Tokens de Slack no expiran normalmente
                    };
                }

                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error intercambiando código de Slack");
                return null;
            }
        }

        public async Task<bool> TestConnectionAsync(Integration integration)
        {
            try
            {
                if (string.IsNullOrEmpty(integration.AccessToken))
                {
                    return false;
                }

                var httpClient = _httpClientFactory.CreateClient();
                httpClient.DefaultRequestHeaders.Authorization = 
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", integration.AccessToken);

                var response = await httpClient.GetAsync("https://slack.com/api/auth.test");
                var content = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<JsonElement>(content);

                return result.TryGetProperty("ok", out var ok) && ok.GetBoolean();
            }
            catch
            {
                return false;
            }
        }

        public async Task<bool> SyncAsync(Integration integration, string syncType)
        {
            // Implementar sincronización con Slack
            await Task.Delay(1000); // Simular sincronización
            return true;
        }
    }

    public class TrelloIntegrationProvider : IIntegrationProvider
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<TrelloIntegrationProvider> _logger;

        public TrelloIntegrationProvider(IConfiguration configuration, IHttpClientFactory httpClientFactory, ILogger<TrelloIntegrationProvider> logger)
        {
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        public async Task<string> GetOAuthUrlAsync(string redirectUri, string state)
        {
            var apiKey = _configuration["Trello:ApiKey"] ?? "";
            var scopes = "read,write";
            return $"https://trello.com/1/OAuthAuthorizeToken?key={apiKey}&name=EmailAIReplyAssistant&expiration=never&response_type=token&scope={scopes}&redirect_uri={Uri.EscapeDataString(redirectUri)}&state={state}";
        }

        public async Task<OAuthTokens?> ExchangeCodeForTokensAsync(string code, string redirectUri)
        {
            // Trello usa token directo en algunos casos
            return new OAuthTokens
            {
                AccessToken = code, // En Trello, el token puede venir directamente
                ExpiresAt = null // Tokens de Trello no expiran
            };
        }

        public async Task<bool> TestConnectionAsync(Integration integration)
        {
            try
            {
                if (string.IsNullOrEmpty(integration.AccessToken))
                {
                    return false;
                }

                var apiKey = _configuration["Trello:ApiKey"] ?? "";
                var httpClient = _httpClientFactory.CreateClient();
                var response = await httpClient.GetAsync($"https://api.trello.com/1/members/me?key={apiKey}&token={integration.AccessToken}");

                return response.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }

        public async Task<bool> SyncAsync(Integration integration, string syncType)
        {
            await Task.Delay(1000);
            return true;
        }
    }

    public class GoogleCalendarIntegrationProvider : IIntegrationProvider
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<GoogleCalendarIntegrationProvider> _logger;

        public GoogleCalendarIntegrationProvider(IConfiguration configuration, IHttpClientFactory httpClientFactory, ILogger<GoogleCalendarIntegrationProvider> logger)
        {
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        public async Task<string> GetOAuthUrlAsync(string redirectUri, string state)
        {
            var clientId = _configuration["GoogleOAuth:ClientId"] ?? "";
            var scopes = "https://www.googleapis.com/auth/calendar";
            return $"https://accounts.google.com/o/oauth2/v2/auth?client_id={clientId}&redirect_uri={Uri.EscapeDataString(redirectUri)}&response_type=code&scope={Uri.EscapeDataString(scopes)}&access_type=offline&prompt=consent&state={state}";
        }

        public async Task<OAuthTokens?> ExchangeCodeForTokensAsync(string code, string redirectUri)
        {
            try
            {
                var clientId = _configuration["GoogleOAuth:ClientId"] ?? "";
                var clientSecret = _configuration["GoogleOAuth:ClientSecret"] ?? "";
                var httpClient = _httpClientFactory.CreateClient();

                var response = await httpClient.PostAsync("https://oauth2.googleapis.com/token", new FormUrlEncodedContent(new[]
                {
                    new KeyValuePair<string, string>("code", code),
                    new KeyValuePair<string, string>("client_id", clientId),
                    new KeyValuePair<string, string>("client_secret", clientSecret),
                    new KeyValuePair<string, string>("redirect_uri", redirectUri),
                    new KeyValuePair<string, string>("grant_type", "authorization_code")
                }));

                var content = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<JsonElement>(content);

                if (result.TryGetProperty("access_token", out var accessToken))
                {
                    var expiresIn = result.TryGetProperty("expires_in", out var exp) ? exp.GetInt32() : 3600;
                    return new OAuthTokens
                    {
                        AccessToken = accessToken.GetString() ?? "",
                        RefreshToken = result.TryGetProperty("refresh_token", out var refresh) ? refresh.GetString() : null,
                        ExpiresAt = DateTime.UtcNow.AddSeconds(expiresIn)
                    };
                }

                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error intercambiando código de Google Calendar");
                return null;
            }
        }

        public async Task<bool> TestConnectionAsync(Integration integration)
        {
            try
            {
                if (string.IsNullOrEmpty(integration.AccessToken))
                {
                    return false;
                }

                var httpClient = _httpClientFactory.CreateClient();
                httpClient.DefaultRequestHeaders.Authorization = 
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", integration.AccessToken);

                var response = await httpClient.GetAsync("https://www.googleapis.com/calendar/v3/users/me/calendarList");
                return response.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }

        public async Task<bool> SyncAsync(Integration integration, string syncType)
        {
            await Task.Delay(1000);
            return true;
        }
    }
}

