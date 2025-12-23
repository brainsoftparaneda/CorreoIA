using System.ComponentModel.DataAnnotations;

namespace EmailAIReplyAssistant.Models.Requests
{
    public class TrainingOptionRequest
    {
        [Required(ErrorMessage = "El modo de entrenamiento es requerido")]
        public string Mode { get; set; } = string.Empty; // "automatic" o "manual"
    }
}

