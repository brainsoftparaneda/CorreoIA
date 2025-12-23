using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;

namespace EmailAIReplyAssistant.Core.Services
{
    /// <summary>
    /// Servicio para crear y verificar firmas HMAC-SHA256 para la pasarela de pago Flow
    /// </summary>
    public class FlowSignatureService
    {
        private readonly string _secretKey;
        private readonly ILogger<FlowSignatureService>? _logger;
        
        public FlowSignatureService(string secretKey, ILogger<FlowSignatureService>? logger = null)
        {
            _secretKey = secretKey ?? throw new ArgumentNullException(nameof(secretKey));
            _logger = logger;
        }
        
        /// <summary>
        /// Crea una firma HMAC-SHA256 para los parámetros dados según el formato de Flow.cl
        /// </summary>
        /// <param name="parameters">Diccionario con los parámetros a firmar</param>
        /// <param name="urlEncodeValues">Si es true, codifica los valores en URL antes de firmar (por defecto false)</param>
        /// <returns>Firma hexadecimal en minúsculas</returns>
        public string CreateSignature(Dictionary<string, string> parameters, bool urlEncodeValues = false)
        {
            if (parameters == null)
                throw new ArgumentNullException(nameof(parameters));
            
            // 1. Excluir el parámetro "s" si existe (no se incluye en la firma)
            var paramsToSign = parameters
                .Where(kvp => kvp.Key != "s")
                .ToDictionary(kvp => kvp.Key, kvp => kvp.Value ?? string.Empty);
            
            // 2. Ordenar parámetros alfabéticamente (usando comparación ordinal para consistencia)
            var sortedKeys = paramsToSign.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
            
            _logger?.LogInformation("Parámetros a firmar (ordenados alfabéticamente): {Count} parámetros", sortedKeys.Count);
            
            // 3. Concatenar según formato: nombrevalor (sin separadores)
            // IMPORTANTE: Según documentación de Flow.cl, los valores deben estar SIN codificar URL para la firma
            // El string se construye concatenando directamente nombre+valor sin separadores
            // Los valores deben estar exactamente como se enviarán en el POST (FormUrlEncodedContent codificará después)
            var toSign = new StringBuilder();
            foreach (var key in sortedKeys)
            {
                var value = paramsToSign[key] ?? string.Empty;
                
                // Si se solicita codificación URL, codificar el valor
                if (urlEncodeValues)
                {
                    value = Uri.EscapeDataString(value);
                    _logger?.LogInformation("  [{Index}] {Key} codificado en URL: '{OriginalValue}' -> '{EncodedValue}'", 
                        sortedKeys.IndexOf(key) + 1, key, paramsToSign[key], value);
                }
                
                // Usar el valor (codificado o no según el parámetro)
                // Flow.cl normalmente espera los valores exactamente como están antes de la codificación URL
                toSign.Append(key).Append(value);
                
                _logger?.LogInformation("  [{Index}] {Key} = '{Value}' (longitud: {ValueLength}) -> Concatenado: '{KeyValue}'", 
                    sortedKeys.IndexOf(key) + 1, key, value, value.Length, key + value);
            }
            
            var toSignString = toSign.ToString();
            _logger?.LogInformation("=== STRING PARA FIRMAR ===");
            _logger?.LogInformation("String completo: '{ToSign}'", toSignString);
            _logger?.LogInformation("Longitud: {Length} caracteres", toSignString.Length);
            
            // Mostrar desglose del string para debugging
            _logger?.LogInformation("Desglose del string:");
            var currentPos = 0;
            foreach (var key in sortedKeys)
            {
                var value = paramsToSign[key] ?? string.Empty;
                var keyLength = key.Length;
                var valueLength = value.Length;
                var segment = toSignString.Substring(currentPos, keyLength + valueLength);
                _logger?.LogInformation("  Posición {Start}-{End}: '{Segment}' (key: '{Key}', value: '{Value}')", 
                    currentPos, currentPos + keyLength + valueLength - 1, segment, key, value);
                currentPos += keyLength + valueLength;
            }
            
            // Mostrar bytes del string para debugging
            var toSignBytesPreview = Encoding.UTF8.GetBytes(toSignString);
            _logger?.LogInformation("Bytes del string (todos): {Bytes}", 
                string.Join(" ", toSignBytesPreview.Select(b => b.ToString("X2"))));
            
            // Validar que tenemos el secretKey
            if (string.IsNullOrEmpty(_secretKey))
            {
                _logger?.LogError("❌ SecretKey está vacío. No se puede generar la firma.");
                throw new InvalidOperationException("SecretKey no está configurado. No se puede generar la firma.");
            }
            
            _logger?.LogInformation("=== SECRET KEY ===");
            _logger?.LogInformation("SecretKey (longitud: {Length}): {SecretKeyPreview}...", 
                _secretKey.Length, _secretKey.Length > 0 ? _secretKey.Substring(0, Math.Min(8, _secretKey.Length)) : "vacío");
            
            // 4. Calcular HMAC-SHA256
            // IMPORTANTE: Usar el secretKey directamente como bytes UTF-8 (sin codificación adicional)
            var secretKeyBytes = Encoding.UTF8.GetBytes(_secretKey);
            _logger?.LogInformation("SecretKey bytes (longitud: {Length})", secretKeyBytes.Length);
            _logger?.LogInformation("SecretKey bytes (primeros 20): {Bytes}", 
                string.Join(" ", secretKeyBytes.Take(20).Select(b => b.ToString("X2"))));
            
            using var hmac = new HMACSHA256(secretKeyBytes);
            var toSignBytes = Encoding.UTF8.GetBytes(toSignString);
            var hashBytes = hmac.ComputeHash(toSignBytes);
            
            _logger?.LogInformation("Hash bytes (longitud: {Length}): {HashBytes}", 
                hashBytes.Length, string.Join(" ", hashBytes.Select(b => b.ToString("X2"))));
            
            // 5. Convertir a hexadecimal en minúsculas
            var signature = BitConverter.ToString(hashBytes)
                .Replace("-", "", StringComparison.Ordinal)
                .ToLowerInvariant();
            
            _logger?.LogInformation("=== FIRMA GENERADA ===");
            _logger?.LogInformation("✅ Firma (HMAC SHA256): {Signature}", signature);
            _logger?.LogInformation("Longitud: {Length} caracteres", signature.Length);
            
            return signature;
        }
        
