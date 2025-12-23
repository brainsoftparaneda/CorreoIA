namespace EmailAIReplyAssistant.Core.Services
{
    public interface ITransactionalEmailService
    {
        Task SendApiKeyActivationEmailAsync(string email, string apiKey, string keyType, int credits, string? userName = null);
        Task SendApiKeyPurchaseConfirmationEmailAsync(string email, string apiKey, string planType, int credits, decimal amount, string currency, string? userName = null);
    }
}

