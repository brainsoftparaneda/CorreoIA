namespace EmailAIReplyAssistant.Data.Models
{
    public class Integration
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string IntegrationType { get; set; } = string.Empty; // "slack", "trello", "google_calendar", etc.
        public string Name { get; set; } = string.Empty;
        public string Status { get; set; } = "inactive"; // "active", "inactive", "error", "pending"
        public string? AccessToken { get; set; }
        public string? RefreshToken { get; set; }
        public DateTime? TokenExpiresAt { get; set; }
        public string? ConfigurationJson { get; set; } // JSON con configuración específica
        public bool IsActive { get; set; } = false;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? LastSyncAt { get; set; }
        public string? LastError { get; set; }
        public int RetryCount { get; set; } = 0;
        public DateTime? NextRetryAt { get; set; }

        // Navegación
        public User User { get; set; } = null!;
        public ICollection<IntegrationLog> Logs { get; set; } = new List<IntegrationLog>();
        public ICollection<Webhook> Webhooks { get; set; } = new List<Webhook>();
    }

    public class IntegrationLog
    {
        public int Id { get; set; }
        public int IntegrationId { get; set; }
        public string EventType { get; set; } = string.Empty; // "sync", "webhook", "error", "success"
        public string Status { get; set; } = string.Empty; // "success", "error", "warning"
        public string Message { get; set; } = string.Empty;
        public string? DetailsJson { get; set; } // JSON con detalles adicionales
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Navegación
        public Integration Integration { get; set; } = null!;
    }

    public class Webhook
    {
        public int Id { get; set; }
        public int IntegrationId { get; set; }
        public string WebhookUrl { get; set; } = string.Empty;
        public string EventType { get; set; } = string.Empty; // "email_received", "reply_sent", "rule_executed", etc.
        public string? Secret { get; set; } // Secret para validar webhooks
        public bool IsActive { get; set; } = true;
        public int SuccessCount { get; set; } = 0;
        public int FailureCount { get; set; } = 0;
        public DateTime? LastTriggeredAt { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        // Navegación
        public Integration Integration { get; set; } = null!;
    }

    public class IntegrationCatalog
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
}

