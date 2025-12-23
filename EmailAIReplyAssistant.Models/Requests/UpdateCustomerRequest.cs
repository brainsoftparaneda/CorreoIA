namespace EmailAIReplyAssistant.Models.Requests
{
    public class UpdateCustomerRequest
    {
        public string? Name { get; set; }
        public string? Company { get; set; }
        public string? Phone { get; set; }
        public bool IsActive { get; set; }
    }
}
