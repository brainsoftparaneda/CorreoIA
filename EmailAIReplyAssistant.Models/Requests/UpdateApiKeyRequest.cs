namespace EmailAIReplyAssistant.Models.Requests
{
    public class UpdateApiKeyRequest
    {
        public bool IsActive { get; set; }
        public DateTime ExpirationDate { get; set; }
        public int? CreditsTotal { get; set; }
        public string? KeyType { get; set; }
        public bool? ResetCreditsUsed { get; set; }
    }
}
