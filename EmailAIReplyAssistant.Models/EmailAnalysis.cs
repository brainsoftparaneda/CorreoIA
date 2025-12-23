namespace EmailAIReplyAssistant.Models
{
    public class EmailAnalysis
    {
        public string Summary { get; set; } = string.Empty;
        public string Tone { get; set; } = string.Empty;
        public string Intent { get; set; } = string.Empty;
        public string Urgency { get; set; } = string.Empty;
        public string RequiredAction { get; set; } = string.Empty;
        public List<string> KeyPoints { get; set; } = new List<string>();
        public string SuggestedResponseType { get; set; } = string.Empty;
        public string EstimatedResponseTime { get; set; } = string.Empty;
        public string Sentiment { get; set; } = string.Empty;
        public string RawResponse { get; set; } = string.Empty;
    }
}