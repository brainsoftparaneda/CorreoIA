using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EmailAIReplyAssistant.Core.Services;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;
using EmailAIReplyAssistant.Models.Requests;

namespace EmailAIReplyAssistant.Controllers
{
    public class PurchaseWithCustomer
    {
        public Purchase Purchase { get; set; } = null!;
        public Customer? Customer { get; set; }
    }

    [Route("admin")]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ApiKeyService _apiKeyService;
        private readonly IConfiguration _configuration;
        private readonly ILogger<AdminController> _logger;
        private const string ADMIN_PASSWORD_KEY = "AdminPassword";

        public AdminController(
            ApplicationDbContext dbContext,
            ApiKeyService apiKeyService,
            IConfiguration configuration,
            ILogger<AdminController> logger)
        {
            _dbContext = dbContext;
            _apiKeyService = apiKeyService;
            _configuration = configuration;
            _logger = logger;
        }

        private bool IsAdminAuthenticated()
        {
            return HttpContext.Session.GetString("AdminAuthenticated") == "true";
        }

        private bool ValidateAdminPassword(string password)
        {
            var adminPassword = _configuration["Admin:Password"] ?? "admin123";
            return password == adminPassword;
        }

        [HttpGet("login")]
        public IActionResult Login()
        {
            if (IsAdminAuthenticated())
            {
                return RedirectToAction("Dashboard");
            }
            return View();
        }

        [HttpPost("login")]
        public IActionResult Login([FromForm] string password)
        {
            if (ValidateAdminPassword(password))
            {
                HttpContext.Session.SetString("AdminAuthenticated", "true");
                return RedirectToAction("Dashboard");
            }
            
            ViewBag.Error = "Contraseña incorrecta";
            return View();
        }

        [HttpGet("logout")]
        public IActionResult Logout()
        {
            HttpContext.Session.Remove("AdminAuthenticated");
            return RedirectToAction("Login");
        }

        [HttpGet("dashboard")]
        public async Task<IActionResult> Dashboard()
        {
            if (!IsAdminAuthenticated())
            {
                return RedirectToAction("Login");
            }

            try
            {
                var stats = new
                {
                    TotalApiKeys = await _dbContext.ApiKeys.CountAsync(),
                    ActiveApiKeys = await _dbContext.ApiKeys.CountAsync(k => k.IsActive),
                    DemoKeys = await _dbContext.ApiKeys.CountAsync(k => k.KeyType == "demo"),
                    StandardKeys = await _dbContext.ApiKeys.CountAsync(k => k.KeyType == "standard"),
                    TotalCustomers = await _dbContext.Customers.CountAsync(),
                    TotalPurchases = await _dbContext.Purchases.CountAsync(),
                    CompletedPurchases = await _dbContext.Purchases.CountAsync(p => p.PaymentStatus == "completed"),
                    TotalRevenue = await _dbContext.Purchases
                        .Where(p => p.PaymentStatus == "completed")
                        .SumAsync(p => (decimal)p.Amount)
                };

                ViewBag.Stats = stats;
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cargando dashboard");
                ViewBag.Error = "Error cargando estadísticas";
                return View();
            }
        }

        #region API Keys Management

        [HttpGet("api-keys")]
        public async Task<IActionResult> ApiKeys(int page = 1, int pageSize = 20, string search = "")
        {
            if (!IsAdminAuthenticated())
            {
                return RedirectToAction("Login");
            }

            try
            {
                var query = _dbContext.ApiKeys
                    .Include(k => k.Customer)
                    .AsQueryable();
                
                if (!string.IsNullOrEmpty(search))
                {
                    query = query.Where(k => 
                        k.Key.Contains(search) ||
                        k.Email.Contains(search));
                }

                var totalCount = await query.CountAsync();
                var apiKeys = await query
                    .OrderByDescending(k => k.CreatedAt)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();

                ViewBag.ApiKeys = apiKeys;
                ViewBag.CurrentPage = page;
                ViewBag.PageSize = pageSize;
                ViewBag.TotalCount = totalCount;
                ViewBag.TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
                ViewBag.Search = search;

                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cargando API Keys");
                ViewBag.Error = "Error cargando API Keys";
                return View();
            }
        }

