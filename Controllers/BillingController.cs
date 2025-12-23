using Microsoft.AspNetCore.Mvc;
using EmailAIReplyAssistant.Core.Services;
using EmailAIReplyAssistant.Models;

namespace EmailAIReplyAssistant.Controllers
{
    [Route("billing")]
    public class BillingController : Controller
    {
        private readonly ISubscriptionService _subscriptionService;
        private readonly ILogger<BillingController> _logger;

        public BillingController(
            ISubscriptionService subscriptionService,
            ILogger<BillingController> logger)
        {
            _subscriptionService = subscriptionService;
            _logger = logger;
        }

        [HttpGet("subscription")]
        public async Task<IActionResult> Subscription()
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth", new { returnUrl = "/billing/subscription" });
            }

            try
            {
                var subscription = await _subscriptionService.GetSubscriptionAsync(int.Parse(userId));
                var plans = await _subscriptionService.GetAvailablePlansAsync();
                
                ViewBag.Subscription = subscription;
                ViewBag.Plans = plans;
                ViewBag.Success = Request.Query["success"] == "true";
                ViewBag.Canceled = Request.Query["canceled"] == "true";
                
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cargando suscripción");
                ViewBag.Error = "Error al cargar la información de suscripción";
                return View();
            }
        }

        [HttpGet("invoices")]
        public async Task<IActionResult> Invoices()
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth");
            }

            try
            {
                var invoices = await _subscriptionService.GetInvoicesAsync(int.Parse(userId));
                ViewBag.Invoices = invoices;
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cargando facturas");
                ViewBag.Error = "Error al cargar las facturas";
                return View();
            }
        }

        [HttpPost("api/subscription/change-plan")]
        public async Task<IActionResult> ChangePlanApi([FromBody] ChangePlanRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                // Si es plan de pago, crear sesión de checkout
                if (request.PlanId != "free")
                {
                    var checkoutUrl = await _subscriptionService.CreateCheckoutSessionAsync(
                        int.Parse(userId), 
                        request.PlanId, 
                        request.BillingCycle);
                    return Ok(new { success = true, checkoutUrl });
                }

                // Si es plan gratuito, cambiar directamente
                var subscription = await _subscriptionService.ChangePlanAsync(int.Parse(userId), request);
                return Ok(new { success = true, subscription });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cambiando plan");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/subscription/cancel")]
        public async Task<IActionResult> CancelSubscriptionApi([FromBody] CancelSubscriptionRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var success = await _subscriptionService.CancelSubscriptionAsync(int.Parse(userId), request);
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cancelando suscripción");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/subscription/resume")]
        public async Task<IActionResult> ResumeSubscriptionApi()
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var success = await _subscriptionService.ResumeSubscriptionAsync(int.Parse(userId));
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error reanudando suscripción");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/payment-method")]
        public async Task<IActionResult> UpdatePaymentMethodApi([FromBody] UpdatePaymentMethodRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var paymentMethod = await _subscriptionService.UpdatePaymentMethodAsync(int.Parse(userId), request);
                return Ok(new { success = true, paymentMethod });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando método de pago");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/stripe/webhook")]
        public async Task<IActionResult> StripeWebhook()
        {
            try
            {
                var json = await new StreamReader(HttpContext.Request.Body).ReadToEndAsync();
                var signature = Request.Headers["Stripe-Signature"].ToString();

                var success = await _subscriptionService.HandleStripeWebhookAsync(json, signature);
                
                if (success)
                {
                    return Ok();
                }
                else
                {
                    return BadRequest();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error procesando webhook de Stripe");
                return StatusCode(500);
            }
        }
    }
}

