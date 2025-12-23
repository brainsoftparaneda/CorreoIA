using System.ComponentModel.DataAnnotations;

namespace EmailAIReplyAssistant.Models.Requests
{
    public class ApiSuggestionsRequest
    {
        [Required]
        public string EmailText { get; set; } = string.Empty;
    }
}

