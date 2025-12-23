namespace EmailAIReplyAssistant.Models
{
    public class NotificationModel
    {
        public string Id { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string? ActionUrl { get; set; }
        public string? ActionText { get; set; }
        public bool IsRead { get; set; } = false;
        public DateTime CreatedAt { get; set; }
        public DateTime? ReadAt { get; set; }
        public DateTime? ExpiresAt { get; set; }
        public int Priority { get; set; } = 0;
        public string? Icon { get; set; }
    }

    public class NotificationPreferenceModel
    {
        public string Id { get; set; } = string.Empty;
        public string NotificationType { get; set; } = string.Empty;
        public bool InAppEnabled { get; set; } = true;
        public bool EmailEnabled { get; set; } = false;
        public bool PushEnabled { get; set; } = false;
        public string? EmailFrequency { get; set; }
    }

    public class CreateNotificationRequest
    {
        public int UserId { get; set; }
        public string Type { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string? ActionUrl { get; set; }
        public string? ActionText { get; set; }
        public int Priority { get; set; } = 0;
        public string? Icon { get; set; }
        public DateTime? ExpiresAt { get; set; }
    }

    public class UpdateNotificationPreferenceRequest
    {
        public string NotificationType { get; set; } = string.Empty;
        public bool InAppEnabled { get; set; } = true;
        public bool EmailEnabled { get; set; } = false;
        public bool PushEnabled { get; set; } = false;
        public string? EmailFrequency { get; set; }
    }

    public class NotificationStats
    {
        public int Total { get; set; }
        public int Unread { get; set; }
        public int HighPriority { get; set; }
        public DateTime? LastNotificationAt { get; set; }
    }
}

