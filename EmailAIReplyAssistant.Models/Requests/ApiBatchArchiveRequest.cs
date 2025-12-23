using System.ComponentModel.DataAnnotations;

namespace EmailAIReplyAssistant.Models.Requests
{
    public class ApiBatchArchiveRequest
    {
        [Required]
        public List<string> EmailIds { get; set; } = new List<string>();
    }
}

