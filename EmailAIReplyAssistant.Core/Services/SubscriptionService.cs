using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;
using EmailAIReplyAssistant.Models;
using System.Text.Json;
using Stripe;
using Stripe.Checkout;
using StripeSubscription = Stripe.Subscription;
using StripePaymentMethod = Stripe.PaymentMethod;
using StripeInvoice = Stripe.Invoice;

namespace EmailAIReplyAssistant.Core.Services
{
    public class SubscriptionService : ISubscriptionService
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<SubscriptionService> _logger;
        private readonly IConfiguration _configuration;
        private readonly string _stripeSecretKey;
        private readonly string _stripeWebhookSecret;

        // Planes disponibles
        private static readonly Dictionary<string, PlanModel> _plans = new Dictionary<string, PlanModel>
        {
            ["free"] = new PlanModel
            {
                Id = "free",
                Name = "Free",
                Description = "Plan gratuito con funcionalidades básicas",
                MonthlyPrice = 0,
                AnnualPrice = 0,
                TrialDays = null,
                Features = new Dictionary<string, object>
                {
                    ["emails_per_month"] = 100,
                    ["ai_suggestions_per_month"] = 10,
                    ["automation_rules"] = 3,
                    ["ai_models"] = 1,
                    ["support"] = "community"
                },
                Limits = new Dictionary<string, object>
                {
                    ["max_email_accounts"] = 1,
                    ["max_automation_rules"] = 3,
                    ["max_ai_models"] = 1
                },
                IsActive = true
            },
            ["basic"] = new PlanModel
            {
                Id = "basic",
                Name = "Basic",
                Description = "Plan básico para uso personal",
                MonthlyPrice = 9.99m,
                AnnualPrice = 99.99m,
                TrialDays = 14,
                Features = new Dictionary<string, object>
                {
                    ["emails_per_month"] = 1000,
                    ["ai_suggestions_per_month"] = 100,
                    ["automation_rules"] = 20,
                    ["ai_models"] = 5,
                    ["support"] = "email"
                },
                Limits = new Dictionary<string, object>
                {
                    ["max_email_accounts"] = 3,
                    ["max_automation_rules"] = 20,
                    ["max_ai_models"] = 5
                },
                IsActive = true
            },
            ["premium"] = new PlanModel
            {
                Id = "premium",
                Name = "Premium",
                Description = "Plan premium con todas las funcionalidades",
                MonthlyPrice = 29.99m,
                AnnualPrice = 299.99m,
                TrialDays = 14,
                Features = new Dictionary<string, object>
                {
                    ["emails_per_month"] = -1, // Unlimited
                    ["ai_suggestions_per_month"] = -1, // Unlimited
                    ["automation_rules"] = -1, // Unlimited
                    ["ai_models"] = -1, // Unlimited
                    ["support"] = "priority"
                },
                Limits = new Dictionary<string, object>
                {
                    ["max_email_accounts"] = -1, // Unlimited
                    ["max_automation_rules"] = -1, // Unlimited
                    ["max_ai_models"] = -1 // Unlimited
                },
                IsActive = true
            }
        };

        public SubscriptionService(
            ApplicationDbContext dbContext,
            ILogger<SubscriptionService> logger,
            IConfiguration configuration)
        {
            _dbContext = dbContext;
            _logger = logger;
            _configuration = configuration;
            _stripeSecretKey = configuration["Stripe:SecretKey"] ?? string.Empty;
            _stripeWebhookSecret = configuration["Stripe:WebhookSecret"] ?? string.Empty;

            if (!string.IsNullOrEmpty(_stripeSecretKey))
            {
                StripeConfiguration.ApiKey = _stripeSecretKey;
            }
        }

        public async Task<SubscriptionModel?> GetSubscriptionAsync(int userId)
        {
            try
            {
                var subscription = await _dbContext.Subscriptions
                    .Include(s => s.PaymentMethod)
                    .FirstOrDefaultAsync(s => s.UserId == userId && s.IsActive);

                if (subscription == null)
                {
                    // Crear suscripción gratuita por defecto
                    return await CreateFreeSubscriptionAsync(userId);
                }

                return MapToSubscriptionModel(subscription);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo suscripción para usuario {UserId}", userId);
                return null;
            }
        }

        public async Task<List<PlanModel>> GetAvailablePlansAsync()
        {
            return await Task.FromResult(_plans.Values.Where(p => p.IsActive).ToList());
        }

