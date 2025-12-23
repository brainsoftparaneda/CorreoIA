using System.ComponentModel.DataAnnotations;

namespace EmailAIReplyAssistant.Models.Requests
{
    public class ApiBatchDeleteRequest
    {
        [Required]
        public List<string> EmailIds { get; set; } = new List<string>();
    }
}

