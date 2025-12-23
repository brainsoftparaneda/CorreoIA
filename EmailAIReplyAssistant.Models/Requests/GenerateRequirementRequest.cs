namespace EmailAIReplyAssistant.Models.Requests
{
    public class GenerateRequirementRequest
    {
        public string EmailContent { get; set; } = string.Empty;
        public string From { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string EmailId { get; set; } = string.Empty;
    }
}

