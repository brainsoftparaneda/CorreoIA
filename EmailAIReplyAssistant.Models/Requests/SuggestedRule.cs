namespace EmailAIReplyAssistant.Models.Requests
{
    public class SuggestedRule
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsEnabled { get; set; }
        public string? RuleId { get; set; } // ID único para identificar la regla
    }
}

