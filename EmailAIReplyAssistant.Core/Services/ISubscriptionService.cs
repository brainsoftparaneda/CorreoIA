using EmailAIReplyAssistant.Models;

namespace EmailAIReplyAssistant.Core.Services
{
    public interface ISubscriptionService
    {
        Task<SubscriptionModel?> GetSubscriptionAsync(int userId);
        Task<List<PlanModel>> GetAvailablePlansAsync();
        Task<SubscriptionModel> ChangePlanAsync(int userId, ChangePlanRequest request);
        Task<bool> CancelSubscriptionAsync(int userId, CancelSubscriptionRequest request);
        Task<bool> ResumeSubscriptionAsync(int userId);
        Task<List<InvoiceModel>> GetInvoicesAsync(int userId, int limit = 50);
        Task<InvoiceModel?> GetInvoiceAsync(int userId, string invoiceId);
        Task<PaymentMethodModel?> GetPaymentMethodAsync(int userId);
        Task<PaymentMethodModel> UpdatePaymentMethodAsync(int userId, UpdatePaymentMethodRequest request);
        Task<string> CreateCheckoutSessionAsync(int userId, string planId, string billingCycle);
        Task<bool> HandleStripeWebhookAsync(string json, string signature);
        Task<bool> HasFeatureAsync(int userId, string feature);
        Task<int> GetLimitAsync(int userId, string limitName);
    }
}

