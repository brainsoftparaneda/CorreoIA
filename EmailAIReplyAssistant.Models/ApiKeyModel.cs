namespace EmailAIReplyAssistant.Models
{
    public class ApiKeyModel
    {
        public string Key { get; set; }
        public string Email { get; set; }
        public DateTime ExpirationDate { get; set; }
        public bool IsActive { get; set; }
        public int CreditsUsed { get; set; }
        public int CreditsTotal { get; set; }
        public string? KeyType { get; set; } // "demo" o "standard"
        public int? AiSuggestionsUsed { get; set; } // Para demo

        public ApiKeyModel()
        {
            Key = string.Empty;
            Email = string.Empty;
        }
    }

    public class ApiKeyValidationResult
    {
        public bool IsValid { get; set; }
        public string Message { get; set; }
        public ApiKeyModel ApiKeyInfo { get; set; }
        public bool RequiresPurchase { get; set; } = false; // Indica si se requiere comprar más créditos

        public ApiKeyValidationResult()
        {
            Message = string.Empty;
            ApiKeyInfo = new ApiKeyModel();
        }
    }
}