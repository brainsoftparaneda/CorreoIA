using EmailAIReplyAssistant.Models;

namespace EmailAIReplyAssistant.Core.Services
{
    public interface IDeviceTokenService
    {
        /// <summary>
        /// Genera un nuevo token de dispositivo para una API Key
        /// </summary>
        Task<DeviceTokenModel> GenerateDeviceTokenAsync(int apiKeyId, string deviceName, string deviceInfo, string ipAddress);

        /// <summary>
        /// Valida un token de dispositivo y retorna la API Key asociada
        /// </summary>
        Task<string?> ValidateDeviceTokenAsync(string token);

        /// <summary>
        /// Obtiene todos los tokens de dispositivo para una API Key
        /// </summary>
        Task<List<DeviceTokenModel>> GetDeviceTokensAsync(int apiKeyId);

        /// <summary>
        /// Revoca un token de dispositivo específico
        /// </summary>
        Task<bool> RevokeDeviceTokenAsync(int tokenId);

        /// <summary>
        /// Revoca todos los tokens de dispositivo para una API Key
        /// </summary>
        Task<bool> RevokeAllDeviceTokensAsync(int apiKeyId);

        /// <summary>
        /// Renueva un token de dispositivo válido (extiende su expiración)
        /// </summary>
        Task<bool> RenewDeviceTokenAsync(string token);

        /// <summary>
        /// Limpia tokens expirados o revocados antiguos
        /// </summary>
        Task<int> CleanupExpiredTokensAsync();

        /// <summary>
        /// Verifica si se ha alcanzado el límite de dispositivos para una API Key
        /// </summary>
        Task<bool> HasReachedDeviceLimitAsync(int apiKeyId);

        /// <summary>
        /// Obtiene información de un dispositivo por su token
        /// </summary>
        Task<DeviceTokenModel?> GetDeviceTokenInfoAsync(string token);
    }
}