        /// <summary>
        /// Verifica una firma comparándola con la calculada a partir de los parámetros
        /// </summary>
        /// <param name="parameters">Diccionario con los parámetros (incluyendo "s" si existe)</param>
        /// <param name="receivedSignature">Firma recibida a verificar</param>
        /// <returns>True si la firma es válida, False en caso contrario</returns>
        public bool VerifySignature(Dictionary<string, string> parameters, string receivedSignature)
        {
            if (parameters == null)
                throw new ArgumentNullException(nameof(parameters));
            
            if (string.IsNullOrEmpty(receivedSignature))
            {
                _logger?.LogWarning("Firma recibida está vacía");
                return false;
            }
            
            // Excluir el parámetro "s" de la verificación
            var paramsToVerify = parameters
                .Where(kvp => kvp.Key != "s")
                .ToDictionary(kvp => kvp.Key, kvp => kvp.Value ?? string.Empty);
            
            var calculatedSignature = CreateSignature(paramsToVerify);
            var isValid = calculatedSignature.Equals(receivedSignature, StringComparison.OrdinalIgnoreCase);
            
            _logger?.LogInformation("Verificación de firma: {IsValid}", isValid);
            _logger?.LogDebug("Firma recibida: {Received}", receivedSignature);
            _logger?.LogDebug("Firma calculada: {Calculated}", calculatedSignature);
            
            return isValid;
        }
    }
}
