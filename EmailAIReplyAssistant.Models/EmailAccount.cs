namespace EmailAIReplyAssistant.Models
{
    /// <summary>
    /// Modelo para representar una cuenta de correo electrónico
    /// </summary>
    public class EmailAccount
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Email { get; set; } = string.Empty;
        public string Provider { get; set; } = string.Empty; // "Outlook365" o "Gmail"
        public string ProviderName { get; set; } = string.Empty; // "Outlook 365" o "Gmail"
        public string AccessToken { get; set; } = string.Empty;
        public string RefreshToken { get; set; } = string.Empty;
        public DateTime? TokenExpiresAt { get; set; }
        public bool IsActive { get; set; } = false;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? LastUsedAt { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public string Icon { get; set; } = string.Empty; // Clase de FontAwesome
        public string Color { get; set; } = string.Empty; // Clase de Tailwind para color
    }
}
