using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Http;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;
using EmailAIReplyAssistant.Models;
using EmailAccountEntity = EmailAIReplyAssistant.Data.Models.EmailAccount;

namespace EmailAIReplyAssistant.Core.Services
{
    /// <summary>
    /// Helper para obtener EmailService configurado con tokens de cuenta específica
    /// </summary>
    public class MobileEmailServiceHelper
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<MobileEmailServiceHelper> _logger;

        public MobileEmailServiceHelper(
            ApplicationDbContext dbContext,
            IServiceProvider serviceProvider,
            ILogger<MobileEmailServiceHelper> logger)
        {
            _dbContext = dbContext;
            _serviceProvider = serviceProvider;
            _logger = logger;
        }

        /// <summary>
        /// Obtiene el EmailService configurado para una cuenta específica
        /// </summary>
        public async Task<(IEmailService? service, EmailAccountEntity? account)> GetEmailServiceForAccountAsync(
            string apiKey, 
            string? accountId = null, 
            string? provider = null)
        {
            try
            {
                // Obtener la API Key entity
                var apiKeyEntity = await _dbContext.ApiKeys
                    .FirstOrDefaultAsync(k => k.Key == apiKey);

                if (apiKeyEntity == null)
                {
                    _logger.LogWarning("API Key no encontrada: {ApiKey}", apiKey?.Substring(0, Math.Min(10, apiKey?.Length ?? 0)) + "...");
                    return (null, null);
                }

                // Buscar la cuenta de email
                EmailAccountEntity? account = null;

                if (!string.IsNullOrEmpty(accountId) && int.TryParse(accountId, out int accountIdInt))
                {
                    // Buscar cuenta específica por ID
                    account = await _dbContext.EmailAccounts
                        .FirstOrDefaultAsync(a => a.Id == accountIdInt && a.ApiKeyId == apiKeyEntity.Id);
                }
                else if (!string.IsNullOrEmpty(provider))
                {
                    // Buscar cuenta activa del proveedor especificado
                    account = await _dbContext.EmailAccounts
                        .Where(a => a.ApiKeyId == apiKeyEntity.Id && 
                                   a.Provider == provider && 
                                   a.IsActive)
                        .OrderByDescending(a => a.LastUsedAt)
                        .FirstOrDefaultAsync();
                }
                else
                {
                    // Buscar cuenta activa (cualquier proveedor)
                    account = await _dbContext.EmailAccounts
                        .Where(a => a.ApiKeyId == apiKeyEntity.Id && a.IsActive)
                        .OrderByDescending(a => a.LastUsedAt)
                        .FirstOrDefaultAsync();
                }

                if (account == null)
                {
                    _logger.LogWarning("No se encontró cuenta de email para API Key");
                    return (null, null);
                }

                // Verificar y refrescar token si es necesario
                if (account.TokenExpiresAt.HasValue && account.TokenExpiresAt.Value <= DateTime.UtcNow.AddMinutes(5))
                {
                    _logger.LogInformation("Token expirado, intentando refrescar para cuenta {AccountId}", account.Id);
                    account = await RefreshAccountTokenAsync(account);
                }

                if (string.IsNullOrEmpty(account.AccessToken))
                {
                    _logger.LogWarning("No hay token de acceso disponible para cuenta {AccountId}", account.Id);
                    return (null, account);
                }

                // Crear EmailService según el proveedor
                IEmailService? emailService = null;

                if (account.Provider == "Gmail")
                {
                    var gmailService = _serviceProvider.GetRequiredService<GmailAuthService>();
                    // Configurar token en el servicio (necesitamos un método para esto)
                    emailService = await ConfigureGmailServiceAsync(gmailService, account);
                }
                else if (account.Provider == "Outlook365")
                {
                    var outlookService = _serviceProvider.GetRequiredService<Outlook365AuthServiceWeb>();
                    emailService = await ConfigureOutlookServiceAsync(outlookService, account);
                }

                return (emailService, account);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo EmailService para cuenta");
                return (null, null);
            }
        }

