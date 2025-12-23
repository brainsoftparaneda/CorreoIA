using System.ComponentModel.DataAnnotations;

namespace EmailAIReplyAssistant.Models.Requests
{
    public class ApiSocialLoginRequest
    {
        [Required]
        public string Provider { get; set; } = string.Empty; // "google" o "microsoft"

        [Required]
        public string Token { get; set; } = string.Empty; // Token del proveedor social
    }
}

