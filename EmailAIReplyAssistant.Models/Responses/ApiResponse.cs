namespace EmailAIReplyAssistant.Models.Responses
{
    public class ApiResponse<T>
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public T Data { get; set; }
        public DateTime Timestamp { get; set; }
        public string RequestId { get; set; }

        public ApiResponse()
        {
            Message = string.Empty;
            Timestamp = DateTime.UtcNow;
            RequestId = Guid.NewGuid().ToString();
        }
    }

    // Renombrar la clase para evitar conflicto
    public class SimpleResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public DateTime Timestamp { get; set; }
        public string RequestId { get; set; }

        public SimpleResponse()
        {
            Message = string.Empty;
            Timestamp = DateTime.UtcNow;
            RequestId = Guid.NewGuid().ToString();
        }
    }
}