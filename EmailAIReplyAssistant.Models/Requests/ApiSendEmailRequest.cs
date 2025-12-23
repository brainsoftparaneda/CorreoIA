using System.ComponentModel.DataAnnotations;

namespace EmailAIReplyAssistant.Models.Requests
{
    public class ApiSendEmailRequest
    {
        [Required]
        [EmailAddress]
        public string To { get; set; } = string.Empty;

        public string? Cc { get; set; }
        public string? Bcc { get; set; }

        [Required]
        public string Subject { get; set; } = string.Empty;

        [Required]
        public string Body { get; set; } = string.Empty;

        public List<ApiAttachmentRequest>? Attachments { get; set; }
    }

    public class ApiAttachmentRequest
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public long Size { get; set; }
        public string Url { get; set; } = string.Empty;
    }
}

