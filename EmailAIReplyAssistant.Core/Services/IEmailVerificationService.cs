namespace EmailAIReplyAssistant.Core.Services
{
    public interface IEmailVerificationService
    {
        Task SendVerificationEmailAsync(string email, string token, string? name);
    }
}

