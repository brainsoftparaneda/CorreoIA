namespace EmailAIReplyAssistant.Data.Models
{
    public class Purchase
    {
        public int Id { get; set; }
        public int CustomerId { get; set; }
        public int? ApiKeyId { get; set; }
        public string PlanType { get; set; } = string.Empty; // "demo", "basic", "premium", "enterprise"
        public int Credits { get; set; } = 0;
        public decimal Amount { get; set; } = 0;
        public string Currency { get; set; } = "USD";
        public string? PaymentMethod { get; set; }
        public string PaymentStatus { get; set; } = "pending"; // "pending", "completed", "failed", "refunded"
        public string? TransactionId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? CompletedAt { get; set; }
        public DateTime? ExpiresAt { get; set; }
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        // Navegación
        public Customer Customer { get; set; } = null!;
        public ApiKey? ApiKey { get; set; }
    }
}

