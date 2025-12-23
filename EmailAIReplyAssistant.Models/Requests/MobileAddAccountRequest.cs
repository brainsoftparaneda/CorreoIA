namespace EmailAIReplyAssistant.Models.Requests
{
    /// <summary>
    /// Request para agregar una cuenta de correo desde el callback móvil
    /// </summary>
    public class MobileAddAccountRequest
    {
        public string ApiKey { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Provider { get; set; } = string.Empty; // "Gmail" o "Outlook365"
        public string ProviderName { get; set; } = string.Empty;
        public string AccessToken { get; set; } = string.Empty;
        public string? RefreshToken { get; set; }
        public DateTime? TokenExpiresAt { get; set; }
        public string? DisplayName { get; set; }
        public string? Icon { get; set; }
        public string? Color { get; set; }
    }
}
