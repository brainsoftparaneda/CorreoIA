namespace EmailAIReplyAssistant.Core.Services
{
    public interface ITokenRefreshService
    {
        Task<bool> RefreshExpiredTokensAsync();
        Task<bool> RefreshAccountTokenAsync(int accountId);
    }
}

