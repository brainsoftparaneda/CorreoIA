using System.ComponentModel.DataAnnotations;

namespace EmailAIReplyAssistant.Models.Requests
{
    public class BatchEmailActionRequest
    {
        [Required(ErrorMessage = "La acción es requerida")]
        public string Action { get; set; } = string.Empty; // "archive", "mark_read", "mark_unread", "delete", "add_label", "remove_label"

        [Required(ErrorMessage = "Los IDs de emails son requeridos")]
        public List<string> EmailIds { get; set; } = new List<string>();

        public string? Label { get; set; } // Para acciones de etiquetar
        public string? Folder { get; set; } // Para acciones de mover
    }
}