        [HttpPost("api-keys/create")]
        [Obsolete("Usar /admin/api-keys POST en su lugar")]
        public async Task<IActionResult> CreateApiKey([FromBody] CreateApiKeyAdminRequest request)
        {
            if (!IsAdminAuthenticated())
            {
                return Json(new { success = false, error = "No autenticado" });
            }

            try
            {
                var expirationDays = request.ExpirationDays ?? 30;
                var key = await _apiKeyService.GenerateApiKeyAsync(
                    request.Email,
                    request.KeyType ?? "standard"
                );

                // Actualizar créditos y fecha de expiración si se especificaron
                var apiKeyEntity = await _dbContext.ApiKeys
                    .FirstOrDefaultAsync(k => k.Key == key);

                if (apiKeyEntity != null)
                {
                    if (request.Credits.HasValue && apiKeyEntity.KeyType != "demo")
                    {
                        apiKeyEntity.CreditsTotal = request.Credits.Value;
                    }
                    
                    apiKeyEntity.ExpirationDate = DateTime.UtcNow.AddDays(expirationDays);
                    await _dbContext.SaveChangesAsync();
                }

                return Json(new { success = true, apiKey = key, message = "API Key creada exitosamente" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creando API Key");
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpPost("api-keys/{id}/update")]
        [Obsolete("Usar /admin/api-keys/{id} PUT en su lugar")]
        public async Task<IActionResult> UpdateApiKey(int id, [FromBody] UpdateApiKeyRequest request)
        {
            if (!IsAdminAuthenticated())
            {
                return Json(new { success = false, error = "No autenticado" });
            }

            try
            {
                var apiKey = await _dbContext.ApiKeys.FindAsync(id);
                if (apiKey == null)
                {
                    return Json(new { success = false, error = "API Key no encontrada" });
                }

                apiKey.IsActive = request.IsActive;
                apiKey.ExpirationDate = request.ExpirationDate;
                
                if (request.CreditsTotal.HasValue && apiKey.KeyType != "demo")
                {
                    apiKey.CreditsTotal = request.CreditsTotal.Value;
                }

                if (request.ResetCreditsUsed == true)
                {
                    apiKey.CreditsUsed = 0;
                    if (apiKey.KeyType == "demo")
                    {
                        apiKey.AiSuggestionsUsed = 0;
                    }
                }

                apiKey.UpdatedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();

                return Json(new { success = true, message = "API Key actualizada exitosamente" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando API Key");
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpPost("api-keys/{id}/delete")]
        [Obsolete("Usar /admin/api-keys/{id} DELETE en su lugar")]
        public async Task<IActionResult> DeleteApiKey(int id)
        {
            if (!IsAdminAuthenticated())
            {
                return Json(new { success = false, error = "No autenticado" });
            }

            try
            {
                var apiKey = await _dbContext.ApiKeys.FindAsync(id);
                if (apiKey == null)
                {
                    return Json(new { success = false, error = "API Key no encontrada" });
                }

                _dbContext.ApiKeys.Remove(apiKey);
                await _dbContext.SaveChangesAsync();

                return Json(new { success = true, message = "API Key eliminada exitosamente" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando API Key");
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpGet("api-keys/{id}")]
        public async Task<IActionResult> GetApiKeyDetails(int id)
        {
            if (!IsAdminAuthenticated())
            {
                return Json(new { success = false, error = "No autenticado" });
            }

            try
            {
                var apiKey = await _dbContext.ApiKeys
                    .Include(k => k.Customer)
                    .FirstOrDefaultAsync(k => k.Id == id);

                if (apiKey == null)
                {
                    return Json(new { success = false, error = "API Key no encontrada" });
                }

                return Json(new { success = true, apiKey = apiKey });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo detalles de API Key");
                return Json(new { success = false, error = ex.Message });
            }
        }

        #endregion

        #region Customers Management

        [HttpGet("customers")]
        public async Task<IActionResult> Customers(int page = 1, int pageSize = 20, string search = "")
        {
            if (!IsAdminAuthenticated())
            {
                return RedirectToAction("Login");
            }

            try
            {
                var query = _dbContext.Customers.AsQueryable();
                
                if (!string.IsNullOrEmpty(search))
                {
                    query = query.Where(c => 
                        c.Email.Contains(search) ||
                        (c.Name != null && c.Name.Contains(search)) ||
                        (c.Company != null && c.Company.Contains(search)));
                }

                var totalCount = await query.CountAsync();
                var customers = await query
                    .OrderByDescending(c => c.CreatedAt)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();

                ViewBag.Customers = customers;
                ViewBag.CurrentPage = page;
                ViewBag.PageSize = pageSize;
                ViewBag.TotalCount = totalCount;
                ViewBag.TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
                ViewBag.Search = search;

                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cargando clientes");
                ViewBag.Error = "Error cargando clientes";
                return View();
            }
        }

        [HttpGet("customers/{id}")]
        public async Task<IActionResult> CustomerDetails(int id)
        {
            if (!IsAdminAuthenticated())
            {
                return RedirectToAction("Customers");
            }

            try
            {
                var customer = await _dbContext.Customers
                    .FirstOrDefaultAsync(c => c.Id == id);

                if (customer == null)
                {
                    return RedirectToAction("Customers");
                }

                // Obtener API Keys del cliente
                var apiKeys = await _dbContext.ApiKeys
                    .Where(k => k.CustomerId == id)
                    .ToListAsync();

                // Obtener compras del cliente
                var purchases = await _dbContext.Purchases
                    .Where(p => p.CustomerId == id)
                    .OrderByDescending(p => p.CreatedAt)
                    .ToListAsync();

                ViewBag.Customer = customer;
                ViewBag.ApiKeys = apiKeys;
                ViewBag.Purchases = purchases;

                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cargando detalles del cliente");
                ViewBag.Error = "Error cargando detalles del cliente";
                return RedirectToAction("Customers");
            }
        }

        [HttpGet("customers/{id}/json")]
        public async Task<IActionResult> GetCustomerJson(int id)
        {
            if (!IsAdminAuthenticated())
            {
                return Json(new { success = false, error = "No autenticado" });
            }

            try
            {
                var customer = await _dbContext.Customers
                    .FirstOrDefaultAsync(c => c.Id == id);

                if (customer == null)
                {
                    return Json(new { success = false, error = "Cliente no encontrado" });
                }

                return Json(new { success = true, customer = customer });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo cliente");
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpPost("customers/{id}/update")]
        public async Task<IActionResult> UpdateCustomer(int id, [FromBody] UpdateCustomerRequest request)
        {
            if (!IsAdminAuthenticated())
            {
                return Json(new { success = false, error = "No autenticado" });
            }

            try
            {
                var customer = await _dbContext.Customers.FindAsync(id);
                if (customer == null)
                {
                    return Json(new { success = false, error = "Cliente no encontrado" });
                }

                customer.Name = request.Name;
                customer.Company = request.Company;
                customer.Phone = request.Phone;
                customer.IsActive = request.IsActive;
                customer.UpdatedAt = DateTime.UtcNow;

                await _dbContext.SaveChangesAsync();

                return Json(new { success = true, message = "Cliente actualizado exitosamente" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando cliente");
                return Json(new { success = false, error = ex.Message });
            }
        }

        #endregion

        #region Purchases Management

        [HttpGet("purchases")]
        public async Task<IActionResult> Purchases(int page = 1, int pageSize = 20, string search = "", string status = "")
        {
            if (!IsAdminAuthenticated())
            {
                return RedirectToAction("Login");
            }

            try
            {
                var query = _dbContext.Purchases
                    .Include(p => p.Customer)
                    .AsQueryable();
                
                if (!string.IsNullOrEmpty(status))
                {
                    query = query.Where(p => p.PaymentStatus == status);
                }

                var totalCount = await query.CountAsync();
                var purchases = await query
                    .OrderByDescending(p => p.CreatedAt)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();

                // Crear lista de objetos con información combinada
                var purchasesWithCustomers = purchases.Select(p => new PurchaseWithCustomer
                {
                    Purchase = p,
                    Customer = p.Customer
                }).ToList();

                ViewBag.Purchases = purchasesWithCustomers;
                ViewBag.CurrentPage = page;
                ViewBag.PageSize = pageSize;
                ViewBag.TotalCount = totalCount;
                ViewBag.TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
                ViewBag.Search = search;
                ViewBag.Status = status;

                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cargando compras");
                ViewBag.Error = "Error cargando compras";
                return View();
            }
        }

        [HttpPost("purchases/{id}/update-status")]
        public async Task<IActionResult> UpdatePurchaseStatus(int id, [FromBody] UpdatePurchaseStatusRequest request)
        {
            if (!IsAdminAuthenticated())
            {
                return Json(new { success = false, error = "No autenticado" });
            }

            try
            {
                var purchase = await _dbContext.Purchases.FindAsync(id);
                if (purchase == null)
                {
                    return Json(new { success = false, error = "Compra no encontrada" });
                }

                purchase.PaymentStatus = request.Status;
                purchase.TransactionId = request.TransactionId;

                if (request.Status == "completed" && request.TransactionId != null)
                {
                    purchase.CompletedAt = DateTime.UtcNow;
                }

                await _dbContext.SaveChangesAsync();

                if (request.Status == "completed")
                {
                    // Si se completa, activar la API Key y actualizar créditos
                    if (purchase.ApiKeyId.HasValue)
                    {
                        var apiKey = await _dbContext.ApiKeys.FindAsync(purchase.ApiKeyId.Value);
                        if (apiKey != null)
                        {
                            // Activar la API Key
                            apiKey.IsActive = true;
                            // Actualizar créditos
                            apiKey.CreditsTotal += purchase.Credits;
                            apiKey.UpdatedAt = DateTime.UtcNow;
                            
                            _logger.LogInformation("✅ API Key activada manualmente desde admin: {ApiKeyId} - Créditos totales: {CreditsTotal}", 
                                purchase.ApiKeyId.Value, apiKey.CreditsTotal);
                        }
                    }

                    // Actualizar estadísticas del cliente
                    var customer = await _dbContext.Customers.FindAsync(purchase.CustomerId);
                    if (customer != null)
                    {
                        customer.TotalPurchases += 1;
                        customer.TotalSpent += purchase.Amount;
                        customer.UpdatedAt = DateTime.UtcNow;
                    }

                    await _dbContext.SaveChangesAsync();
                }

                return Json(new { success = true, message = "Estado de compra actualizado exitosamente" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando estado de compra");
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpGet("purchases/{id}")]
        public async Task<IActionResult> GetPurchaseDetails(int id)
        {
            if (!IsAdminAuthenticated())
            {
                return Json(new { success = false, error = "No autenticado" });
            }

            try
            {
                var purchase = await _dbContext.Purchases
                    .Include(p => p.Customer)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(p => p.Id == id);

                if (purchase == null)
                {
                    return Json(new { success = false, error = "Compra no encontrada" });
                }

                var purchaseData = new
                {
                    id = purchase.Id,
                    customerId = purchase.CustomerId,
                    apiKeyId = purchase.ApiKeyId,
                    planType = purchase.PlanType,
                    credits = purchase.Credits,
                    amount = purchase.Amount,
                    currency = purchase.Currency,
                    paymentMethod = purchase.PaymentMethod,
                    paymentStatus = purchase.PaymentStatus,
                    transactionId = purchase.TransactionId,
                    createdAt = purchase.CreatedAt,
                    completedAt = purchase.CompletedAt,
                    expiresAt = purchase.ExpiresAt,
                    updatedAt = purchase.UpdatedAt
                };

                var customerData = purchase.Customer != null ? new
                {
                    id = purchase.Customer.Id,
                    email = purchase.Customer.Email,
                    name = purchase.Customer.Name,
                    company = purchase.Customer.Company,
                    phone = purchase.Customer.Phone,
                    isActive = purchase.Customer.IsActive,
                    totalPurchases = purchase.Customer.TotalPurchases,
                    totalSpent = purchase.Customer.TotalSpent
                } : null;

                return Json(new { 
                    success = true, 
                    purchase = purchaseData,
                    customer = customerData
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo detalles de compra {Id}", id);
                return Json(new { success = false, error = "Error al obtener detalles de compra: " + ex.Message });
            }
        }

        #endregion

        #region Statistics

        [HttpGet("api/stats")]
        public async Task<IActionResult> GetStats()
        {
            if (!IsAdminAuthenticated())
            {
                return Json(new { success = false, error = "No autenticado" });
            }

            try
            {
                var stats = new
                {
                    totalApiKeys = await _dbContext.ApiKeys.CountAsync(),
                    activeApiKeys = await _dbContext.ApiKeys.CountAsync(k => k.IsActive),
                    demoKeys = await _dbContext.ApiKeys.CountAsync(k => k.KeyType == "demo"),
                    standardKeys = await _dbContext.ApiKeys.CountAsync(k => k.KeyType == "standard"),
                    totalCustomers = await _dbContext.Customers.CountAsync(),
                    activeCustomers = await _dbContext.Customers.CountAsync(c => c.IsActive),
                    totalPurchases = await _dbContext.Purchases.CountAsync(),
                    completedPurchases = await _dbContext.Purchases.CountAsync(p => p.PaymentStatus == "completed"),
                    pendingPurchases = await _dbContext.Purchases.CountAsync(p => p.PaymentStatus == "pending"),
                    totalRevenue = await _dbContext.Purchases
                        .Where(p => p.PaymentStatus == "completed")
                        .SumAsync(p => (decimal)p.Amount),
                    recentPurchases = await _dbContext.Purchases
                        .OrderByDescending(p => p.CreatedAt)
                        .Take(10)
                        .ToListAsync()
                };

                return Json(new { success = true, stats = stats });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo estadísticas");
                return Json(new { success = false, error = ex.Message });
            }
        }

        #endregion
    }
}