        public async Task<SubscriptionModel> ChangePlanAsync(int userId, ChangePlanRequest request)
        {
            try
            {
                var subscription = await _dbContext.Subscriptions
                    .FirstOrDefaultAsync(s => s.UserId == userId && s.IsActive);

                if (subscription == null)
                {
                    throw new InvalidOperationException("No hay suscripción activa");
                }

                if (!_plans.ContainsKey(request.PlanId))
                {
                    throw new ArgumentException("Plan no válido");
                }

                var newPlan = _plans[request.PlanId];

                // Si es plan gratuito, cambiar directamente
                if (request.PlanId == "free")
                {
                    subscription.PlanId = "free";
                    subscription.PlanName = newPlan.Name;
                    subscription.BillingCycle = "monthly";
                    subscription.Status = "active";
                    subscription.UpdatedAt = DateTime.UtcNow;
                    await _dbContext.SaveChangesAsync();

                    // Actualizar usuario
                    var user = await _dbContext.Users.FindAsync(userId);
                    if (user != null)
                    {
                        user.PlanType = "free";
                        await _dbContext.SaveChangesAsync();
                    }

                    return MapToSubscriptionModel(subscription);
                }

                // Para planes de pago, crear sesión de checkout de Stripe
                // En producción, aquí crearías la sesión de Stripe
                subscription.PlanId = request.PlanId;
                subscription.PlanName = newPlan.Name;
                subscription.BillingCycle = request.BillingCycle;
                subscription.UpdatedAt = DateTime.UtcNow;

                await _dbContext.SaveChangesAsync();

                // Actualizar usuario
                var user2 = await _dbContext.Users.FindAsync(userId);
                if (user2 != null)
                {
                    user2.PlanType = request.PlanId;
                    await _dbContext.SaveChangesAsync();
                }

                return MapToSubscriptionModel(subscription);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cambiando plan para usuario {UserId}", userId);
                throw;
            }
        }

        public async Task<bool> CancelSubscriptionAsync(int userId, CancelSubscriptionRequest request)
        {
            try
            {
                var subscription = await _dbContext.Subscriptions
                    .FirstOrDefaultAsync(s => s.UserId == userId && s.IsActive);

                if (subscription == null)
                {
                    return false;
                }

                if (request.CancelImmediately)
                {
                    subscription.Status = "canceled";
                    subscription.CanceledAt = DateTime.UtcNow;
                    subscription.IsActive = false;
                    
                    // Cambiar a plan gratuito
                    subscription.PlanId = "free";
                    subscription.PlanName = "Free";
                }
                else
                {
                    subscription.CancelAtPeriodEnd = subscription.CurrentPeriodEnd ?? DateTime.UtcNow.AddMonths(1);
                    subscription.CanceledAt = DateTime.UtcNow;
                }

                subscription.UpdatedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cancelando suscripción para usuario {UserId}", userId);
                return false;
            }
        }

        public async Task<bool> ResumeSubscriptionAsync(int userId)
        {
            try
            {
                var subscription = await _dbContext.Subscriptions
                    .FirstOrDefaultAsync(s => s.UserId == userId);

                if (subscription == null)
                {
                    return false;
                }

                subscription.CancelAtPeriodEnd = null;
                subscription.CanceledAt = null;
                subscription.Status = "active";
                subscription.UpdatedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error reanudando suscripción para usuario {UserId}", userId);
                return false;
            }
        }

        public async Task<List<InvoiceModel>> GetInvoicesAsync(int userId, int limit = 50)
        {
            try
            {
                var invoices = await _dbContext.Invoices
                    .Include(i => i.LineItems)
                    .Where(i => i.UserId == userId)
                    .OrderByDescending(i => i.InvoiceDate)
                    .Take(limit)
                    .ToListAsync();

                return invoices.Select(i => MapToInvoiceModel(i)).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo facturas para usuario {UserId}", userId);
                return new List<InvoiceModel>();
            }
        }

        public async Task<InvoiceModel?> GetInvoiceAsync(int userId, string invoiceId)
        {
            try
            {
                if (!int.TryParse(invoiceId, out var id))
                {
                    return null;
                }

                var invoice = await _dbContext.Invoices
                    .Include(i => i.LineItems)
                    .FirstOrDefaultAsync(i => i.Id == id && i.UserId == userId);

                return invoice != null ? MapToInvoiceModel(invoice) : null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo factura {InvoiceId}", invoiceId);
                return null;
            }
        }

