namespace EmailAIReplyAssistant.Models.Requests
{
    public class CreatePurchaseRequest
    {
        public string Email { get; set; } = string.Empty;
        public string? CustomerName { get; set; }
        public string? Company { get; set; }
        public string? Phone { get; set; }
        public string PlanType { get; set; } = "basic"; // "demo", "basic", "premium", "enterprise"
        public int Credits { get; set; } = 1000;
        public decimal Amount { get; set; } = 0;
        public string? ApiKeyId { get; set; }
    }
}
