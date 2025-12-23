namespace EmailAIReplyAssistant.Models.Requests
{
    public class CreateApiKeyAdminRequest
    {
        public string Email { get; set; } = string.Empty;
        public string? KeyType { get; set; } = "standard";
        public int? Credits { get; set; } = 1000;
        public int? ExpirationDays { get; set; } = 30;
    }
}
