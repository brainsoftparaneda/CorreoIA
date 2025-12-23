namespace EmailAIReplyAssistant.Models
{
    public class EmailMessage
    {
        public string Id { get; set; }
        public string Subject { get; set; }
        public string From { get; set; }
        public string To { get; set; }
        public string Body { get; set; }
        public DateTime ReceivedDateTime { get; set; }
        public bool HasAttachments { get; set; }
        public string Importance { get; set; }
        public bool IsRead { get; set; } = false;

        public EmailMessage()
        {
            Id = string.Empty;
            Subject = string.Empty;
            From = string.Empty;
            To = string.Empty;
            Body = string.Empty;
            Importance = string.Empty;
            IsRead = false;
        }
    }

    public class EmailReply
    {
        public string OriginalEmailId { get; set; }
        public string ReplyContent { get; set; }
        public List<string> CcRecipients { get; set; }
        public List<string> BccRecipients { get; set; }

        public EmailReply()
        {
            OriginalEmailId = string.Empty;
            ReplyContent = string.Empty;
            CcRecipients = new List<string>();
            BccRecipients = new List<string>();
        }
    }

    
}   