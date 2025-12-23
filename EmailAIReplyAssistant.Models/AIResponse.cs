namespace EmailAIReplyAssistant.Models
{
    public class AIResponse
    {
        public string Id { get; set; } = string.Empty;
        public DateTime GeneratedAt { get; set; }
        public string Analysis { get; set; } = string.Empty;
        public string Keywords { get; set; } = string.Empty;
        public string Urgency { get; set; } = string.Empty;
        public string RequiredAction { get; set; } = string.Empty;
        public List<string> SuggestedReplies { get; set; } = new List<string>();
        public string RawResponse { get; set; } = string.Empty;
    }
}