        private async Task<EmailAccountEntity> RefreshAccountTokenAsync(EmailAccountEntity account)
        {
            try
            {
                if (string.IsNullOrEmpty(account.RefreshToken))
                {
                    _logger.LogWarning("No hay refresh token disponible para cuenta {AccountId}. Se requiere reautenticación.", account.Id);
                    return account; // Retornar sin cambios, requerirá reautenticación
                }

                string? newAccessToken = null;
                string? newRefreshToken = null;
                DateTime? newExpiresAt = null;

                if (account.Provider == "Gmail")
                {
                    var gmailService = _serviceProvider.GetRequiredService<GmailAuthService>();
                    try
                    {
                        newAccessToken = await gmailService.RefreshTokenAsync(account.RefreshToken);
                        if (!string.IsNullOrEmpty(newAccessToken))
                        {
                            newExpiresAt = DateTime.UtcNow.AddHours(1); // Tokens de Gmail suelen durar 1 hora
                            _logger.LogInformation("Token de Gmail refrescado exitosamente para cuenta {AccountId}", account.Id);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error al refrescar token de Gmail para cuenta {AccountId}. Puede requerir reautenticación.", account.Id);
                        // Si el refresh token también expiró, requerirá reautenticación
                        return account;
                    }
                }
                else if (account.Provider == "Outlook365")
                {
                    var outlookService = _serviceProvider.GetRequiredService<Outlook365AuthServiceWeb>();
                    try
                    {
                        newAccessToken = await outlookService.RefreshTokenAsync(account.RefreshToken);
                        if (!string.IsNullOrEmpty(newAccessToken))
                        {
                            newExpiresAt = DateTime.UtcNow.AddHours(1); // Tokens de Outlook suelen durar 1 hora
                            _logger.LogInformation("Token de Outlook365 refrescado exitosamente para cuenta {AccountId}", account.Id);
                            
                            // Intentar obtener el nuevo refresh token de la sesión si está disponible
                            var httpContextAccessor = _serviceProvider.GetRequiredService<IHttpContextAccessor>();
                            if (httpContextAccessor.HttpContext != null)
                            {
                                var newRefreshTokenFromSession = httpContextAccessor.HttpContext.Session.GetString("OutlookRefreshToken");
                                if (!string.IsNullOrEmpty(newRefreshTokenFromSession))
                                {
                                    newRefreshToken = newRefreshTokenFromSession;
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error al refrescar token de Outlook365 para cuenta {AccountId}. Puede requerir reautenticación.", account.Id);
                        // Si el refresh token también expiró, requerirá reautenticación
                        return account;
                    }
                }

                // Actualizar la cuenta con el nuevo token
                if (!string.IsNullOrEmpty(newAccessToken))
                {
                    account.AccessToken = newAccessToken;
                    if (!string.IsNullOrEmpty(newRefreshToken))
                    {
                        account.RefreshToken = newRefreshToken;
                    }
                    if (newExpiresAt.HasValue)
                    {
                        account.TokenExpiresAt = newExpiresAt;
                    }
                    account.UpdatedAt = DateTime.UtcNow;

                    // Guardar cambios en la base de datos
                    await _dbContext.SaveChangesAsync();
                    _logger.LogInformation("Token refrescado y guardado en base de datos para cuenta {AccountId}", account.Id);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error refrescando token para cuenta {AccountId}", account.Id);
            }

            return account;
        }

        private async Task<IEmailService> ConfigureGmailServiceAsync(GmailAuthService service, EmailAccountEntity account)
        {
            // Guardar token en sesión temporal para que el servicio lo use
            // IMPORTANTE: Usar las mismas claves que GmailAuthService espera
            var httpContextAccessor = _serviceProvider.GetRequiredService<IHttpContextAccessor>();
            if (httpContextAccessor.HttpContext != null)
            {
                var session = httpContextAccessor.HttpContext.Session;
                
                // Guardar AccessToken
                session.SetString("GmailAccessToken", account.AccessToken);
                
                // Guardar RefreshToken
                if (!string.IsNullOrEmpty(account.RefreshToken))
                {
                    session.SetString("GmailRefreshToken", account.RefreshToken);
                }
                
                // Guardar TokenExpiry (requerido por IsUserAuthenticated)
                if (account.TokenExpiresAt.HasValue)
                {
                    session.SetString("GmailTokenExpiry", account.TokenExpiresAt.Value.ToString("O")); // ISO 8601 format
                }
                else
                {
                    // Si no hay fecha de expiración, asumir que expira en 1 hora
                    session.SetString("GmailTokenExpiry", DateTime.UtcNow.AddHours(1).ToString("O"));
                }
                
                _logger.LogInformation("ConfigureGmailServiceAsync - Tokens configurados en sesión para cuenta {AccountId}. TokenExpiresAt: {TokenExpiresAt}", 
                    account.Id, account.TokenExpiresAt?.ToString("O") ?? "N/A");
            }

            return service;
        }

        private async Task<IEmailService> ConfigureOutlookServiceAsync(Outlook365AuthServiceWeb service, EmailAccountEntity account)
        {
            // Guardar token en sesión temporal para que el servicio lo use
            // IMPORTANTE: Usar las mismas claves que Outlook365AuthService espera
            var httpContextAccessor = _serviceProvider.GetRequiredService<IHttpContextAccessor>();
            if (httpContextAccessor.HttpContext != null)
            {
                var session = httpContextAccessor.HttpContext.Session;
                
                // Guardar AccessToken con la clave que el servicio espera
                session.SetString("AccessToken", account.AccessToken);
                session.SetString("OutlookAccessToken", account.AccessToken); // También guardar con el nombre alternativo
                
                // Guardar RefreshToken
                if (!string.IsNullOrEmpty(account.RefreshToken))
                {
                    session.SetString("OutlookRefreshToken", account.RefreshToken);
                }
                
                // Guardar TokenExpiry (requerido por IsUserAuthenticated)
                if (account.TokenExpiresAt.HasValue)
                {
                    session.SetString("TokenExpiry", account.TokenExpiresAt.Value.ToString("O")); // ISO 8601 format
                }
                else
                {
                    // Si no hay fecha de expiración, asumir que expira en 1 hora
                    session.SetString("TokenExpiry", DateTime.UtcNow.AddHours(1).ToString("O"));
                }
                
                _logger.LogInformation("ConfigureOutlookServiceAsync - Tokens configurados en sesión para cuenta {AccountId}. TokenExpiresAt: {TokenExpiresAt}", 
                    account.Id, account.TokenExpiresAt?.ToString("O") ?? "N/A");
            }

            return service;
        }
    }
}
