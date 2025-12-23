using EmailAIReplyAssistant.Models;

namespace EmailAIReplyAssistant.Core.Services
{
    public interface IAnalyticsService
    {
        Task<AnalyticsDashboardModel> GetDashboardDataAsync(int userId, AnalyticsFilter filter);
        Task<TimeSeriesData> GetTimeSeriesDataAsync(int userId, string metricName, AnalyticsFilter filter);
        Task<DistributionData> GetDistributionDataAsync(int userId, string metricName, AnalyticsFilter filter);
        Task<List<TrendData>> GetTrendsAsync(int userId, AnalyticsFilter filter);
        Task<List<ComparisonResult>> ComparePeriodsAsync(int userId, ComparisonRequest request);
        Task<byte[]> ExportDataAsync(int userId, ExportRequest request);
        Task TrackEventAsync(int userId, string eventType, string category, Dictionary<string, object>? metadata = null);
        Task<List<EmailAIReplyAssistant.Models.AnalyticsAlert>> GetAlertsAsync(int userId);
        Task<EmailAIReplyAssistant.Models.AnalyticsAlert> CreateAlertAsync(int userId, EmailAIReplyAssistant.Models.AnalyticsAlert alert);
        Task<bool> UpdateAlertAsync(int userId, int alertId, EmailAIReplyAssistant.Models.AnalyticsAlert alert);
        Task<bool> DeleteAlertAsync(int userId, int alertId);
        Task CheckAlertsAsync(int userId);
    }
}

