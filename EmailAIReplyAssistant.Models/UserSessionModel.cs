namespace EmailAIReplyAssistant.Models
{
    public class UserSessionModel
    {
        public int Id { get; set; }
        public string UserKey { get; set; } = string.Empty;
        public string DeviceToken { get; set; } = string.Empty;
        public string? DeviceFingerprint { get; set; }
        public string? BrowserInfo { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime LastUsed { get; set; }
        public DateTime ExpiresAt { get; set; }
        public bool IsActive { get; set; }
        public int? ApiKeyId { get; set; }
    }
}

