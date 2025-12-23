using EmailAIReplyAssistant.Models;

namespace EmailAIReplyAssistant.Core.Services
{
    public interface IUserSessionService
    {
        /// <summary>
        /// Crea o reutiliza una sesión para una API Key y dispositivo
        /// </summary>
        Task<UserSessionModel> CreateOrReuseSessionAsync(string userKey, string deviceToken, string? deviceFingerprint, string? browserInfo, int expirationDays = 30);

        /// <summary>
        /// Valida un device token y retorna la API Key asociada
        /// </summary>
        Task<string?> ValidateDeviceTokenAsync(string deviceToken);

        /// <summary>
        /// Obtiene la sesión activa para un device token
        /// </summary>
        Task<UserSessionModel?> GetSessionByDeviceTokenAsync(string deviceToken);

        /// <summary>
        /// Actualiza la última vez que se usó la sesión
        /// </summary>
        Task UpdateLastUsedAsync(string deviceToken);

        /// <summary>
        /// Revoca una sesión
        /// </summary>
        Task<bool> RevokeSessionAsync(string deviceToken);

        /// <summary>
        /// Limpia sesiones expiradas
        /// </summary>
        Task<int> CleanupExpiredSessionsAsync();
    }
}

