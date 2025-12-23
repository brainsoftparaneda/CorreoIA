namespace EmailAIReplyAssistant.Models.Requests
{
    /// <summary>
    /// Request para actualizar una API Key desde el panel de administración
    /// </summary>
    public class AdminUpdateApiKeyRequest
    {
        public bool? IsActive { get; set; }
        public int? CreditsTotal { get; set; }
        public DateTime? ExpirationDate { get; set; }
        public string? Email { get; set; }
        public bool? ResetCreditsUsed { get; set; }
    }
}
