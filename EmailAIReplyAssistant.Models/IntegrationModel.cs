namespace EmailAIReplyAssistant.Models
{
    public class IntegrationModel
    {
        public string Id { get; set; } = string.Empty;
        public string IntegrationType { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Status { get; set; } = "inactive";
        public bool IsActive { get; set; } = false;
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public DateTime? LastSyncAt { get; set; }
        public string? LastError { get; set; }
        public Dictionary<string, object> Configuration { get; set; } = new Dictionary<string, object>();
    }

    public class IntegrationCatalogModel
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Icon { get; set; } = string.Empty;
        public string Color { get; set; } = "bg-gray-500";
        public bool RequiresOAuth { get; set; } = true;
        public string? OAuthUrl { get; set; }
        public List<string> Features { get; set; } = new List<string>();
        public bool IsAvailable { get; set; } = true;
    }

    public class CreateIntegrationRequest
    {
        public string IntegrationType { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public Dictionary<string, object> Configuration { get; set; } = new Dictionary<string, object>();
    }

    public class UpdateIntegrationRequest
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public Dictionary<string, object> Configuration { get; set; } = new Dictionary<string, object>();
    }

    public class TestConnectionRequest
    {
        public string IntegrationId { get; set; } = string.Empty;
    }

    public class SyncRequest
    {
        public string IntegrationId { get; set; } = string.Empty;
        public string SyncType { get; set; } = "full"; // "full", "incremental"
    }

    public class WebhookRequest
    {
        public int IntegrationId { get; set; }
        public string WebhookUrl { get; set; } = string.Empty;
        public string EventType { get; set; } = string.Empty;
        public string? Secret { get; set; }
    }
}

