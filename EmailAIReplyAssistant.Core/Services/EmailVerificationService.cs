using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace EmailAIReplyAssistant.Core.Services
{
    public class EmailVerificationService : IEmailVerificationService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<EmailVerificationService> _logger;
        private readonly IHttpClientFactory _httpClientFactory;

        public EmailVerificationService(
            IConfiguration configuration,
            ILogger<EmailVerificationService> logger,
            IHttpClientFactory httpClientFactory)
        {
            _configuration = configuration;
            _logger = logger;
            _httpClientFactory = httpClientFactory;
        }

        public async Task SendVerificationEmailAsync(string email, string token, string? name)
        {
            try
            {
                // Obtener URL base de la aplicación
                var baseUrl = _configuration["AppSettings:BaseUrl"] ?? 
                             _configuration["AppSettings:BaseUrl"] ?? 
                             "https://localhost:5001";

                var verificationUrl = $"{baseUrl}/auth/verify-email?token={Uri.EscapeDataString(token)}";

                // Por ahora, solo loguear. En producción, integrar con servicio de email real
                _logger.LogInformation("Email de verificación para {Email}: {Url}", email, verificationUrl);

                // TODO: Integrar con servicio de email real (SendGrid, Mailgun, etc.)
                // Por ahora, en desarrollo, podemos usar un servicio mock o simplemente loguear
                
                // Ejemplo de implementación con servicio HTTP (descomentar cuando tengas servicio de email):
                /*
                var httpClient = _httpClientFactory.CreateClient();
                var emailPayload = new
                {
                    To = email,
                    Subject = "Verifica tu cuenta - EmailAI Reply Assistant",
                    Body = $@"
                        <h2>Bienvenido a EmailAI Reply Assistant</h2>
                        <p>Hola {(string.IsNullOrEmpty(name) ? email : name)},</p>
                        <p>Por favor, verifica tu cuenta haciendo clic en el siguiente enlace:</p>
                        <p><a href='{verificationUrl}'>Verificar cuenta</a></p>
                        <p>Este enlace expirará en 7 días.</p>
                        <p>Si no solicitaste esta cuenta, puedes ignorar este email.</p>
                    "
                };
                
                // Llamar a tu servicio de email
                // await httpClient.PostAsJsonAsync("tu-servicio-de-email", emailPayload);
                */
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error enviando email de verificación a {Email}", email);
                throw;
            }
        }
    }
}

