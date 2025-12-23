using System.Text.Json;

namespace EmailAIReplyAssistant.Data.Models
{
    /// <summary>
    /// Sesión de usuario que vincula una API Key con un dispositivo específico
    /// </summary>
    public class UserSession
    {
        public int Id { get; set; }
        public string UserKey { get; set; } = string.Empty; // API Key del usuario
        public string DeviceToken { get; set; } = string.Empty; // Token único del dispositivo
        public string? DeviceFingerprint { get; set; } // Huella digital del dispositivo
        public string? BrowserInfo { get; set; } // Información del navegador en JSON
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime LastUsed { get; set; } = DateTime.UtcNow;
        public DateTime ExpiresAt { get; set; } // Fecha de expiración de la sesión
        public bool IsActive { get; set; } = true; // Si la sesión está activa

        // Navegación
        public ApiKey? ApiKey { get; set; }
        public int? ApiKeyId { get; set; }
    }
}

