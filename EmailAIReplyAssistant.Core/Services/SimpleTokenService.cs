using System.Security.Cryptography;
using System.Text;
using EmailAIReplyAssistant.Data.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace EmailAIReplyAssistant.Core.Services
{
    public interface ISimpleTokenService
    {
        string GenerateToken(User user);
        (bool IsValid, int? UserId) ValidateToken(string token);
    }

    public class SimpleTokenService : ISimpleTokenService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<SimpleTokenService> _logger;
        private readonly string _secretKey;

        public SimpleTokenService(IConfiguration configuration, ILogger<SimpleTokenService> logger)
        {
            _configuration = configuration;
            _logger = logger;
            _secretKey = _configuration["Jwt:SecretKey"] ?? GenerateRandomKey();
            
            if (string.IsNullOrEmpty(_configuration["Jwt:SecretKey"]))
            {
                _logger.LogWarning("Jwt:SecretKey no está configurada en appsettings.json. Se generó una clave aleatoria. " +
                    "Los tokens generados con esta clave no serán válidos después de reiniciar la aplicación. " +
                    "Configura Jwt:SecretKey en appsettings.json para producción.");
            }
            else
            {
                _logger.LogDebug("Usando SecretKey configurada en appsettings.json (longitud: {Length})", _secretKey.Length);
            }
        }

        public string GenerateToken(User user)
        {
            try
            {
                // Crear payload simple: userId|email|timestamp
                var timestamp = DateTime.UtcNow.Ticks;
                var payload = $"{user.Id}|{user.Email}|{timestamp}";
                
                _logger.LogDebug("Generando token para usuario {UserId}, payload: {Payload}", user.Id, payload);
                
                // Crear firma HMAC
                using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_secretKey));
                var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
                var signature = Convert.ToBase64String(hash).Replace("+", "-").Replace("/", "_").Replace("=", "");
                
                // Token: payload.signature
                var payloadBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(payload))
                    .Replace("+", "-")
                    .Replace("/", "_")
                    .Replace("=", "");
                
                var token = $"{payloadBase64}.{signature}";
                
                _logger.LogDebug("Token generado exitosamente (longitud: {Length})", token.Length);
                
                return token;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generando token para usuario {UserId}", user.Id);
                throw;
            }
        }

        public (bool IsValid, int? UserId) ValidateToken(string token)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(token))
                {
                    _logger.LogDebug("Token vacío o nulo");
                    return (false, null);
                }

                var parts = token.Split('.');
                if (parts.Length != 2)
                {
                    _logger.LogDebug("Token no tiene formato correcto (debe tener 2 partes separadas por punto). Partes: {Parts}", parts.Length);
                    return (false, null);
                }

                // Decodificar payload
                var payloadBase64 = parts[0].Replace("-", "+").Replace("_", "/");
                // Agregar padding si es necesario
                switch (payloadBase64.Length % 4)
                {
                    case 2: payloadBase64 += "=="; break;
                    case 3: payloadBase64 += "="; break;
                }

                string payload;
                try
                {
                    var payloadBytes = Convert.FromBase64String(payloadBase64);
                    payload = Encoding.UTF8.GetString(payloadBytes);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Error decodificando payload del token");
                    return (false, null);
                }

                var payloadParts = payload.Split('|');
                if (payloadParts.Length != 3 || !int.TryParse(payloadParts[0], out var userId))
                {
                    _logger.LogDebug("Payload inválido. Partes: {Parts}, Payload: {Payload}", payloadParts.Length, payload);
                    return (false, null);
                }

                // Validar firma
                using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_secretKey));
                var expectedHash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
                var expectedSignature = Convert.ToBase64String(expectedHash).Replace("+", "-").Replace("/", "_").Replace("=", "");

                if (parts[1] != expectedSignature)
                {
                    _logger.LogWarning("Firma del token no coincide. Esperada: {Expected}, Recibida: {Received}", 
                        expectedSignature.Substring(0, Math.Min(20, expectedSignature.Length)), 
                        parts[1].Substring(0, Math.Min(20, parts[1].Length)));
                    _logger.LogDebug("SecretKey length: {Length}, Payload: {Payload}", _secretKey.Length, payload);
                    return (false, null);
                }

                // Validar expiración (30 días)
                if (long.TryParse(payloadParts[2], out var timestamp))
                {
                    var tokenDate = new DateTime(timestamp);
                    var age = DateTime.UtcNow - tokenDate;
                    _logger.LogDebug("Token edad: {Age} días, Timestamp: {Timestamp}, TokenDate: {TokenDate}, Now: {Now}", 
                        age.TotalDays, timestamp, tokenDate, DateTime.UtcNow);
                    
                    if (age > TimeSpan.FromDays(30))
                    {
                        _logger.LogWarning("Token expirado. Edad: {Age} días (límite: 30 días)", age.TotalDays);
                        return (false, null);
                    }
                    
                    if (age < TimeSpan.Zero)
                    {
                        _logger.LogWarning("Token tiene fecha futura (posible problema de reloj). Diferencia: {Age}", age);
                        return (false, null);
                    }
                }
                else
                {
                    _logger.LogWarning("No se pudo parsear el timestamp del token: {Timestamp}", payloadParts[2]);
                    return (false, null);
                }

                _logger.LogDebug("Token válido para usuario {UserId}", userId);
                return (true, userId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validando token: {Token}", token?.Substring(0, Math.Min(50, token?.Length ?? 0)));
                return (false, null);
            }
        }

        private string GenerateRandomKey()
        {
            using var rng = RandomNumberGenerator.Create();
            var bytes = new byte[64];
            rng.GetBytes(bytes);
            return Convert.ToBase64String(bytes);
        }
    }
}

