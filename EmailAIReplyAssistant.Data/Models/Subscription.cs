namespace EmailAIReplyAssistant.Data.Models
{
    public class Subscription
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string PlanId { get; set; } = string.Empty; // "free", "basic", "premium"
        public string PlanName { get; set; } = string.Empty;
        public string BillingCycle { get; set; } = "monthly"; // "monthly", "annual"
        public string Status { get; set; } = "active"; // "active", "canceled", "past_due", "trialing", "expired"
        public string? StripeSubscriptionId { get; set; }
        public string? StripeCustomerId { get; set; }
        public string? StripePriceId { get; set; }
        public DateTime StartDate { get; set; } = DateTime.UtcNow;
        public DateTime? TrialEndDate { get; set; }
        public DateTime? CurrentPeriodStart { get; set; }
        public DateTime? CurrentPeriodEnd { get; set; }
        public DateTime? CanceledAt { get; set; }
        public DateTime? CancelAtPeriodEnd { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        public bool IsActive { get; set; } = true;

        // Navegación
        public User User { get; set; } = null!;
        public ICollection<Invoice> Invoices { get; set; } = new List<Invoice>();
        public PaymentMethod? PaymentMethod { get; set; }
    }

    public class Invoice
    {
        public int Id { get; set; }
        public int SubscriptionId { get; set; }
        public int UserId { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public string Status { get; set; } = "draft"; // "draft", "open", "paid", "void", "uncollectible"
        public string? StripeInvoiceId { get; set; }
        public decimal Amount { get; set; }
        public string Currency { get; set; } = "usd";
        public decimal TaxAmount { get; set; } = 0;
        public decimal TotalAmount { get; set; }
        public DateTime InvoiceDate { get; set; } = DateTime.UtcNow;
        public DateTime? DueDate { get; set; }
        public DateTime? PaidAt { get; set; }
        public string? PdfUrl { get; set; }
        public string? HostedInvoiceUrl { get; set; }
        public string? Description { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Navegación
        public Subscription Subscription { get; set; } = null!;
        public User User { get; set; } = null!;
        public ICollection<InvoiceLineItem> LineItems { get; set; } = new List<InvoiceLineItem>();
    }

    public class InvoiceLineItem
    {
        public int Id { get; set; }
        public int InvoiceId { get; set; }
        public string Description { get; set; } = string.Empty;
        public int Quantity { get; set; } = 1;
        public decimal UnitPrice { get; set; }
        public decimal TotalPrice { get; set; }
        public string? StripeLineItemId { get; set; }

        // Navegación
        public Invoice Invoice { get; set; } = null!;
    }

    public class PaymentMethod
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string Type { get; set; } = "card"; // "card", "bank_account", etc.
        public string? StripePaymentMethodId { get; set; }
        public string? CardBrand { get; set; } // "visa", "mastercard", etc.
        public string? CardLast4 { get; set; }
        public int? CardExpMonth { get; set; }
        public int? CardExpYear { get; set; }
        public bool IsDefault { get; set; } = false;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        // Navegación
        public User User { get; set; } = null!;
    }

    public class Plan
    {
        public string Id { get; set; } = string.Empty; // "free", "basic", "premium"
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal MonthlyPrice { get; set; }
        public decimal AnnualPrice { get; set; }
        public int? TrialDays { get; set; }
        public Dictionary<string, object> Features { get; set; } = new Dictionary<string, object>();
        public Dictionary<string, object> Limits { get; set; } = new Dictionary<string, object>();
        public bool IsActive { get; set; } = true;
    }
}

