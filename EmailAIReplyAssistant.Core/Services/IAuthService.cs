using EmailAIReplyAssistant.Models.Requests;

namespace EmailAIReplyAssistant.Core.Services
{
    public interface IAuthService
    {
        Task<(bool Success, string? ErrorMessage, int? UserId)> RegisterAsync(RegisterRequest request);
        Task<(bool Success, string? ErrorMessage, int? UserId)> LoginAsync(LoginRequest request);
        Task<bool> VerifyEmailAsync(string token);
        Task<bool> ResendVerificationEmailAsync(string email);
        Task<bool> IsEmailVerifiedAsync(int userId);
        Task<bool> ForgotPasswordAsync(string email);
        Task<(bool Success, string? ErrorMessage)> ResetPasswordAsync(string token, string newPassword);
    }
}

