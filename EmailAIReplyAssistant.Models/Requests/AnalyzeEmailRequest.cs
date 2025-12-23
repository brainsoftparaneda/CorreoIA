namespace EmailAIReplyAssistant.Models.Requests
{
    public class AnalyzeEmailRequest
    {
        public string EmailContent { get; set; } = string.Empty;
        public string From { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string ApiKey { get; set; } = string.Empty;
    }
}