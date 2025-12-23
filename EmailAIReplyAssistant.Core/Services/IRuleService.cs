using EmailAIReplyAssistant.Models;
using EmailAIReplyAssistant.Models.Requests;

namespace EmailAIReplyAssistant.Core.Services
{
    public interface IRuleService
    {
        Task<List<AutomationRuleModel>> GetRulesAsync(int userId);
        Task<AutomationRuleModel?> GetRuleAsync(int userId, string ruleId);
        Task<AutomationRuleModel> CreateRuleAsync(int userId, CreateRuleRequest request);
        Task<AutomationRuleModel> UpdateRuleAsync(int userId, UpdateRuleRequest request);
        Task<bool> DeleteRuleAsync(int userId, string ruleId);
        Task<bool> ToggleRuleAsync(int userId, string ruleId, bool isActive);
        Task<RuleValidationResult> ValidateRuleAsync(AutomationRuleModel rule);
        Task<RuleExecutionResult> ExecuteRuleAsync(int userId, string ruleId, EmailMessage email);
        Task<List<RuleExecutionResult>> GetRuleExecutionHistoryAsync(int userId, string ruleId, int limit = 50);
        Task<string> ExportRuleAsync(int userId, string ruleId);
        Task<AutomationRuleModel> ImportRuleAsync(int userId, string ruleJson);
    }
}

