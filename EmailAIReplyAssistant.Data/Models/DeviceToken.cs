namespace EmailAIReplyAssistant.Data.Models
{
    /// <summary>
    /// Token de dispositivo persistente que permite usar la misma API Key en múltiples dispositivos
    /// </summary>
    public class DeviceToken
    {
        public int Id { get; set; }
        public int ApiKeyId { get; set; }
        public string Token { get; set; } = string.Empty; // Token único del dispositivo
        public string DeviceName { get; set; } = string.Empty; // Nombre descriptivo del dispositivo
        public string DeviceInfo { get; set; } = string.Empty; // Información del dispositivo (User-Agent, OS, etc.)
        public string IpAddress { get; set; } = string.Empty; // IP desde donde se registró
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime LastUsedAt { get; set; } = DateTime.UtcNow;
        public DateTime ExpiresAt { get; set; } // Fecha de expiración del token
        public bool IsActive { get; set; } = true; // Si el token está activo o revocado
        public DateTime? RevokedAt { get; set; } // Fecha de revocación si fue revocado

        // Navegación
        public ApiKey ApiKey { get; set; } = null!;
    }
}

