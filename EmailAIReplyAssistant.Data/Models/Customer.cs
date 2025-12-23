namespace EmailAIReplyAssistant.Data.Models
{
    public class Customer
    {
        public int Id { get; set; }
        public string Email { get; set; } = string.Empty;
        public string? Name { get; set; }
        public string? Company { get; set; }
        public string? Phone { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        public int TotalPurchases { get; set; } = 0;
        public decimal TotalSpent { get; set; } = 0;

        // Navegación
        public ICollection<ApiKey> ApiKeys { get; set; } = new List<ApiKey>();
        public ICollection<Purchase> Purchases { get; set; } = new List<Purchase>();
    }
}

