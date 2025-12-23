using System.ComponentModel.DataAnnotations;

namespace EmailAIReplyAssistant.Models.Requests
{
    public class ApiAnalyzeEmailRequest
    {
        [Required]
        public string EmailContent { get; set; } = string.Empty;
        
        public string? From { get; set; }
        
        public string? Subject { get; set; }
    }
}

