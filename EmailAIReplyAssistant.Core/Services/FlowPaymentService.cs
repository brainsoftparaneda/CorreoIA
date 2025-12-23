using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;

namespace EmailAIReplyAssistant.Core.Services
{
    public interface IFlowPaymentService
    {
        Task<FlowPaymentResponse> CreatePaymentAsync(CreateFlowPaymentRequest request);
        Task<bool> VerifySignatureAsync(Dictionary<string, string> paramsDict, string signature);
        Task<Purchase?> GetPurchaseByFlowOrderAsync(string commerceOrder);
        Task UpdatePurchaseFromFlowAsync(string commerceOrder, string status, string? transactionId);
    }

    public class FlowPaymentService : IFlowPaymentService
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<FlowPaymentService> _logger;
        private readonly FlowSignatureService _signatureService;
        private readonly ITransactionalEmailService _emailService;

        public FlowPaymentService(
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration,
            ApplicationDbContext dbContext,
            ILogger<FlowPaymentService> logger,
            ILoggerFactory loggerFactory,
            ITransactionalEmailService emailService)
        {
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
            _dbContext = dbContext;
            _logger = logger;
            _emailService = emailService;
            
            // Inicializar servicio de firma con el secret key de configuración
            var secretKey = _configuration["Flow:SecretKey"] ?? string.Empty;
            if (string.IsNullOrEmpty(secretKey))
            {
                logger.LogError("⚠️ Flow:SecretKey no está configurado en appsettings.json");
                throw new InvalidOperationException("Flow:SecretKey no está configurado. Por favor, configura el SecretKey en appsettings.json");
            }
            var signatureLogger = loggerFactory.CreateLogger<FlowSignatureService>();
            _signatureService = new FlowSignatureService(secretKey, signatureLogger);
            logger.LogInformation("✅ FlowSignatureService inicializado con SecretKey (longitud: {Length})", secretKey.Length);
        }

        private string ApiUrl => _configuration["Flow:ApiUrl"] ?? "https://www.flow.cl/api";
        private string ApiKey => _configuration["Flow:ApiKey"] ?? string.Empty;
        private string SecretKey => _configuration["Flow:SecretKey"] ?? string.Empty;

