namespace EmailAIReplyAssistant.Models
{
    public class EmailAttachment
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public long Size { get; set; }
        public bool IsInline { get; set; }
        public string? ContentId { get; set; }
    }
}

