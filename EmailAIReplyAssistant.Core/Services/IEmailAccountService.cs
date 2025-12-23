using EmailAIReplyAssistant.Models;

namespace EmailAIReplyAssistant.Core.Services
{
    /// <summary>
    /// Interfaz para el servicio de gestión de cuentas de correo
    /// </summary>
    public interface IEmailAccountService
    {
        /// <summary>
        /// Obtiene todas las cuentas configuradas para el usuario actual
        /// </summary>
        Task<List<EmailAccount>> GetAccountsAsync();

        /// <summary>
        /// Obtiene una cuenta específica por ID
        /// </summary>
        Task<EmailAccount?> GetAccountAsync(string accountId);

        /// <summary>
        /// Obtiene la cuenta activa actual
        /// </summary>
        Task<EmailAccount?> GetActiveAccountAsync();

        /// <summary>
        /// Agrega una nueva cuenta
        /// </summary>
        Task<EmailAccount> AddAccountAsync(EmailAccount account);

        /// <summary>
        /// Actualiza una cuenta existente
        /// </summary>
        Task<bool> UpdateAccountAsync(EmailAccount account);

        /// <summary>
        /// Elimina una cuenta
        /// </summary>
        Task<bool> DeleteAccountAsync(string accountId);

        /// <summary>
        /// Establece una cuenta como activa
        /// </summary>
        Task<bool> SetActiveAccountAsync(string accountId);

        /// <summary>
        /// Obtiene todas las cuentas de un proveedor específico
        /// </summary>
        Task<List<EmailAccount>> GetAccountsByProviderAsync(string provider);
    }
}
