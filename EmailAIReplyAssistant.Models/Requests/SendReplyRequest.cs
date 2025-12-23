using System.ComponentModel.DataAnnotations;

namespace EmailAIReplyAssistant.Models.Requests
{
    public class SendReplyRequest
    {
        [Required(ErrorMessage = "El contenido de la respuesta es requerido")]
        public string Content { get; set; } = string.Empty;

        public bool UseAI { get; set; } = false;
        public string? SuggestionId { get; set; }
        public List<string>? CcRecipients { get; set; }
        public List<string>? BccRecipients { get; set; }
    }
}
