using EmailAIReplyAssistant.Models;
using System.Collections.Generic;

namespace EmailAIReplyAssistant.Models
{
    public class EmailInboxViewModel
    {
        public List<EmailMessage> Emails { get; set; } = new List<EmailMessage>();
        public int CurrentPage { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public int TotalCount { get; set; }
        public int TotalPages => PageSize > 0 ? (int)Math.Ceiling(TotalCount / (double)PageSize) : 0;
        public bool HasPrevious => CurrentPage > 1;
        public bool HasNext => CurrentPage < TotalPages;
        public string SearchQuery { get; set; } = string.Empty;
        public string Mode { get; set; } = "demo";
        public bool IsDemoMode { get; set; } = true;
        public string ApiKey { get; set; } = string.Empty;
        public int CreditsRemaining { get; set; }
        public string UserEmail { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string FilterBy { get; set; } = "all";
        public string SortBy { get; set; } = "date";
        public string Provider { get; set; } = "Outlook365"; // Proveedor de correo seleccionado
        
        // Estadísticas
        public int UnreadCount { get; set; }
        public int ImportantCount { get; set; }
        public int AttachmentsCount { get; set; }
        public int TodayCount { get; set; }
        public int ThisWeekCount { get; set; }
    }
}