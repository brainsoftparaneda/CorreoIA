using EmailAIReplyAssistant.Models;

namespace EmailAIReplyAssistant.Core.Services
{
    public interface IIntegrationService
    {
        Task<List<IntegrationCatalogModel>> GetAvailableIntegrationsAsync();
        Task<List<IntegrationModel>> GetUserIntegrationsAsync(int userId);
        Task<IntegrationModel?> GetIntegrationAsync(int userId, string integrationId);
        Task<IntegrationModel> CreateIntegrationAsync(int userId, CreateIntegrationRequest request);
        Task<IntegrationModel> UpdateIntegrationAsync(int userId, UpdateIntegrationRequest request);
        Task<bool> DeleteIntegrationAsync(int userId, string integrationId);
        Task<bool> ActivateIntegrationAsync(int userId, string integrationId);
        Task<bool> DeactivateIntegrationAsync(int userId, string integrationId);
        Task<bool> TestConnectionAsync(int userId, string integrationId);
        Task<bool> SyncIntegrationAsync(int userId, SyncRequest request);
        Task<string> GetOAuthUrlAsync(int userId, string integrationType);
        Task<bool> HandleOAuthCallbackAsync(int userId, string integrationType, string code, string? state);
        Task<List<EmailAIReplyAssistant.Data.Models.IntegrationLog>> GetIntegrationLogsAsync(int userId, string integrationId, int limit = 50);
        Task<bool> CreateWebhookAsync(int userId, WebhookRequest request);
        Task<bool> DeleteWebhookAsync(int userId, int webhookId);
        Task<bool> TriggerWebhookAsync(int integrationId, string eventType, Dictionary<string, object> payload);
    }
}

