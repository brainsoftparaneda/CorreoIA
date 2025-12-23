using System.ComponentModel.DataAnnotations;

namespace EmailAIReplyAssistant.Models.Requests
{
    public class ApiImproveEmailRequest
    {
        [Required]
        public string EmailText { get; set; } = string.Empty;

        public List<string> Improvements { get; set; } = new();
    }
}

