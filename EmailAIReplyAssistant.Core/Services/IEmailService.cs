using System.Collections.Generic;
using System.Threading.Tasks;
using EmailAIReplyAssistant.Models;

namespace EmailAIReplyAssistant.Core.Services
{
    public interface IEmailService
    {
        // Métodos de autenticación
        string GetLoginUrl(string redirectUri, string state = null, string? codeChallenge = null, string codeChallengeMethod = "S256");
        Task<string> ExchangeCodeForTokenAsync(string code, string redirectUri, string? codeVerifier = null);
        Task<string> GetUserEmailFromTokenAsync(string accessToken);
        bool IsUserAuthenticated();
        string GetAccessTokenFromSession();
        void SaveTokenToSession(string accessToken, int expiresInSeconds = 3600);
        void Logout();
        
        // Métodos de operaciones de correo
        Task<List<EmailMessage>> GetInboxEmailsAsync(int top = 50);
        Task<EmailMessage> GetEmailByIdAsync(string id);
        Task<bool> SendReplyAsync(EmailReply reply);
        Task<List<EmailMessage>> SearchEmailsAsync(string query);
        Task<bool> DeleteEmailAsync(string emailId);
        Task<bool> ArchiveEmailAsync(string emailId);
        
        // Método para obtener imágenes embebidas
        Task<byte[]?> GetEmbeddedImageAsync(string emailId, string contentId);
        
        // Métodos para obtener adjuntos
        Task<List<EmailAttachment>> GetAttachmentsAsync(string emailId);
        Task<byte[]?> GetAttachmentAsync(string emailId, string attachmentId);
    }
}