using EmailAIReplyAssistant.Models;

namespace EmailAIReplyAssistant.Core.Services
{
    public interface INotificationService
    {
        Task<NotificationModel> CreateNotificationAsync(CreateNotificationRequest request);
        Task<List<NotificationModel>> GetUserNotificationsAsync(int userId, bool? unreadOnly = null, int limit = 50);
        Task<NotificationStats> GetNotificationStatsAsync(int userId);
        Task<bool> MarkAsReadAsync(int userId, string notificationId);
        Task<bool> MarkAllAsReadAsync(int userId);
        Task<bool> DeleteNotificationAsync(int userId, string notificationId);
        Task<bool> DeleteAllNotificationsAsync(int userId);
        Task<List<NotificationPreferenceModel>> GetPreferencesAsync(int userId);
        Task<bool> UpdatePreferenceAsync(int userId, UpdateNotificationPreferenceRequest request);
        Task SendEmailNotificationAsync(int userId, string title, string message);
        Task NotifyUserAsync(int userId, string type, string title, string message, string? actionUrl = null, int priority = 0);
    }
}

