using System.ComponentModel.DataAnnotations;

namespace EmailAIReplyAssistant.Models.Requests
{
    public class ConnectEmailRequest
    {
        [Required(ErrorMessage = "El proveedor es requerido")]
        public string Provider { get; set; } = string.Empty; // "Gmail", "Outlook365", "IMAP"
        
        public string? Email { get; set; }
        
        public string? Password { get; set; }
        
        public string? Server { get; set; }
        
        public int? Port { get; set; }
    }
}

