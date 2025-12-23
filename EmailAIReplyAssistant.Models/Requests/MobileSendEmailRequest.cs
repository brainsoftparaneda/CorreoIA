namespace EmailAIReplyAssistant.Models.Requests
{
    /// <summary>
    /// Request para enviar correo desde aplicación móvil
    /// </summary>
    public class MobileSendEmailRequest
    {
        public string To { get; set; } = string.Empty;
        public string? Subject { get; set; }
        public string Body { get; set; } = string.Empty;
        public List<string>? Cc { get; set; }
        public List<string>? Bcc { get; set; }
        public string? AccountId { get; set; } // ID de la cuenta de email a usar
        public string? Provider { get; set; } // "Gmail" o "Outlook365"
    }
}
