using Microsoft.AspNetCore.Mvc;
using EmailAIReplyAssistant.Core.Services;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace EmailAIReplyAssistant.Controllers
{
    [Route("purchase")]
    public class PaymentController : Controller
    {
        private readonly IFlowPaymentService _flowService;
        private readonly ApiKeyService _apiKeyService;
        private readonly ApplicationDbContext _dbContext;
        private readonly IConfiguration _configuration;
        private readonly ILogger<PaymentController> _logger;

        public PaymentController(
            IFlowPaymentService flowService,
            ApiKeyService apiKeyService,
            ApplicationDbContext dbContext,
            IConfiguration configuration,
            ILogger<PaymentController> logger)
        {
            _flowService = flowService;
            _apiKeyService = apiKeyService;
            _dbContext = dbContext;
            _configuration = configuration;
            _logger = logger;
        }

        [HttpGet("plans")]
        public IActionResult Plans(string? plan = null, string? method = null)
        {
            var plans = new[]
            {
                new PlanInfo { Id = "free", Name = "Plan Free", Credits = 500, Price = 0, Description = "500 requests/mes, IA básica" },
                new PlanInfo { Id = "pro", Name = "Plan Pro", Credits = 10000, Price = 19000, Description = "10K requests/mes, IA completa, Soporte prioritario" },
                new PlanInfo { Id = "business", Name = "Plan Business", Credits = 100000, Price = 49000, Description = "100K requests/mes, Custom endpoints, Soporte 24/7" }
            };

            ViewBag.Plans = plans;
            ViewBag.SelectedPlan = plan;
            ViewBag.PaymentMethod = method;
            return View();
        }

        [HttpPost("create")]
        [Produces("application/json")]
        public async Task<IActionResult> CreatePurchase([FromBody] CreatePurchaseFlowRequest request)
        {
            try
            {
                if (request == null || string.IsNullOrEmpty(request.PlanId) || string.IsNullOrEmpty(request.Email))
                {
                    return BadRequest(new { success = false, error = "Datos incompletos. PlanId y Email son requeridos." });
                }

                // Validar plan
                var plan = GetPlanById(request.PlanId);
                if (plan == null)
                {
                    return BadRequest(new { success = false, error = "Plan no válido" });
                }

                // Buscar o crear cliente
                var customer = await _dbContext.Customers
                    .FirstOrDefaultAsync(c => c.Email == request.Email);

                if (customer == null)
                {
                    customer = new Customer
                    {
                        Email = request.Email,
                        Name = request.Name,
                        Company = request.Company,
                        Phone = request.Phone,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    };
                    _dbContext.Customers.Add(customer);
                    await _dbContext.SaveChangesAsync();
                }

                // Crear compra
                var purchase = new Purchase
                {
                    CustomerId = customer.Id,
                    PlanType = plan.Id,
                    Credits = plan.Credits,
                    Amount = plan.Price,
                    Currency = "CLP",
                    PaymentMethod = "flow",
                    PaymentStatus = "pending",
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                _dbContext.Purchases.Add(purchase);
                await _dbContext.SaveChangesAsync();

                // Obtener UserId si el usuario está autenticado
                var userId = HttpContext.Session.GetString("UserId");
                int? userIdInt = null;
                if (!string.IsNullOrEmpty(userId) && int.TryParse(userId, out int parsedUserId))
                {
                    userIdInt = parsedUserId;
                }

                // Determinar el tipo de key según el plan
                string keyType = plan.Id switch
                {
                    "free" => "free",
                    "pro" => "pro",
                    "business" => "business",
                    _ => "standard"
                };

                // Generar API Key si no existe (pero NO activarla hasta que el pago sea exitoso)
                var existingKey = userIdInt.HasValue
                    ? await _dbContext.ApiKeys.FirstOrDefaultAsync(k => k.UserId == userIdInt && k.KeyType == keyType)
                    : await _dbContext.ApiKeys.FirstOrDefaultAsync(k => k.CustomerId == customer.Id && k.KeyType == keyType);

                int? apiKeyId = null;
                if (existingKey == null)
                {
                    // Crear key inactiva (se activará cuando el pago sea exitoso)
                    var apiKey = await _apiKeyService.GenerateApiKeyAsync(
                        request.Email,
                        keyType,
                        plan.Credits, // Créditos que se asignarán cuando se active
                        365, // 1 año
                        activateImmediately: false // NO activar hasta confirmación de pago
                    );
                    var keyEntity = await _dbContext.ApiKeys
                        .FirstOrDefaultAsync(k => k.Key == apiKey);
                    
                    if (keyEntity != null)
                    {
                        // Asociar con usuario si está autenticado, sino con customer
                        if (userIdInt.HasValue)
                        {
                            keyEntity.UserId = userIdInt;
                        }
                        else
                        {
                            keyEntity.CustomerId = customer.Id;
                        }
                        await _dbContext.SaveChangesAsync();
                        apiKeyId = keyEntity.Id;
                        
                        _logger.LogInformation("API Key creada pero inactiva hasta confirmación de pago: {ApiKeyId} - Se activará con {Credits} créditos - UserId: {UserId}, CustomerId: {CustomerId}", 
                            keyEntity.Id, plan.Credits, userIdInt, customer.Id);
                    }
                }
                else
                {
                    apiKeyId = existingKey.Id;
                    // Si la key existe pero está inactiva, mantenerla inactiva hasta el pago
                    if (!existingKey.IsActive)
                    {
                        _logger.LogInformation("API Key existente inactiva - se activará al confirmar pago: {ApiKeyId}", existingKey.Id);
                    }
                }

                // Actualizar compra con API Key
                if (apiKeyId.HasValue)
                {
                    purchase.ApiKeyId = apiKeyId;
                    purchase.UpdatedAt = DateTime.UtcNow;
                    await _dbContext.SaveChangesAsync();
                }

                // Crear pago en Flow
                var baseUrl = $"{Request.Scheme}://{Request.Host}";
                var flowRequest = new CreateFlowPaymentRequest
                {
                    CommerceOrder = purchase.Id.ToString(),
                    UrlConfirmation = $"{baseUrl}/payment/confirmation",
                    UrlReturn = $"{baseUrl}/payment/return?purchaseId={purchase.Id}",
                    Email = request.Email,
                    Subject = $"Compra Plan {plan.Name} - Email AI Reply Assistant",
                    Amount = plan.Price
                };

                var flowResponse = await _flowService.CreatePaymentAsync(flowRequest);

                // Guardar token de Flow en la compra
                purchase.TransactionId = flowResponse.FlowOrder ?? purchase.Id.ToString();
                purchase.UpdatedAt = DateTime.UtcNow;
                
                await _dbContext.SaveChangesAsync();

                var checkoutUrl = $"{flowResponse.Url}?token={flowResponse.Token}";

                return Json(new
                {
                    success = true,
                    checkoutUrl = checkoutUrl,
                    purchaseId = purchase.Id
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creando compra: {Message} - {StackTrace}", ex.Message, ex.StackTrace);
                return StatusCode(500, new { success = false, error = "Error interno del servidor. Por favor, intenta nuevamente." });
            }
        }

        [HttpPost("payment/confirmation")]
        public async Task<IActionResult> Confirmation([FromForm] Dictionary<string, string> formData)
        {
            try
            {
                _logger.LogInformation("Callback de confirmación de Flow recibido: {Data}", JsonSerializer.Serialize(formData));

                // Verificar firma
                var signature = formData.GetValueOrDefault("s", "");
                var isValid = await _flowService.VerifySignatureAsync(formData, signature);

                if (!isValid)
                {
                    _logger.LogWarning("Firma inválida en callback de Flow");
                    return BadRequest("Firma inválida");
                }

                var commerceOrder = formData.GetValueOrDefault("commerceOrder", "");
                var status = formData.GetValueOrDefault("status", "");
                var flowOrder = formData.GetValueOrDefault("flowOrder", "");

                if (string.IsNullOrEmpty(commerceOrder))
                {
                    return BadRequest("commerceOrder requerido");
                }

                await _flowService.UpdatePurchaseFromFlowAsync(commerceOrder, status, flowOrder);

                return Ok();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error procesando confirmación de Flow");
                return StatusCode(500, "Error procesando confirmación");
            }
        }

        [HttpGet("payment/return")]
        public async Task<IActionResult> Return([FromQuery] string? purchaseId, [FromQuery] string? token)
        {
            try
            {
                if (string.IsNullOrEmpty(purchaseId))
                {
                    ViewBag.Error = "ID de compra no proporcionado";
                    return View("PaymentStatus");
                }

                Purchase? purchase = null;
                if (int.TryParse(purchaseId, out int purchaseIdInt))
                {
                    purchase = await _dbContext.Purchases
                        .Include(p => p.Customer)
                        .Include(p => p.ApiKey)
                        .FirstOrDefaultAsync(p => p.Id == purchaseIdInt);
                }

                if (purchase == null)
                {
                    ViewBag.Error = "Compra no encontrada";
                    return View("PaymentStatus");
                }

                ViewBag.Purchase = purchase;
                ViewBag.Customer = purchase.Customer;
                ViewBag.IsSuccess = purchase.PaymentStatus == "completed";

                // Si el pago fue exitoso, obtener la API Key y redirigir al dashboard de API Keys
                if (purchase.PaymentStatus == "completed" && purchase.ApiKeyId.HasValue)
                {
                    var apiKey = await _dbContext.ApiKeys.FindAsync(purchase.ApiKeyId.Value);
                    
                    // Si el usuario está autenticado, guardar la key en sesión y redirigir
                    var userId = HttpContext.Session.GetString("UserId");
                    if (!string.IsNullOrEmpty(userId) && apiKey != null)
                    {
                        var apiKeyStorageService = HttpContext.RequestServices.GetRequiredService<IApiKeyStorageService>();
                        apiKeyStorageService.SaveApiKey(apiKey.Key, HttpContext);
                        _logger.LogInformation("API Key guardada en sesión para usuario {UserId} después de pago exitoso", userId);
                        
                        // Redirigir al dashboard de API Keys
                        return RedirectToAction("ApiKeys", "Settings");
                    }
                    
                    ViewBag.ApiKey = apiKey?.Key;
                }

                return View("PaymentStatus");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error procesando retorno de pago");
                ViewBag.Error = "Error procesando pago";
                return View("PaymentStatus");
            }
        }

        [HttpGet("purchase/{id}/status")]
        public async Task<IActionResult> GetPurchaseStatus(string id)
        {
            try
            {
                Purchase? purchase = null;
                if (int.TryParse(id, out int purchaseId))
                {
                    purchase = await _dbContext.Purchases
                        .FirstOrDefaultAsync(p => p.Id == purchaseId);
                }

                if (purchase == null)
                {
                    return Json(new { success = false, error = "Compra no encontrada" });
                }

                return Json(new
                {
                    success = true,
                    purchase = new
                    {
                        id = purchase.Id,
                        status = purchase.PaymentStatus,
                        amount = purchase.Amount,
                        credits = purchase.Credits
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo estado de compra");
                return Json(new { success = false, error = ex.Message });
            }
        }

        private PlanInfo? GetPlanById(string planId)
        {
            var plans = new[]
            {
                new PlanInfo { Id = "free", Name = "Plan Free", Credits = 500, Price = 0, Description = "500 requests/mes, IA básica" },
                new PlanInfo { Id = "pro", Name = "Plan Pro", Credits = 10000, Price = 19000, Description = "10K requests/mes, IA completa, Soporte prioritario" },
                new PlanInfo { Id = "business", Name = "Plan Business", Credits = 100000, Price = 49000, Description = "100K requests/mes, Custom endpoints, Soporte 24/7" },
                // Mantener compatibilidad con planes antiguos
                new PlanInfo { Id = "starter", Name = "Plan Starter", Credits = 1000, Price = 8000, Description = "Ideal para comenzar" },
                new PlanInfo { Id = "professional", Name = "Plan Professional", Credits = 5000, Price = 25000, Description = "Para uso profesional" },
                new PlanInfo { Id = "enterprise", Name = "Plan Enterprise", Credits = 15000, Price = 100000, Description = "Para empresas" }
            };

            return plans.FirstOrDefault(p => p.Id == planId);
        }
    }

    public class PlanInfo
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Credits { get; set; }
        public int Price { get; set; }
        public string Description { get; set; } = string.Empty;
    }

    public class CreatePurchaseFlowRequest
    {
        public string PlanId { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? Name { get; set; }
        public string? Company { get; set; }
        public string? Phone { get; set; }
    }
}
