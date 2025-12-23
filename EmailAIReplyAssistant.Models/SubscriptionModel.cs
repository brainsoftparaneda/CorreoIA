namespace EmailAIReplyAssistant.Models
{
    public class SubscriptionModel
    {
        public string Id { get; set; } = string.Empty;
        public string PlanId { get; set; } = string.Empty;
        public string PlanName { get; set; } = string.Empty;
        public string BillingCycle { get; set; } = "monthly";
        public string Status { get; set; } = "active";
        public DateTime StartDate { get; set; }
        public DateTime? TrialEndDate { get; set; }
        public DateTime? CurrentPeriodStart { get; set; }
        public DateTime? CurrentPeriodEnd { get; set; }
        public DateTime? CanceledAt { get; set; }
        public bool WillCancelAtPeriodEnd { get; set; }
        public bool IsActive { get; set; }
        public PaymentMethodModel? PaymentMethod { get; set; }
        public PlanModel? PlanDetails { get; set; }
    }

    public class PaymentMethodModel
    {
        public string Id { get; set; } = string.Empty;
        public string Type { get; set; } = "card";
        public string? CardBrand { get; set; }
        public string? CardLast4 { get; set; }
        public int? CardExpMonth { get; set; }
        public int? CardExpYear { get; set; }
        public bool IsDefault { get; set; }
    }

    public class PlanModel
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal MonthlyPrice { get; set; }
        public decimal AnnualPrice { get; set; }
        public int? TrialDays { get; set; }
        public Dictionary<string, object> Features { get; set; } = new Dictionary<string, object>();
        public Dictionary<string, object> Limits { get; set; } = new Dictionary<string, object>();
        public bool IsActive { get; set; }
    }

    public class InvoiceModel
    {
        public string Id { get; set; } = string.Empty;
        public string InvoiceNumber { get; set; } = string.Empty;
        public string Status { get; set; } = "draft";
        public decimal Amount { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public string Currency { get; set; } = "usd";
        public DateTime InvoiceDate { get; set; }
        public DateTime? DueDate { get; set; }
        public DateTime? PaidAt { get; set; }
        public string? PdfUrl { get; set; }
        public string? HostedInvoiceUrl { get; set; }
        public string? Description { get; set; }
        public List<InvoiceLineItemModel> LineItems { get; set; } = new List<InvoiceLineItemModel>();
    }

    public class InvoiceLineItemModel
    {
        public string Description { get; set; } = string.Empty;
        public int Quantity { get; set; } = 1;
        public decimal UnitPrice { get; set; }
        public decimal TotalPrice { get; set; }
    }

    public class ChangePlanRequest
    {
        public string PlanId { get; set; } = string.Empty;
        public string BillingCycle { get; set; } = "monthly"; // "monthly", "annual"
    }

    public class UpdatePaymentMethodRequest
    {
        public string PaymentMethodId { get; set; } = string.Empty; // Stripe Payment Method ID
    }

    public class CancelSubscriptionRequest
    {
        public bool CancelImmediately { get; set; } = false; // true = cancel now, false = cancel at period end
    }
}

