namespace EmailAIReplyAssistant.Models.Requests
{
    /// <summary>
    /// Request para listar correos desde aplicación móvil
    /// </summary>
    public class MobileEmailListRequest
    {
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public string? Search { get; set; }
        public string? Filter { get; set; } // "all", "unread", "read"
        public string? Sort { get; set; } // "date", "subject", "from"
        public string? AccountId { get; set; } // ID de la cuenta de email a usar
        public string? Provider { get; set; } // "Gmail" o "Outlook365"
    }
}
