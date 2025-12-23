using Microsoft.AspNetCore.Mvc;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;
using EmailAIReplyAssistant.Core.Services;
using EmailAIReplyAssistant.Models.Requests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace EmailAIReplyAssistant.Controllers
{
    [Route("api/purchase")]
    public class PurchaseController : Controller
    {
        private readonly ApiKeyService _apiKeyService;
        private readonly IApiKeyStorageService _apiKeyStorageService;
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<PurchaseController> _logger;
        private readonly IConfiguration _configuration;

        public PurchaseController(
            ApiKeyService apiKeyService,
            IApiKeyStorageService apiKeyStorageService,
            ApplicationDbContext dbContext,
            ILogger<PurchaseController> logger,
            IConfiguration configuration)
        {
            _apiKeyService = apiKeyService;
            _apiKeyStorageService = apiKeyStorageService;
            _dbContext = dbContext;
            _logger = logger;
            _configuration = configuration;
        }

        [HttpPost("create")]
        public async Task<IActionResult> CreatePurchase([FromBody] CreatePurchaseRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request.Email))
                {
                    return BadRequest(new { success = false, error = "Email es requerido" });
                }

                // Buscar o crear cliente
                var customer = await _apiKeyService.GetCustomerByEmailAsync(request.Email);
                if (customer == null)
                {
                    customer = new Customer
                    {
                        Email = request.Email,
                        Name = request.CustomerName,
                        Company = request.Company,
                        Phone = request.Phone,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    };
                    _dbContext.Customers.Add(customer);
                    await _dbContext.SaveChangesAsync();
                }

                // Convertir ApiKeyId de string a int si es necesario
                int? apiKeyId = null;
                if (!string.IsNullOrEmpty(request.ApiKeyId) && int.TryParse(request.ApiKeyId, out int parsedApiKeyId))
                {
                    apiKeyId = parsedApiKeyId;
                }

                // Crear compra
                var purchase = await _apiKeyService.CreatePurchaseAsync(
                    customer.Id,
                    request.PlanType,
                    request.Credits,
                    request.Amount,
                    apiKeyId
                );

                return Ok(new { 
                    success = true, 
                    purchaseId = purchase.Id,
                    message = "Compra creada exitosamente"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creando compra");
                return StatusCode(500, new { success = false, error = ex.Message });
            }
        }

        [HttpPost("complete")]
        public async Task<IActionResult> CompletePurchase([FromBody] dynamic? request = null)
        {
            try
            {
                string? purchaseId = null;
                string? transactionId = null;
                
                // Intentar obtener los valores del request si existe
                if (request != null)
                {
                    try
                    {
                        purchaseId = request.purchaseId?.ToString();
                        transactionId = request.transactionId?.ToString();
                    }
                    catch
                    {
                        // Ignorar si no se puede parsear
                    }
                }
                
                if (string.IsNullOrEmpty(purchaseId) || string.IsNullOrEmpty(transactionId))
                {
                    return BadRequest(new { success = false, error = "PurchaseId y TransactionId son requeridos" });
                }

                if (!int.TryParse(purchaseId, out int purchaseIdInt))
                {
                    return BadRequest(new { success = false, error = "PurchaseId debe ser un número válido" });
                }

                var completed = await _apiKeyService.CompletePurchaseAsync(purchaseIdInt, transactionId);
                
                if (completed)
                {
                    return Ok(new { 
                        success = true, 
                        message = "Compra completada exitosamente" 
                    });
                }
                else
                {
                    return BadRequest(new { 
                        success = false, 
                        error = "No se pudo completar la compra" 
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error completando compra");
                return StatusCode(500, new { success = false, error = ex.Message });
            }
        }

        [HttpGet("history/{email}")]
        public async Task<IActionResult> GetPurchaseHistory(string email)
        {
            try
            {
                var customer = await _apiKeyService.GetCustomerByEmailAsync(email);
                if (customer == null)
                {
                    return NotFound(new { success = false, error = "Cliente no encontrado" });
                }

                var purchases = await _dbContext.Purchases
                    .Where(p => p.CustomerId == customer.Id)
                    .OrderByDescending(p => p.CreatedAt)
                    .ToListAsync();

                return Ok(new { 
                    success = true, 
                    purchases = purchases.Select(p => new
                    {
                        id = p.Id,
                        planType = p.PlanType,
                        credits = p.Credits,
                        amount = p.Amount,
                        currency = p.Currency,
                        paymentStatus = p.PaymentStatus,
                        createdAt = p.CreatedAt,
                        completedAt = p.CompletedAt
                    })
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo historial de compras");
                return StatusCode(500, new { success = false, error = ex.Message });
            }
        }

        [HttpPost("generate-demo-key")]
        public async Task<IActionResult> GenerateDemoKey([FromBody] dynamic? request = null)
        {
            try
            {
                string? email = null;
                
                // Intentar obtener el email del request si existe
                if (request != null)
                {
                    try
                    {
                        email = request.email?.ToString();
                    }
                    catch
                    {
                        // Ignorar si no se puede parsear
                    }
                }
                
                if (string.IsNullOrEmpty(email))
                {
                    return BadRequest(new { success = false, error = "Email es requerido" });
                }

                var demoKey = await _apiKeyService.GenerateApiKeyAsync(email, "demo", 0);
                
                // Guardar la key en sesión automáticamente
                _apiKeyStorageService.SaveApiKey(demoKey, HttpContext);
                
                return Ok(new { 
                    success = true, 
                    apiKey = demoKey,
                    message = "Clave demo generada. Tienes 10 sugerencias IA disponibles."
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generando clave demo");
                return StatusCode(500, new { success = false, error = ex.Message });
            }
        }
        
        [HttpPost("use-demo-key")]
        public async Task<IActionResult> UseDemoKey([FromBody] dynamic? request = null)
        {
            try
            {
                string demoKey = null;
                string providedApiKey = null;
                
                // Intentar obtener la key del request si existe
                if (request != null)
                {
                    try
                    {
                        providedApiKey = request.apiKey?.ToString();
                    }
                    catch
                    {
                        // Ignorar si no se puede parsear
                    }
                }
                
                // Si se proporciona una key, validarla primero
                if (!string.IsNullOrEmpty(providedApiKey))
                {
                    var validation = await _apiKeyService.ValidateApiKeyAsync(providedApiKey);
                    if (validation.IsValid)
                    {
                        // La key es válida, usarla
                        demoKey = providedApiKey;
                        _logger.LogInformation("Usando key demo existente válida: {ApiKey}", demoKey?.Substring(0, Math.Min(15, demoKey?.Length ?? 0)) + "...");
                    }
                    else
                    {
                        // La key está agotada o inválida, generar una nueva
                        _logger.LogInformation("Key demo proporcionada está agotada o inválida, generando nueva key");
                        demoKey = await _apiKeyService.GenerateDemoKeyAsync();
                    }
                }
                else
                {
                    // Buscar una key demo válida existente
                    var maxSuggestions = _configuration.GetValue<int>("ApiKeySettings:DemoMaxSuggestions", 10);
                    var validDemoKey = await _apiKeyService.GetValidDemoKeyAsync(maxSuggestions);
                    
                    if (!string.IsNullOrEmpty(validDemoKey))
                    {
                        demoKey = validDemoKey;
                        _logger.LogInformation("Usando key demo válida existente: {ApiKey}", demoKey?.Substring(0, Math.Min(15, demoKey?.Length ?? 0)) + "...");
                    }
                    else
                    {
                        // No hay key válida, generar una nueva
                        demoKey = await _apiKeyService.GenerateDemoKeyAsync();
                    }
                }
                
                // Guardar la key demo en sesión
                _apiKeyStorageService.SaveApiKey(demoKey, HttpContext);
                
                return Ok(new { 
                    success = true, 
                    apiKey = demoKey,
                    message = "Clave demo activada con 10 créditos de IA. Redirigiendo a la bandeja de entrada..."
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error activando clave demo");
                return StatusCode(500, new { success = false, error = ex.Message });
            }
        }
    }
}
