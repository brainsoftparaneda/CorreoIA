namespace EmailAIReplyAssistant.Models.Responses
{
    /// <summary>
    /// Respuesta estándar para API móvil
    /// </summary>
    public class MobileApiResponse<T>
    {
        public bool Success { get; set; }
        public string? Message { get; set; }
        public T? Data { get; set; }
        public object? Error { get; set; }
        public int? StatusCode { get; set; }
    }

    /// <summary>
    /// Respuesta paginada para listas
    /// </summary>
    public class MobilePagedResponse<T>
    {
        public List<T> Items { get; set; } = new();
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalCount { get; set; }
        public int TotalPages { get; set; }
        public bool HasNext { get; set; }
        public bool HasPrevious { get; set; }
    }
}
