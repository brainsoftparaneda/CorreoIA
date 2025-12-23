using System.ComponentModel.DataAnnotations;

namespace EmailAIReplyAssistant.Models.Requests
{
    public class MobileConnectAccountRequest
    {
        public string? ApiKey { get; set; }
        
        [Required]
        public string Provider { get; set; } = string.Empty; // "gmail" o "outlook365"
        
        public string? RedirectUri { get; set; } // URI de callback para la app móvil (ej: "emailai://oauth/callback")
    }
}

