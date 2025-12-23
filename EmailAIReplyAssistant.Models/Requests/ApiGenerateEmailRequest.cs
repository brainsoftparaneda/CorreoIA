using System.ComponentModel.DataAnnotations;

namespace EmailAIReplyAssistant.Models.Requests
{
    public class ApiGenerateEmailRequest
    {
        [Required]
        public string Prompt { get; set; } = string.Empty;

        public ApiEmailContext? Context { get; set; }

        public string Type { get; set; } = "complete"; // "complete" o "improve"
    }

    public class ApiEmailContext
    {
        public string? To { get; set; }
        public string? Subject { get; set; }
        public string? CurrentBody { get; set; }
        public string? UserStyle { get; set; } = "professional";
    }
}

