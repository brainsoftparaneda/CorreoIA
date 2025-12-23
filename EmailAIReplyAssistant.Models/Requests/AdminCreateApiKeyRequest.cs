namespace EmailAIReplyAssistant.Models.Requests
{
    /// <summary>
    /// Request para crear una API Key desde el panel de administración
    /// </summary>
    public class AdminCreateApiKeyRequest
    {
        public string Email { get; set; } = string.Empty;
        public string? KeyType { get; set; } = "standard"; // "demo" o "standard"
        public int? CreditsTotal { get; set; }
        public DateTime? ExpirationDate { get; set; }
    }
}
