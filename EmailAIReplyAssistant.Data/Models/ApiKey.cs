namespace EmailAIReplyAssistant.Data.Models
{
    public class ApiKey
    {
        public int Id { get; set; }
        public string Key { get; set; } = string.Empty;
        public int? CustomerId { get; set; }
        public int? UserId { get; set; } // Nueva relación con User
        public string Email { get; set; } = string.Empty;
        public string KeyType { get; set; } = "standard"; // "demo" o "standard"
        public DateTime ExpirationDate { get; set; }
        public bool IsActive { get; set; } = true;
        public int CreditsUsed { get; set; } = 0;
        public int CreditsTotal { get; set; } = 0;
        public int AiSuggestionsUsed { get; set; } = 0; // Para demo: máximo 10
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? LastUsedAt { get; set; }

        // Navegación
        public Customer? Customer { get; set; }
        public User? User { get; set; }
        public ICollection<EmailAccount> EmailAccounts { get; set; } = new List<EmailAccount>();
        public ICollection<DeviceToken> DeviceTokens { get; set; } = new List<DeviceToken>();
    }
}

