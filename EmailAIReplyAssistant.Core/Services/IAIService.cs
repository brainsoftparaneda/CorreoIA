using EmailAIReplyAssistant.Models;

namespace EmailAIReplyAssistant.Core.Services
{
    public interface IAIService
    {
        Task<AIResponse> GenerateSuggestedRepliesAsync(string emailContent, string from = "", string subject = "");
        Task<string> GenerateReplyAsync(string emailContent, string tone = "profesional", string from = "", string subject = "");
        Task<EmailAnalysis> AnalyzeEmailAsync(string emailContent, string from = "", string subject = "");
        Task<string> ImproveEmailTextAsync(string text, string improvementType = "grammar");
        Task<string> AnalyzeEmailIntentAsync(string emailContent);
        Task<string> ChatAsync(string message, List<ChatMessage> conversationHistory = null);
        Task<string> GenerateRequirementAsync(string emailContent, string from = "", string subject = "");
    }
}