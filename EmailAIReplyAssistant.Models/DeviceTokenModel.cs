namespace EmailAIReplyAssistant.Models
{
    public class DeviceTokenModel
    {
        public int Id { get; set; }
        public int ApiKeyId { get; set; }
        public string Token { get; set; } = string.Empty;
        public string DeviceName { get; set; } = string.Empty;
        public string DeviceInfo { get; set; } = string.Empty;
        public string IpAddress { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime LastUsedAt { get; set; }
        public DateTime ExpiresAt { get; set; }
        public bool IsActive { get; set; }
        public DateTime? RevokedAt { get; set; }
        public string? ApiKey { get; set; } // Solo para mostrar en UI
    }
}

