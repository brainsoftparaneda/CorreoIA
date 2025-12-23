using EmailAIReplyAssistant.Models;

namespace EmailAIReplyAssistant.Core.Services
{
    public interface IDashboardService
    {
        Task<DashboardMetrics> GetMetricsAsync(int userId, string period = "week");
        Task<List<DailyMetric>> GetDailyMetricsAsync(int userId, int days = 30);
        Task<List<EmailTypeDistribution>> GetEmailTypeDistributionAsync(int userId, string period = "month");
        Task<List<ReplyToneDistribution>> GetReplyToneDistributionAsync(int userId, string period = "month");
    }
}

