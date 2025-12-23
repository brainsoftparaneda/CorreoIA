namespace EmailAIReplyAssistant.Data.Models
{
    public class Notification
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string Type { get; set; } = string.Empty; // "info", "success", "warning", "error", "email", "system"
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string? ActionUrl { get; set; } // URL para acción relacionada
        public string? ActionText { get; set; } // Texto del botón de acción
        public bool IsRead { get; set; } = false;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ReadAt { get; set; }
        public DateTime? ExpiresAt { get; set; }
        public int Priority { get; set; } = 0; // 0 = normal, 1 = high, 2 = urgent
        public string? Icon { get; set; } // Font Awesome icon class
        public string? MetadataJson { get; set; } // JSON con datos adicionales

        // Navegación
        public User User { get; set; } = null!;
    }

    public class NotificationPreference
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string NotificationType { get; set; } = string.Empty; // "email_received", "rule_executed", "model_trained", etc.
        public bool InAppEnabled { get; set; } = true;
        public bool EmailEnabled { get; set; } = false;
        public bool PushEnabled { get; set; } = false;
        public string? EmailFrequency { get; set; } // "immediate", "daily", "weekly"
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        // Navegación
        public User User { get; set; } = null!;
    }

    public class ScheduledNotification
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string Type { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public DateTime ScheduledFor { get; set; }
        public string ScheduleType { get; set; } = "once"; // "once", "daily", "weekly", "monthly"
        public bool IsActive { get; set; } = true;
        public DateTime? LastSentAt { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Navegación
        public User User { get; set; } = null!;
    }
}

