using System.ComponentModel.DataAnnotations;

namespace EmailAIReplyAssistant.Models.Requests
{
    public class SuggestRepliesRequest
    {
        public string ApiKey { get; set; } = string.Empty;

        [Required]
        public string EmailContent { get; set; } = string.Empty;

        public string EmailId { get; set; } = string.Empty;

        public string From { get; set; } = string.Empty;
        
        public string Subject { get; set; } = string.Empty;

        public int NumberOfSuggestions { get; set; } = 3;

        public SuggestRepliesRequest()
        {
            ApiKey = string.Empty;
            EmailContent = string.Empty;
            EmailId = string.Empty;
            From = string.Empty;
            Subject = string.Empty;
        }
    }
}