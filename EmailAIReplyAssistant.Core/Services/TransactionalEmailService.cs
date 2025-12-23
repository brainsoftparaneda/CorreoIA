using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace EmailAIReplyAssistant.Core.Services
{
    public class TransactionalEmailService : ITransactionalEmailService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<TransactionalEmailService> _logger;

        public TransactionalEmailService(
            IConfiguration configuration,
            ILogger<TransactionalEmailService> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        public async Task SendApiKeyActivationEmailAsync(string email, string apiKey, string keyType, int credits, string? userName = null)
        {
            try
            {
                var baseUrl = _configuration["AppSettings:BaseUrl"] ?? "https://localhost:5001";
                var dashboardUrl = $"{baseUrl}/home/dashboard";
                var apiKeysUrl = $"{baseUrl}/settings/api-keys";

                var planName = keyType switch
                {
                    "demo" => "Demo Gratis",
                    "free" => "Plan Free",
                    "pro" => "Plan Pro",
                    "business" => "Plan Business",
                    "enterprise" => "Plan Enterprise",
                    _ => "Plan Estándar"
                };

                var subject = $"✅ Tu API Key {planName} ha sido activada - EmailAI Reply Assistant";
                
                var emailBody = $@"
<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <style>
        body {{ font-family: Arial, sans-serif; line-height: 1.6; color: #333; }}
        .container {{ max-width: 600px; margin: 0 auto; padding: 20px; }}
        .header {{ background: linear-gradient(135deg, #667eea 0%, #764ba2 100%); color: white; padding: 30px; text-align: center; border-radius: 10px 10px 0 0; }}
        .content {{ background: #f9f9f9; padding: 30px; border-radius: 0 0 10px 10px; }}
        .api-key-box {{ background: #fff; border: 2px solid #667eea; border-radius: 8px; padding: 20px; margin: 20px 0; text-align: center; }}
        .api-key {{ font-family: 'Courier New', monospace; font-size: 18px; font-weight: bold; color: #667eea; word-break: break-all; }}
        .button {{ display: inline-block; background: #667eea; color: white; padding: 12px 30px; text-decoration: none; border-radius: 5px; margin: 20px 0; }}
        .info-box {{ background: #e8f4f8; border-left: 4px solid #667eea; padding: 15px; margin: 20px 0; }}
        .footer {{ text-align: center; margin-top: 30px; color: #666; font-size: 12px; }}
    </style>
</head>
<body>
    <div class='container'>
        <div class='header'>
            <h1>🎉 ¡Tu API Key ha sido activada!</h1>
        </div>
        <div class='content'>
            <p>Hola {(string.IsNullOrEmpty(userName) ? email : userName)},</p>
            
            <p>¡Excelente noticia! Tu <strong>{planName}</strong> ha sido activada exitosamente.</p>
            
            <div class='api-key-box'>
                <p style='margin: 0 0 10px 0; color: #666;'>Tu API Key:</p>
                <div class='api-key'>{apiKey}</div>
            </div>
            
            <div class='info-box'>
                <p><strong>📊 Detalles de tu plan:</strong></p>
                <ul style='margin: 10px 0; padding-left: 20px;'>
                    <li><strong>Plan:</strong> {planName}</li>
                    <li><strong>Créditos asignados:</strong> {credits:N0}</li>
                    <li><strong>Estado:</strong> ✅ Activa</li>
                </ul>
            </div>
            
            <p>Ya puedes comenzar a usar tu API Key para acceder a todas las funciones de EmailAI Reply Assistant.</p>
            
            <div style='text-align: center;'>
                <a href='{dashboardUrl}' class='button'>Ir al Dashboard</a>
                <a href='{apiKeysUrl}' class='button' style='background: #48bb78; margin-left: 10px;'>Ver mis API Keys</a>
            </div>
            
            <div class='info-box' style='background: #fff3cd; border-left-color: #ffc107; margin-top: 30px;'>
                <p><strong>🔒 Importante:</strong></p>
                <p>Guarda tu API Key en un lugar seguro. No la compartas públicamente. Si crees que tu API Key ha sido comprometida, puedes regenerarla desde la sección de configuración.</p>
            </div>
            
            <p>Si tienes alguna pregunta, no dudes en contactarnos.</p>
            
            <p>¡Gracias por usar EmailAI Reply Assistant!</p>
        </div>
        <div class='footer'>
            <p>Este es un email automático, por favor no respondas a este mensaje.</p>
            <p>© {DateTime.UtcNow.Year} EmailAI Reply Assistant. Todos los derechos reservados.</p>
        </div>
    </div>
</body>
</html>";

                // Por ahora, solo loguear. En producción, integrar con servicio de email real (SendGrid, Mailgun, etc.)
                _logger.LogInformation("📧 Email de activación de API Key enviado a {Email} - Plan: {PlanName}, Créditos: {Credits}", 
                    email, planName, credits);

                // TODO: Integrar con servicio de email real
                // Ejemplo de implementación con servicio HTTP (descomentar cuando tengas servicio de email):
                /*
                var httpClient = _httpClientFactory.CreateClient();
                var emailPayload = new
                {
                    To = email,
                    Subject = subject,
                    Body = emailBody,
                    IsHtml = true
                };
                
                // Llamar a tu servicio de email
                // await httpClient.PostAsJsonAsync("tu-servicio-de-email", emailPayload);
                */

                await Task.CompletedTask;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error enviando email de activación de API Key a {Email}", email);
            }
        }

        public async Task SendApiKeyPurchaseConfirmationEmailAsync(string email, string apiKey, string planType, int credits, decimal amount, string currency, string? userName = null)
        {
            try
            {
                var baseUrl = _configuration["AppSettings:BaseUrl"] ?? "https://localhost:5001";
                var dashboardUrl = $"{baseUrl}/home/dashboard";
                var apiKeysUrl = $"{baseUrl}/settings/api-keys";

                var planName = planType switch
                {
                    "free" => "Plan Free",
                    "pro" => "Plan Pro",
                    "business" => "Plan Business",
                    "enterprise" => "Plan Enterprise",
                    _ => "Plan Estándar"
                };

                var subject = $"✅ Confirmación de compra - {planName} activado - EmailAI Reply Assistant";
                
                var emailBody = $@"
<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <style>
        body {{ font-family: Arial, sans-serif; line-height: 1.6; color: #333; }}
        .container {{ max-width: 600px; margin: 0 auto; padding: 20px; }}
        .header {{ background: linear-gradient(135deg, #48bb78 0%, #38a169 100%); color: white; padding: 30px; text-align: center; border-radius: 10px 10px 0 0; }}
        .content {{ background: #f9f9f9; padding: 30px; border-radius: 0 0 10px 10px; }}
        .api-key-box {{ background: #fff; border: 2px solid #48bb78; border-radius: 8px; padding: 20px; margin: 20px 0; text-align: center; }}
        .api-key {{ font-family: 'Courier New', monospace; font-size: 18px; font-weight: bold; color: #48bb78; word-break: break-all; }}
        .button {{ display: inline-block; background: #48bb78; color: white; padding: 12px 30px; text-decoration: none; border-radius: 5px; margin: 20px 0; }}
        .info-box {{ background: #e8f4f8; border-left: 4px solid #48bb78; padding: 15px; margin: 20px 0; }}
        .receipt-box {{ background: #fff; border: 1px solid #ddd; border-radius: 8px; padding: 20px; margin: 20px 0; }}
        .footer {{ text-align: center; margin-top: 30px; color: #666; font-size: 12px; }}
    </style>
</head>
<body>
    <div class='container'>
        <div class='header'>
            <h1>✅ ¡Pago confirmado!</h1>
        </div>
        <div class='content'>
            <p>Hola {(string.IsNullOrEmpty(userName) ? email : userName)},</p>
            
            <p>¡Gracias por tu compra! Tu pago ha sido procesado exitosamente y tu <strong>{planName}</strong> ha sido activado.</p>
            
            <div class='receipt-box'>
                <h3 style='margin-top: 0;'>📋 Resumen de tu compra:</h3>
                <table style='width: 100%; border-collapse: collapse;'>
                    <tr>
                        <td style='padding: 8px 0;'><strong>Plan:</strong></td>
                        <td style='text-align: right; padding: 8px 0;'>{planName}</td>
                    </tr>
                    <tr>
                        <td style='padding: 8px 0;'><strong>Créditos:</strong></td>
                        <td style='text-align: right; padding: 8px 0;'>{credits:N0}</td>
                    </tr>
                    <tr>
                        <td style='padding: 8px 0;'><strong>Monto:</strong></td>
                        <td style='text-align: right; padding: 8px 0;'>{currency} {amount:N2}</td>
                    </tr>
                    <tr>
                        <td style='padding: 8px 0;'><strong>Estado:</strong></td>
                        <td style='text-align: right; padding: 8px 0; color: #48bb78; font-weight: bold;'>✅ Pagado</td>
                    </tr>
                </table>
            </div>
            
            <div class='api-key-box'>
                <p style='margin: 0 0 10px 0; color: #666;'>Tu nueva API Key:</p>
                <div class='api-key'>{apiKey}</div>
            </div>
            
            <div class='info-box'>
                <p><strong>🎉 ¡Ya puedes empezar a usar tu API Key!</strong></p>
                <p>Tu plan ha sido activado y los créditos han sido asignados a tu cuenta. Puedes comenzar a usar todas las funciones de EmailAI Reply Assistant inmediatamente.</p>
            </div>
            
            <div style='text-align: center;'>
                <a href='{dashboardUrl}' class='button'>Ir al Dashboard</a>
                <a href='{apiKeysUrl}' class='button' style='background: #667eea; margin-left: 10px;'>Ver mis API Keys</a>
            </div>
            
            <div class='info-box' style='background: #fff3cd; border-left-color: #ffc107; margin-top: 30px;'>
                <p><strong>🔒 Importante:</strong></p>
                <p>Guarda tu API Key en un lugar seguro. No la compartas públicamente. Si crees que tu API Key ha sido comprometida, puedes regenerarla desde la sección de configuración.</p>
            </div>
            
            <p>Si tienes alguna pregunta sobre tu compra, no dudes en contactarnos.</p>
            
            <p>¡Gracias por confiar en EmailAI Reply Assistant!</p>
        </div>
        <div class='footer'>
            <p>Este es un email automático, por favor no respondas a este mensaje.</p>
            <p>© {DateTime.UtcNow.Year} EmailAI Reply Assistant. Todos los derechos reservados.</p>
        </div>
    </div>
</body>
</html>";

                // Por ahora, solo loguear. En producción, integrar con servicio de email real
                _logger.LogInformation("📧 Email de confirmación de compra enviado a {Email} - Plan: {PlanName}, Monto: {Currency} {Amount}, Créditos: {Credits}", 
                    email, planName, currency, amount, credits);

                // TODO: Integrar con servicio de email real
                await Task.CompletedTask;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error enviando email de confirmación de compra a {Email}", email);
            }
        }
    }
}

