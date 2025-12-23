namespace EmailAIReplyAssistant.Models.Requests
{
    /// <summary>
    /// Request para responder correo desde aplicación móvil
    /// </summary>
    public class MobileReplyEmailRequest
    {
        public string EmailId { get; set; } = string.Empty;
        public string ReplyContent { get; set; } = string.Empty;
        public List<string>? Cc { get; set; }
        public List<string>? Bcc { get; set; }
        public string? AccountId { get; set; } // ID de la cuenta de email a usar
        public string? Provider { get; set; } // "Gmail" o "Outlook365"
    }
}
