namespace EmailAIReplyAssistant.Models.Requests
{
    public class UpdatePurchaseStatusRequest
    {
        public string Status { get; set; } = string.Empty; // "pending", "completed", "failed", "refunded"
        public string? TransactionId { get; set; }
    }
}
