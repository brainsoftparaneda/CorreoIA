namespace EmailAIReplyAssistant.Models.Requests
{
    public class GenerateReplyRequest
    {
        public string EmailContent { get; set; } = string.Empty;
        public string Tone { get; set; } = "profesional";
        public string From { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string ApiKey { get; set; } = string.Empty;
    }
}