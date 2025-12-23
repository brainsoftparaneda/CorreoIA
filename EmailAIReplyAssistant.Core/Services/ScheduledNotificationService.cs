using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace EmailAIReplyAssistant.Core.Services
{
    public class ScheduledNotificationService : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<ScheduledNotificationService> _logger;
        private readonly TimeSpan _checkInterval = TimeSpan.FromMinutes(1);

        public ScheduledNotificationService(
            IServiceProvider serviceProvider,
            ILogger<ScheduledNotificationService> logger)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Scheduled Notification Service started.");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using (var scope = _serviceProvider.CreateScope())
                    {
                        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                        var notificationService = scope.ServiceProvider.GetRequiredService<INotificationService>();

                        await ProcessScheduledNotificationsAsync(dbContext, notificationService);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing scheduled notifications.");
                }

                await Task.Delay(_checkInterval, stoppingToken);
            }

            _logger.LogInformation("Scheduled Notification Service stopped.");
        }

        private async Task ProcessScheduledNotificationsAsync(ApplicationDbContext dbContext, INotificationService notificationService)
        {
            var now = DateTime.UtcNow;
            var scheduledNotifications = await dbContext.ScheduledNotifications
                .Where(sn => sn.IsActive && sn.ScheduledFor <= now)
                .ToListAsync();

            foreach (var scheduled in scheduledNotifications)
            {
                try
                {
                    // Crear notificación
                    var request = new EmailAIReplyAssistant.Models.CreateNotificationRequest
                    {
                        UserId = scheduled.UserId,
                        Type = scheduled.Type,
                        Title = scheduled.Title,
                        Message = scheduled.Message,
                        Priority = 0
                    };

                    await notificationService.CreateNotificationAsync(request);

                    // Actualizar o eliminar según el tipo de programación
                    if (scheduled.ScheduleType == "once")
                    {
                        scheduled.IsActive = false;
                    }
                    else
                    {
                        scheduled.LastSentAt = now;
                        scheduled.ScheduledFor = CalculateNextSchedule(scheduled.ScheduledFor, scheduled.ScheduleType);
                    }

                    await dbContext.SaveChangesAsync();

                    _logger.LogInformation("Scheduled notification sent: {NotificationId} for user {UserId}", 
                        scheduled.Id, scheduled.UserId);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error sending scheduled notification {NotificationId}", scheduled.Id);
                }
            }
        }

        private DateTime CalculateNextSchedule(DateTime current, string scheduleType)
        {
            return scheduleType switch
            {
                "daily" => current.AddDays(1),
                "weekly" => current.AddDays(7),
                "monthly" => current.AddMonths(1),
                _ => current.AddDays(1)
            };
        }
    }
}

