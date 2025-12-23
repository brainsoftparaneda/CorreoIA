namespace EmailAIReplyAssistant.Data.Models
{
    public class AnalyticsEvent
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string EventType { get; set; } = string.Empty; // "email_sent", "email_received", "reply_generated", "rule_executed", etc.
        public string Category { get; set; } = string.Empty; // "productivity", "automation", "ai", etc.
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
        public string? EmailId { get; set; }
        public string? RuleId { get; set; }
        public string? ModelId { get; set; }
        public Dictionary<string, object> Metadata { get; set; } = new Dictionary<string, object>();
        public string? MetadataJson { get; set; } // JSON serializado
        public int Duration { get; set; } = 0; // Duración en segundos
        public bool Success { get; set; } = true;

        // Navegación
        public User User { get; set; } = null!;
    }

    public class AnalyticsMetric
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string MetricName { get; set; } = string.Empty; // "emails_processed", "time_saved", "replies_generated", etc.
        public DateTime Date { get; set; }
        public string Period { get; set; } = "daily"; // "daily", "weekly", "monthly"
        public decimal Value { get; set; }
        public string? Unit { get; set; } // "count", "seconds", "percentage", etc.
        public Dictionary<string, object> Dimensions { get; set; } = new Dictionary<string, object>();
        public string? DimensionsJson { get; set; } // JSON serializado
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Navegación
        public User User { get; set; } = null!;
    }

    public class AnalyticsAlert
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string AlertType { get; set; } = string.Empty; // "threshold", "anomaly", "trend"
        public string MetricName { get; set; } = string.Empty;
        public string Condition { get; set; } = string.Empty; // "greater_than", "less_than", "equals", etc.
        public decimal Threshold { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime? LastTriggeredAt { get; set; }
        public int TriggerCount { get; set; } = 0;
        public string? NotificationEmail { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        // Navegación
        public User User { get; set; } = null!;
    }
}

