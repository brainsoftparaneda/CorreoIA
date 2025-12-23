namespace EmailAIReplyAssistant.Models.Requests
{
    public class AddAccountRequest
    {
        public string Provider { get; set; } = string.Empty; // "Outlook365" o "Gmail"
        public string Email { get; set; } = string.Empty;
        public string? DisplayName { get; set; }
    }
}
