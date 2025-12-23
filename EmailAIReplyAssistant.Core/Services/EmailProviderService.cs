using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Http;

namespace EmailAIReplyAssistant.Core.Services
{
    public enum EmailProvider
    {
        Outlook365,
        Gmail
    }

    public class EmailProviderService
    {
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IServiceProvider _serviceProvider;
        private const string PROVIDER_SESSION_KEY = "EmailProvider";

        public EmailProviderService(
            IHttpContextAccessor httpContextAccessor,
            IServiceProvider serviceProvider)
        {
            _httpContextAccessor = httpContextAccessor;
            _serviceProvider = serviceProvider;
        }

        public EmailProvider GetSelectedProvider()
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null) return EmailProvider.Outlook365; // Default

            var providerString = httpContext.Session.GetString(PROVIDER_SESSION_KEY);
            
            // Si hay un valor en sesión, intentar parsearlo
            if (!string.IsNullOrWhiteSpace(providerString))
            {
                // Intentar parsear ignorando mayúsculas/minúsculas
                if (Enum.TryParse<EmailProvider>(providerString, true, out var provider))
                {
                    return provider;
                }
            }

            // Si no hay valor o no se puede parsear, retornar el default
            return EmailProvider.Outlook365; // Default
        }

        public void SetSelectedProvider(EmailProvider provider)
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null) return;

            var providerString = provider.ToString();
            httpContext.Session.SetString(PROVIDER_SESSION_KEY, providerString);
            
            // Forzar guardado inmediato de la sesión
            try
            {
                httpContext.Session.CommitAsync().GetAwaiter().GetResult();
            }
            catch
            {
                // Si falla el commit, continuar - la sesión se guardará al final de la request
            }
        }
        
        public async Task SetSelectedProviderAsync(EmailProvider provider)
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null) return;

            var providerString = provider.ToString();
            httpContext.Session.SetString(PROVIDER_SESSION_KEY, providerString);
            
            // Forzar guardado inmediato de la sesión
            try
            {
                await httpContext.Session.CommitAsync();
            }
            catch
            {
                // Si falla el commit, continuar - la sesión se guardará al final de la request
            }
        }

        public IEmailService GetEmailService()
        {
            var provider = GetSelectedProvider();
            
            return provider switch
            {
                EmailProvider.Gmail => _serviceProvider.GetRequiredService<GmailAuthService>(),
                EmailProvider.Outlook365 => _serviceProvider.GetRequiredService<Outlook365AuthServiceWeb>(),
                _ => _serviceProvider.GetRequiredService<Outlook365AuthServiceWeb>()
            };
        }

        public void ClearProvider()
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null) return;

            httpContext.Session.Remove(PROVIDER_SESSION_KEY);
        }
    }
}