        public async Task<FlowPaymentResponse> CreatePaymentAsync(CreateFlowPaymentRequest request)
        {
            try
            {
                // Preparar parámetros según documentación de Flow.cl
                // Campos requeridos: apiKey, commerceOrder, subject, amount, email, urlConfirmation, urlReturn
                // IMPORTANTE: Los valores deben estar sin codificar para la firma
                // El orden en el diccionario NO importa, se ordenará alfabéticamente al generar la firma
                // NO incluir "currency" ya que no está en la lista de campos requeridos para la firma
                var paramsDict = new Dictionary<string, string>
                {
                    { "apiKey", ApiKey },
                    { "amount", request.Amount.ToString() },
                    { "commerceOrder", request.CommerceOrder },
                    { "email", request.Email },
                    { "subject", request.Subject },
                    { "urlConfirmation", request.UrlConfirmation },
                    { "urlReturn", request.UrlReturn }
                };
                
                _logger.LogInformation("=== PREPARACIÓN DE PARÁMETROS ===");
                _logger.LogInformation("Parámetros antes de ordenar (orden en diccionario):");
                foreach (var kvp in paramsDict)
                {
                    _logger.LogInformation("  {Key} = {Value}", kvp.Key, kvp.Value);
                }

                // Verificar que tenemos el secretKey antes de firmar
                if (string.IsNullOrEmpty(SecretKey))
                {
                    throw new InvalidOperationException("Flow:SecretKey no está configurado. No se puede generar la firma.");
                }
                
                _logger.LogInformation("=== GENERACIÓN DE FIRMA ===");
                _logger.LogInformation("SecretKey configurado: {HasSecretKey} (longitud: {Length})", 
                    !string.IsNullOrEmpty(SecretKey), SecretKey.Length);
                _logger.LogInformation("SecretKey preview (primeros 8 caracteres): {Preview}...", 
                    !string.IsNullOrEmpty(SecretKey) && SecretKey.Length >= 8 ? SecretKey.Substring(0, 8) : "N/A");
                _logger.LogInformation("ApiKey usado: {ApiKey}", ApiKey);
                
                // Generar firma ANTES de agregarla a los parámetros (igual que en PHP)
                // La firma se calcula sobre los parámetros SIN incluir 's'
                var signature = _signatureService.CreateSignature(paramsDict);
                
                _logger.LogInformation("Firma generada: {Signature}", signature);
                
                // Agregar la firma a los parámetros DESPUÉS de calcularla (igual que $params["s"] = $signature)
                paramsDict["s"] = signature;
                
                _logger.LogInformation("=== PARÁMETROS FINALES ===");
                foreach (var kvp in paramsDict.OrderBy(k => k.Key))
                {
                    _logger.LogInformation("  {Key}: {Value}", kvp.Key, kvp.Value);
                }

                // Crear body como form-urlencoded
                // IMPORTANTE: FormUrlEncodedContent codifica automáticamente los valores en URL
                // Pero la firma se calcula ANTES de la codificación URL (con valores sin codificar)
                // Esto es correcto porque ya calculamos la firma con los valores sin codificar
                var formContent = new FormUrlEncodedContent(paramsDict);
                
                // Log del contenido form-urlencoded para debugging
                var formContentString = await formContent.ReadAsStringAsync();
                _logger.LogInformation("Contenido form-urlencoded: {FormContent}", formContentString);
                
                _logger.LogInformation("=== ENVÍO A FLOW.CL ===");
                _logger.LogInformation("URL: {Url}/payment/create", ApiUrl);
                _logger.LogInformation("Método: POST");
                _logger.LogInformation("Content-Type: application/x-www-form-urlencoded");
                _logger.LogInformation("Parámetros a enviar ({Count}):", paramsDict.Count);
                foreach (var kvp in paramsDict.OrderBy(k => k.Key))
                {
                    // Ocultar el valor completo de la firma por seguridad, solo mostrar primeros caracteres
                    var displayValue = kvp.Key == "s" 
                        ? kvp.Value.Substring(0, Math.Min(16, kvp.Value.Length)) + "..." 
                        : kvp.Value;
                    _logger.LogInformation("  {Key} = {Value}", kvp.Key, displayValue);
                }

                var httpClient = _httpClientFactory.CreateClient();
                // Configurar timeout similar a curl
                httpClient.Timeout = TimeSpan.FromSeconds(30);
                
                _logger.LogInformation("Enviando POST a: {Url}/payment/create", ApiUrl);
                
                var response = await httpClient.PostAsync(
                    $"{ApiUrl}/payment/create",
                    formContent
                );

                var responseContent = await response.Content.ReadAsStringAsync();
                _logger.LogInformation("Respuesta HTTP: {StatusCode}", (int)response.StatusCode);
                _logger.LogInformation("Contenido respuesta: {Content}", responseContent);

                // Validar códigos HTTP igual que en PHP (200, 400, 401)
                if (!((int)response.StatusCode == 200 || (int)response.StatusCode == 400 || (int)response.StatusCode == 401))
                {
                    throw new Exception($"Unexpected error occurred. HTTP_CODE: {(int)response.StatusCode}");
                }

                if (string.IsNullOrWhiteSpace(responseContent))
                {
                    throw new Exception("Respuesta vacía de Flow");
                }

                // Intentar deserializar la respuesta
                FlowPaymentResponse? flowResponse;
                try
                {
                    var options = new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    };
                    options.Converters.Add(new FlowOrderConverter());
                    
                    flowResponse = JsonSerializer.Deserialize<FlowPaymentResponse>(
                        responseContent,
                        options
                    );
                }
                catch (JsonException jsonEx)
                {
                    _logger.LogError("Error deserializando JSON: {Error}", jsonEx.Message);
                    _logger.LogError("JSON recibido: {Json}", responseContent);
                    
                    // Intentar parsear como respuesta de error
                    try
                    {
                        var errorDict = JsonSerializer.Deserialize<Dictionary<string, object>>(responseContent);
                        var errorMessage = errorDict?.ContainsKey("message") == true 
                            ? errorDict["message"].ToString() 
                            : "Error desconocido de Flow";
                        
                        throw new Exception($"Error de Flow: {errorMessage}");
                    }
                    catch
                    {
                        throw new Exception($"Error de Flow: {responseContent}");
                    }
                }

                if (flowResponse == null)
                {
                    throw new Exception("Respuesta inválida de Flow: objeto nulo");
                }

                // Verificar que tenemos los campos necesarios
                if (string.IsNullOrEmpty(flowResponse.Token) || string.IsNullOrEmpty(flowResponse.Url))
                {
                    _logger.LogWarning("Respuesta incompleta: Token={Token}, Url={Url}", 
                        flowResponse.Token, flowResponse.Url);
                    
                    // Si es un error 400/401, podría ser una respuesta de error
                    if ((int)response.StatusCode == 400 || (int)response.StatusCode == 401)
                    {
                        var errorDict = JsonSerializer.Deserialize<Dictionary<string, object>>(responseContent);
                        var errorMessage = errorDict?.ContainsKey("message") == true 
                            ? errorDict["message"].ToString() 
                            : responseContent;
                        throw new Exception($"Error de Flow: {errorMessage}");
                    }
                    
                    throw new Exception("Respuesta de Flow incompleta: faltan token o URL");
                }

                _logger.LogInformation("✅ Pago creado exitosamente");
                _logger.LogInformation("Token: {Token}", flowResponse.Token);
                _logger.LogInformation("URL: {Url}", flowResponse.Url);
                _logger.LogInformation("Flow Order: {FlowOrder}", flowResponse.FlowOrder);

                return flowResponse;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error creando pago en Flow");
                throw new Exception($"Error: {ex.GetType().Name} - {ex.Message}", ex);
            }
        }

        public async Task<bool> VerifySignatureAsync(Dictionary<string, string> paramsDict, string signature)
        {
            try
            {
                // Usar el servicio de firma para verificar
                return _signatureService.VerifySignature(paramsDict, signature);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error verificando firma de Flow");
                return false;
            }
        }

        public async Task<Purchase?> GetPurchaseByFlowOrderAsync(string commerceOrder)
        {
            try
            {
                // Intentar buscar por ID (si commerceOrder es un número)
                if (int.TryParse(commerceOrder, out int purchaseId))
                {
                    var purchase = await _dbContext.Purchases
                        .FirstOrDefaultAsync(p => p.Id == purchaseId || p.TransactionId == commerceOrder);

                    if (purchase != null)
                    {
                        _logger.LogInformation("Compra encontrada: {PurchaseId} - Status: {Status}", 
                            purchase.Id, purchase.PaymentStatus);
                        return purchase;
                    }
                }
                
                // Buscar por TransactionId
                var purchaseByTransaction = await _dbContext.Purchases
                    .FirstOrDefaultAsync(p => p.TransactionId == commerceOrder);

                if (purchaseByTransaction == null)
                {
                    _logger.LogWarning("Compra no encontrada para commerceOrder: {CommerceOrder}", commerceOrder);
                }
                else
                {
                    _logger.LogInformation("Compra encontrada: {PurchaseId} - Status: {Status}", 
                        purchaseByTransaction.Id, purchaseByTransaction.PaymentStatus);
                }

                return purchaseByTransaction;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo compra por commerceOrder: {CommerceOrder}", commerceOrder);
                return null;
            }
        }

        public async Task UpdatePurchaseFromFlowAsync(string commerceOrder, string status, string? transactionId)
        {
            try
            {
                var purchase = await GetPurchaseByFlowOrderAsync(commerceOrder);
                if (purchase == null)
                {
                    _logger.LogWarning("No se puede actualizar: Compra no encontrada para commerceOrder: {CommerceOrder}", commerceOrder);
                    return;
                }

                var mappedStatus = MapFlowStatusToPurchaseStatus(status);
                
                _logger.LogInformation("Actualizando compra {PurchaseId} - Status Flow: {FlowStatus} -> Mapped: {MappedStatus}", 
                    purchase.Id, status, mappedStatus);

                purchase.PaymentStatus = mappedStatus;
                purchase.UpdatedAt = DateTime.UtcNow;

                if (!string.IsNullOrEmpty(transactionId) && transactionId != purchase.TransactionId)
                {
                    purchase.TransactionId = transactionId;
                    _logger.LogInformation("Actualizando TransactionId: {TransactionId}", transactionId);
                }

                if (status == "paid" || status == "2")
                {
                    purchase.CompletedAt = DateTime.UtcNow;
                    _logger.LogInformation("Marcando compra como completada");
                }

                await _dbContext.SaveChangesAsync();
                _logger.LogInformation("Compra actualizada exitosamente");

                    // Si el pago se completó, activar la API Key y asignar créditos
                if ((status == "paid" || status == "2") && purchase.ApiKeyId.HasValue)
                {
                    _logger.LogInformation("💰 Pago exitoso - Activando API Key y asignando créditos: {ApiKeyId}", purchase.ApiKeyId);
                    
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
                            purchase.ApiKeyId, wasInactive, previousCredits, purchase.Credits, keyEntity.CreditsTotal);

                        // Enviar email de confirmación
                        try
                        {
                            // Obtener nombre del usuario si está asociado
                            string? userName = null;
                            if (keyEntity.UserId.HasValue)
                            {
                                var user = await _dbContext.Users.FindAsync(keyEntity.UserId.Value);
                                userName = user?.Name;
                            }
                            else if (purchase.CustomerId > 0)
                            {
                                var customerForName = await _dbContext.Customers.FindAsync(purchase.CustomerId);
                                userName = customerForName?.Name;
                            }

                            await _emailService.SendApiKeyPurchaseConfirmationEmailAsync(
                                keyEntity.Email,
                                keyEntity.Key,
                                purchase.PlanType,
                                purchase.Credits,
                                purchase.Amount,
                                purchase.Currency,
                                userName
                            );
                            _logger.LogInformation("📧 Email de confirmación de compra enviado a {Email}", keyEntity.Email);
                        }
                        catch (Exception emailEx)
                        {
                            _logger.LogError(emailEx, "Error enviando email de confirmación a {Email}", keyEntity.Email);
                            // No fallar la activación si el email falla
                        }
                    }
                    else
                    {
                        _logger.LogWarning("⚠️ API Key no encontrada para activar: {ApiKeyId}", purchase.ApiKeyId);
                    }

                    // Actualizar estadísticas del cliente
                    var customer = await _dbContext.Customers.FindAsync(purchase.CustomerId);
                    if (customer != null)
                    {
                        customer.TotalPurchases += 1;
                        customer.TotalSpent += purchase.Amount;
                        customer.UpdatedAt = DateTime.UtcNow;
                        
                        _logger.LogInformation("Estadísticas del cliente actualizadas: {CustomerId}", purchase.CustomerId);
                    }

                    await _dbContext.SaveChangesAsync();
                    _logger.LogInformation("✅ Compra completada exitosamente - API Key activada y {Credits} créditos asignados", purchase.Credits);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando compra desde Flow");
                throw;
            }
        }


        private string MapFlowStatusToPurchaseStatus(string flowStatus)
        {
            // Mapear estados de Flow a estados internos
            return flowStatus.ToLower() switch
            {
                "paid" or "2" => "completed",
                "pending" or "1" => "pending",
                "rejected" or "3" => "failed",
                "canceled" or "4" => "cancelled",
                "expired" => "expired",
                _ => "unknown"
            };
        }
    }

    public class CreateFlowPaymentRequest
    {
        public string CommerceOrder { get; set; } = string.Empty;
        public string UrlConfirmation { get; set; } = string.Empty;
        public string UrlReturn { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public int Amount { get; set; }
    }

    public class FlowPaymentResponse
    {
        public string Token { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        [System.Text.Json.Serialization.JsonConverter(typeof(FlowOrderConverter))]
        public string FlowOrder { get; set; } = string.Empty;
        public string? Message { get; set; }
        public int? Code { get; set; }
    }
    
    /// <summary>
    /// Converter para manejar flowOrder que puede venir como número o string desde Flow.cl
    /// </summary>
    public class FlowOrderConverter : System.Text.Json.Serialization.JsonConverter<string>
    {
        public override string Read(ref System.Text.Json.Utf8JsonReader reader, Type typeToConvert, System.Text.Json.JsonSerializerOptions options)
        {
            if (reader.TokenType == System.Text.Json.JsonTokenType.Number)
            {
                // Si viene como número, convertir a string
                return reader.GetInt64().ToString();
            }
            else if (reader.TokenType == System.Text.Json.JsonTokenType.String)
            {
                // Si viene como string, usar directamente
                return reader.GetString() ?? string.Empty;
            }
            else
            {
                throw new System.Text.Json.JsonException($"Unexpected token type: {reader.TokenType}");
            }
        }
        
        public override void Write(System.Text.Json.Utf8JsonWriter writer, string value, System.Text.Json.JsonSerializerOptions options)
        {
            writer.WriteStringValue(value);
        }
    }
}