        public async Task<PaymentMethodModel?> GetPaymentMethodAsync(int userId)
        {
            try
            {
                var paymentMethod = await _dbContext.PaymentMethods
                    .FirstOrDefaultAsync(pm => pm.UserId == userId && pm.IsDefault);

                return paymentMethod != null ? MapToPaymentMethodModel(paymentMethod) : null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo método de pago para usuario {UserId}", userId);
                return null;
            }
        }

        public async Task<PaymentMethodModel> UpdatePaymentMethodAsync(int userId, UpdatePaymentMethodRequest request)
        {
            try
            {
                // En producción, aquí actualizarías el método de pago en Stripe
                var paymentMethod = await _dbContext.PaymentMethods
                    .FirstOrDefaultAsync(pm => pm.UserId == userId && pm.IsDefault);

                if (paymentMethod == null)
                {
                    paymentMethod = new Data.Models.PaymentMethod
                    {
                        UserId = userId,
                        Type = "card",
                        StripePaymentMethodId = request.PaymentMethodId,
                        IsDefault = true,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    };
                    _dbContext.PaymentMethods.Add(paymentMethod);
                }
                else
                {
                    paymentMethod.StripePaymentMethodId = request.PaymentMethodId;
                    paymentMethod.UpdatedAt = DateTime.UtcNow;
                }

                await _dbContext.SaveChangesAsync();
                return MapToPaymentMethodModel(paymentMethod);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando método de pago");
                throw;
            }
        }

        public async Task<string> CreateCheckoutSessionAsync(int userId, string planId, string billingCycle)
        {
            try
            {
                if (!_plans.ContainsKey(planId))
                {
                    throw new ArgumentException("Plan no válido");
                }

                var plan = _plans[planId];
                var price = billingCycle == "annual" ? plan.AnnualPrice : plan.MonthlyPrice;

                if (string.IsNullOrEmpty(_stripeSecretKey))
                {
                    // Modo desarrollo sin Stripe
                    return $"/billing/subscription?success=true&plan={planId}";
                }

                var options = new SessionCreateOptions
                {
                    PaymentMethodTypes = new List<string> { "card" },
                    LineItems = new List<SessionLineItemOptions>
                    {
                        new SessionLineItemOptions
                        {
                            PriceData = new SessionLineItemPriceDataOptions
                            {
                                UnitAmount = (long)(price * 100), // Convertir a centavos
                                Currency = "usd",
                                ProductData = new SessionLineItemPriceDataProductDataOptions
                                {
                                    Name = plan.Name,
                                    Description = plan.Description
                                },
                                Recurring = new SessionLineItemPriceDataRecurringOptions
                                {
                                    Interval = billingCycle == "annual" ? "year" : "month"
                                }
                            },
                            Quantity = 1
                        }
                    },
                    Mode = "subscription",
                    SuccessUrl = $"{_configuration["AppSettings:BaseUrl"]}/billing/subscription?success=true&session_id={{CHECKOUT_SESSION_ID}}",
                    CancelUrl = $"{_configuration["AppSettings:BaseUrl"]}/billing/subscription?canceled=true",
                    ClientReferenceId = userId.ToString(),
                    Metadata = new Dictionary<string, string>
                    {
                        { "user_id", userId.ToString() },
                        { "plan_id", planId },
                        { "billing_cycle", billingCycle }
                    }
                };

                var service = new SessionService();
                var session = await service.CreateAsync(options);

                return session.Url;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creando sesión de checkout");
                throw;
            }
        }

        public async Task<bool> HandleStripeWebhookAsync(string json, string signature)
        {
            try
            {
                if (string.IsNullOrEmpty(_stripeWebhookSecret))
                {
                    _logger.LogWarning("Stripe webhook secret no configurado");
                    return false;
                }

                var stripeEvent = EventUtility.ConstructEvent(json, signature, _stripeWebhookSecret);

                switch (stripeEvent.Type)
                {
                    case "checkout.session.completed":
                        await HandleCheckoutSessionCompletedAsync(stripeEvent);
                        break;
                    case "customer.subscription.updated":
                        await HandleSubscriptionUpdatedAsync(stripeEvent);
                        break;
                    case "customer.subscription.deleted":
                        await HandleSubscriptionDeletedAsync(stripeEvent);
                        break;
                    case "invoice.paid":
                        await HandleInvoicePaidAsync(stripeEvent);
                        break;
                    case "invoice.payment_failed":
                        await HandleInvoicePaymentFailedAsync(stripeEvent);
                        break;
                }

                return true;
            }
            catch (StripeException ex)
            {
                _logger.LogError(ex, "Error procesando webhook de Stripe");
                return false;
            }
        }

