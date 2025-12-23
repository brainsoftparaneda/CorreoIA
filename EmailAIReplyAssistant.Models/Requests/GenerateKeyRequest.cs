using System.ComponentModel.DataAnnotations;

namespace EmailAIReplyAssistant.Models.Requests
{
    public class GenerateKeyRequest
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; }

        [Required]
        public string FullName { get; set; }

        public string Company { get; set; }
        public string Plan { get; set; } = "trial";
        public int DurationMonths { get; set; } = 1;
        public bool AgreeToTerms { get; set; }

        public GenerateKeyRequest()
        {
            Email = string.Empty;
            FullName = string.Empty;
            Company = string.Empty;
        }
    }
}