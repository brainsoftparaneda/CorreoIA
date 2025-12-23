using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;

namespace EmailAIReplyAssistant.Core.Services
{
    public class TokenRefreshService : ITokenRefreshService
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly Outlook365AuthServiceWeb _outlookService;
        private readonly GmailAuthService _gmailService;
        private readonly IEmailAccountService _emailAccountService;
        private readonly ILogger<TokenRefreshService> _logger;

        public TokenRefreshService(
            ApplicationDbContext dbContext,
            Outlook365AuthServiceWeb outlookService,
            GmailAuthService gmailService,
            IEmailAccountService emailAccountService,
            ILogger<TokenRefreshService> logger)
        {
            _dbContext = dbContext;
            _outlookService = outlookService;
            _gmailService = gmailService;
            _emailAccountService = emailAccountService;
            _logger = logger;
        }

        public async Task<bool> RefreshExpiredTokensAsync()
        {
            try
            {
                var now = DateTime.UtcNow;
                var accountsToRefresh = await _dbContext.EmailAccounts
                    .Where(a => a.IsActive && 
                               !string.IsNullOrEmpty(a.RefreshToken) &&
                               a.TokenExpiresAt.HasValue &&
                               a.TokenExpiresAt.Value <= now.AddMinutes(5)) // Refrescar 5 minutos antes de expirar
                    .ToListAsync();

                var refreshedCount = 0;
                foreach (var account in accountsToRefresh)
                {
                    try
                    {
                        var success = await RefreshAccountTokenAsync(account.Id);
                        if (success)
                        {
                            refreshedCount++;
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error refrescando token para cuenta {AccountId}", account.Id);
                    }
                }

                _logger.LogInformation("Refrescados {Count} tokens de {Total} cuentas", refreshedCount, accountsToRefresh.Count);
                return refreshedCount > 0;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error refrescando tokens expirados");
                return false;
            }
        }

        public async Task<bool> RefreshAccountTokenAsync(int accountId)
        {
            try
            {
                var account = await _dbContext.EmailAccounts.FindAsync(accountId);
                if (account == null)
                {
                    return false;
                }

                if (string.IsNullOrEmpty(account.RefreshToken))
                {
                    _logger.LogWarning("No hay refresh token para cuenta {AccountId}", accountId);
                    return false;
                }

                string? newAccessToken = null;
                DateTime? newExpiresAt = null;

                if (account.Provider == "Outlook365")
                {
                    newAccessToken = await _outlookService.RefreshTokenAsync(account.RefreshToken);
                    if (!string.IsNullOrEmpty(newAccessToken))
                    {
                        newExpiresAt = DateTime.UtcNow.AddHours(1); // Tokens de Outlook suelen durar 1 hora
                    }
                }
                else if (account.Provider == "Gmail")
                {
                    newAccessToken = await _gmailService.RefreshTokenAsync(account.RefreshToken);
                    if (!string.IsNullOrEmpty(newAccessToken))
                    {
                        newExpiresAt = DateTime.UtcNow.AddHours(1); // Tokens de Gmail suelen durar 1 hora
                    }
                }
                else
                {
                    _logger.LogWarning("Proveedor no soportado para refresh: {Provider}", account.Provider);
                    return false;
                }

                if (!string.IsNullOrEmpty(newAccessToken))
                {
                    account.AccessToken = newAccessToken;
                    account.TokenExpiresAt = newExpiresAt;
                    account.UpdatedAt = DateTime.UtcNow;
                    
                    await _dbContext.SaveChangesAsync();
                    
                    _logger.LogInformation("Token refrescado exitosamente para cuenta {AccountId}", accountId);
                    return true;
                }

                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error refrescando token para cuenta {AccountId}", accountId);
                return false;
            }
        }
    }
}