        public async Task<bool> HasFeatureAsync(int userId, string feature)
        {
            try
            {
                var subscription = await GetSubscriptionAsync(userId);
                if (subscription == null || subscription.PlanDetails == null)
                {
                    return false;
                }

                return subscription.PlanDetails.Features.ContainsKey(feature);
            }
            catch
            {
                return false;
            }
        }

        public async Task<int> GetLimitAsync(int userId, string limitName)
        {
            try
            {
                var subscription = await GetSubscriptionAsync(userId);
                if (subscription == null || subscription.PlanDetails == null)
                {
                    return 0;
                }

                if (subscription.PlanDetails.Limits.ContainsKey(limitName))
                {
                    var limit = subscription.PlanDetails.Limits[limitName];
                    if (limit is int intLimit)
                    {
                        return intLimit;
                    }
                    if (limit is long longLimit)
                    {
                        return (int)longLimit;
                    }
                }

                return 0;
            }
            catch
            {
                return 0;
            }
        }

        private async Task<SubscriptionModel> CreateFreeSubscriptionAsync(int userId)
        {
            var subscription = new Data.Models.Subscription
            {
                UserId = userId,
                PlanId = "free",
                PlanName = "Free",
                BillingCycle = "monthly",
                Status = "active",
                StartDate = DateTime.UtcNow,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _dbContext.Subscriptions.Add(subscription);
            await _dbContext.SaveChangesAsync();

            return MapToSubscriptionModel(subscription);
        }

        private SubscriptionModel MapToSubscriptionModel(Data.Models.Subscription subscription)
        {
            var planDetails = _plans.ContainsKey(subscription.PlanId) 
                ? _plans[subscription.PlanId] 
                : null;

            return new SubscriptionModel
            {
                Id = subscription.Id.ToString(),
                PlanId = subscription.PlanId,
                PlanName = subscription.PlanName,
                BillingCycle = subscription.BillingCycle,
                Status = subscription.Status,
                StartDate = subscription.StartDate,
                TrialEndDate = subscription.TrialEndDate,
                CurrentPeriodStart = subscription.CurrentPeriodStart,
                CurrentPeriodEnd = subscription.CurrentPeriodEnd,
                CanceledAt = subscription.CanceledAt,
                WillCancelAtPeriodEnd = subscription.CancelAtPeriodEnd.HasValue,
                IsActive = subscription.IsActive,
                PaymentMethod = subscription.PaymentMethod != null 
                    ? MapToPaymentMethodModel(subscription.PaymentMethod) 
                    : null,
                PlanDetails = planDetails
            };
        }

        private PaymentMethodModel MapToPaymentMethodModel(Data.Models.PaymentMethod paymentMethod)
        {
            return new PaymentMethodModel
            {
                Id = paymentMethod.Id.ToString(),
                Type = paymentMethod.Type,
                CardBrand = paymentMethod.CardBrand,
                CardLast4 = paymentMethod.CardLast4,
                CardExpMonth = paymentMethod.CardExpMonth,
                CardExpYear = paymentMethod.CardExpYear,
                IsDefault = paymentMethod.IsDefault
            };
        }

        private InvoiceModel MapToInvoiceModel(Data.Models.Invoice invoice)
        {
            return new InvoiceModel
            {
                Id = invoice.Id.ToString(),
                InvoiceNumber = invoice.InvoiceNumber,
                Status = invoice.Status,
                Amount = invoice.Amount,
                TaxAmount = invoice.TaxAmount,
                TotalAmount = invoice.TotalAmount,
                Currency = invoice.Currency,
                InvoiceDate = invoice.InvoiceDate,
                DueDate = invoice.DueDate,
                PaidAt = invoice.PaidAt,
                PdfUrl = invoice.PdfUrl,
                HostedInvoiceUrl = invoice.HostedInvoiceUrl,
                Description = invoice.Description,
                LineItems = invoice.LineItems.Select(li => new InvoiceLineItemModel
                {
                    Description = li.Description,
                    Quantity = li.Quantity,
                    UnitPrice = li.UnitPrice,
                    TotalPrice = li.TotalPrice
                }).ToList()
            };
        }

        private async Task HandleCheckoutSessionCompletedAsync(Event stripeEvent)
        {
            var session = stripeEvent.Data.Object as Session;
            if (session == null) return;

            var userId = int.Parse(session.Metadata["user_id"]);
            var planId = session.Metadata["plan_id"];
            var billingCycle = session.Metadata["billing_cycle"];

            // Actualizar suscripción
            var subscription = await _dbContext.Subscriptions
                .FirstOrDefaultAsync(s => s.UserId == userId && s.IsActive);

            if (subscription != null)
            {
                subscription.StripeCustomerId = session.CustomerId;
                subscription.StripeSubscriptionId = session.SubscriptionId;
                subscription.PlanId = planId;
                subscription.BillingCycle = billingCycle;
                subscription.Status = "active";
                subscription.UpdatedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();
            }
        }

        private async Task HandleSubscriptionUpdatedAsync(Event stripeEvent)
        {
            var stripeSubscription = stripeEvent.Data.Object as StripeSubscription;
            if (stripeSubscription == null) return;

            var subscription = await _dbContext.Subscriptions
                .FirstOrDefaultAsync(s => s.StripeSubscriptionId == stripeSubscription.Id);

            if (subscription != null)
            {
                subscription.Status = stripeSubscription.Status;
                subscription.CurrentPeriodStart = stripeSubscription.CurrentPeriodStart;
                subscription.CurrentPeriodEnd = stripeSubscription.CurrentPeriodEnd;
                subscription.UpdatedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();
            }
        }

        private async Task HandleSubscriptionDeletedAsync(Event stripeEvent)
        {
            var stripeSubscription = stripeEvent.Data.Object as StripeSubscription;
            if (stripeSubscription == null) return;

            var subscription = await _dbContext.Subscriptions
                .FirstOrDefaultAsync(s => s.StripeSubscriptionId == stripeSubscription.Id);

            if (subscription != null)
            {
                subscription.Status = "canceled";
                subscription.IsActive = false;
                subscription.CanceledAt = DateTime.UtcNow;
                subscription.PlanId = "free";
                subscription.PlanName = "Free";
                subscription.UpdatedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();
            }
        }

        private async Task HandleInvoicePaidAsync(Event stripeEvent)
        {
            var stripeInvoice = stripeEvent.Data.Object as StripeInvoice;
            if (stripeInvoice == null) return;

            var subscription = await _dbContext.Subscriptions
                .FirstOrDefaultAsync(s => s.StripeSubscriptionId == stripeInvoice.SubscriptionId);

            if (subscription != null)
            {
                var invoice = new Data.Models.Invoice
                {
                    SubscriptionId = subscription.Id,
                    UserId = subscription.UserId,
                    InvoiceNumber = stripeInvoice.Number ?? $"INV-{DateTime.UtcNow:yyyyMMddHHmmss}",
                    Status = "paid",
                    StripeInvoiceId = stripeInvoice.Id,
                    Amount = (decimal)(stripeInvoice.AmountDue / 100.0m),
                    Currency = stripeInvoice.Currency,
                    TaxAmount = (decimal)((stripeInvoice.Tax ?? 0) / 100.0m),
                    TotalAmount = (decimal)(stripeInvoice.Total / 100.0m),
                    InvoiceDate = stripeInvoice.Created,
                    PaidAt = stripeInvoice.StatusTransitions?.PaidAt,
                    PdfUrl = stripeInvoice.InvoicePdf,
                    HostedInvoiceUrl = stripeInvoice.HostedInvoiceUrl,
                    Description = stripeInvoice.Description,
                    CreatedAt = DateTime.UtcNow
                };

                _dbContext.Invoices.Add(invoice);
                await _dbContext.SaveChangesAsync();
            }
        }

        private async Task HandleInvoicePaymentFailedAsync(Event stripeEvent)
        {
            var stripeInvoice = stripeEvent.Data.Object as StripeInvoice;
            if (stripeInvoice == null) return;

            var subscription = await _dbContext.Subscriptions
                .FirstOrDefaultAsync(s => s.StripeSubscriptionId == stripeInvoice.SubscriptionId);

            if (subscription != null)
            {
                subscription.Status = "past_due";
                subscription.UpdatedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();
            }
        }
    }
}

