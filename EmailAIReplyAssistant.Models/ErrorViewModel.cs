namespace EmailAIReplyAssistant.Models
{
    public class ErrorViewModel
    {
        public string RequestId { get; set; }

        public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);

        public string Message { get; set; }

        public ErrorViewModel()
        {
            RequestId = string.Empty;
            Message = string.Empty;
        }
    }
}