using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.SignalR;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;
using EmailAIReplyAssistant.Models;
using System.Text.Json;

namespace EmailAIReplyAssistant.Core.Services
{
    public class NotificationService : INotificationService
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<NotificationService> _logger;
        private readonly IHubContext<NotificationHub> _hubContext;

        public NotificationService(
            ApplicationDbContext dbContext,
            ILogger<NotificationService> logger,
            IHubContext<NotificationHub> hubContext)
        {
            _dbContext = dbContext;
            _logger = logger;
            _hubContext = hubContext;
        }

        public async Task<NotificationModel> CreateNotificationAsync(CreateNotificationRequest request)
        {
            try
            {
                // Verificar preferencias del usuario
                var preference = await GetPreferenceForTypeAsync(request.UserId, request.Type);
                if (preference != null && !preference.InAppEnabled)
                {
                    // Si las notificaciones in-app están deshabilitadas, solo enviar por email si está habilitado
                    if (preference.EmailEnabled)
                    {
                        await SendEmailNotificationAsync(request.UserId, request.Title, request.Message);
                    }
                    return new NotificationModel(); // Retornar modelo vacío ya que no se crea notificación in-app
                }

                var notification = new Notification
                {
                    UserId = request.UserId,
                    Type = request.Type,
                    Title = request.Title,
                    Message = request.Message,
                    ActionUrl = request.ActionUrl,
                    ActionText = request.ActionText,
                    Priority = request.Priority,
                    Icon = request.Icon ?? GetDefaultIcon(request.Type),
                    ExpiresAt = request.ExpiresAt,
                    CreatedAt = DateTime.UtcNow
                };

                _dbContext.Notifications.Add(notification);
                await _dbContext.SaveChangesAsync();

                // Enviar notificación en tiempo real via SignalR
                await _hubContext.Clients.User(request.UserId.ToString())
                    .SendAsync("ReceiveNotification", MapToNotificationModel(notification));

                // Enviar por email si está habilitado
                if (preference?.EmailEnabled == true)
                {
                    await SendEmailNotificationAsync(request.UserId, request.Title, request.Message);
                }

                _logger.LogInformation("Notificación creada: {NotificationId} para usuario {UserId}", notification.Id, request.UserId);

                return MapToNotificationModel(notification);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creando notificación");
                throw;
            }
        }

        public async Task<List<NotificationModel>> GetUserNotificationsAsync(int userId, bool? unreadOnly = null, int limit = 50)
        {
            try
            {
                var query = _dbContext.Notifications
                    .Where(n => n.UserId == userId);

                if (unreadOnly == true)
                {
                    query = query.Where(n => !n.IsRead);
                }

                // Filtrar notificaciones expiradas
                query = query.Where(n => !n.ExpiresAt.HasValue || n.ExpiresAt.Value > DateTime.UtcNow);

                var notifications = await query
                    .OrderByDescending(n => n.Priority)
                    .ThenByDescending(n => n.CreatedAt)
                    .Take(limit)
                    .ToListAsync();

                return notifications.Select(n => MapToNotificationModel(n)).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo notificaciones para usuario {UserId}", userId);
                return new List<NotificationModel>();
            }
        }

        public async Task<NotificationStats> GetNotificationStatsAsync(int userId)
        {
            try
            {
                var notifications = await _dbContext.Notifications
                    .Where(n => n.UserId == userId && (!n.ExpiresAt.HasValue || n.ExpiresAt.Value > DateTime.UtcNow))
                    .ToListAsync();

                return new NotificationStats
                {
                    Total = notifications.Count,
                    Unread = notifications.Count(n => !n.IsRead),
                    HighPriority = notifications.Count(n => n.Priority >= 1),
                    LastNotificationAt = notifications.OrderByDescending(n => n.CreatedAt).FirstOrDefault()?.CreatedAt
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo estadísticas de notificaciones");
                return new NotificationStats();
            }
        }

        public async Task<bool> MarkAsReadAsync(int userId, string notificationId)
        {
            try
            {
                if (!int.TryParse(notificationId, out var id))
                {
                    return false;
                }

                var notification = await _dbContext.Notifications
                    .FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId);

                if (notification == null)
                {
                    return false;
                }

                notification.IsRead = true;
                notification.ReadAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();

                // Notificar actualización via SignalR
                await _hubContext.Clients.User(userId.ToString())
                    .SendAsync("NotificationRead", notificationId);

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error marcando notificación como leída");
                return false;
            }
        }

        public async Task<bool> MarkAllAsReadAsync(int userId)
        {
            try
            {
                var notifications = await _dbContext.Notifications
                    .Where(n => n.UserId == userId && !n.IsRead)
                    .ToListAsync();

                foreach (var notification in notifications)
                {
                    notification.IsRead = true;
                    notification.ReadAt = DateTime.UtcNow;
                }

                await _dbContext.SaveChangesAsync();

                // Notificar actualización via SignalR
                await _hubContext.Clients.User(userId.ToString())
                    .SendAsync("AllNotificationsRead");

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error marcando todas las notificaciones como leídas");
                return false;
            }
        }

        public async Task<bool> DeleteNotificationAsync(int userId, string notificationId)
        {
            try
            {
                if (!int.TryParse(notificationId, out var id))
                {
                    return false;
                }

                var notification = await _dbContext.Notifications
                    .FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId);

                if (notification == null)
                {
                    return false;
                }

                _dbContext.Notifications.Remove(notification);
                await _dbContext.SaveChangesAsync();

                // Notificar eliminación via SignalR
                await _hubContext.Clients.User(userId.ToString())
                    .SendAsync("NotificationDeleted", notificationId);

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando notificación");
                return false;
            }
        }

        public async Task<bool> DeleteAllNotificationsAsync(int userId)
        {
            try
            {
                var notifications = await _dbContext.Notifications
                    .Where(n => n.UserId == userId)
                    .ToListAsync();

                _dbContext.Notifications.RemoveRange(notifications);
                await _dbContext.SaveChangesAsync();

                // Notificar eliminación via SignalR
                await _hubContext.Clients.User(userId.ToString())
                    .SendAsync("AllNotificationsDeleted");

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando todas las notificaciones");
                return false;
            }
        }

        public async Task<List<NotificationPreferenceModel>> GetPreferencesAsync(int userId)
        {
            try
            {
                var preferences = await _dbContext.NotificationPreferences
                    .Where(p => p.UserId == userId)
                    .ToListAsync();

                if (!preferences.Any())
                {
                    // Crear preferencias por defecto
                    return await CreateDefaultPreferencesAsync(userId);
                }

                return preferences.Select(p => MapToPreferenceModel(p)).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo preferencias de notificaciones");
                return new List<NotificationPreferenceModel>();
            }
        }

        public async Task<bool> UpdatePreferenceAsync(int userId, UpdateNotificationPreferenceRequest request)
        {
            try
            {
                var preference = await _dbContext.NotificationPreferences
                    .FirstOrDefaultAsync(p => p.UserId == userId && p.NotificationType == request.NotificationType);

                if (preference == null)
                {
                    preference = new NotificationPreference
                    {
                        UserId = userId,
                        NotificationType = request.NotificationType,
                        CreatedAt = DateTime.UtcNow
                    };
                    _dbContext.NotificationPreferences.Add(preference);
                }

                preference.InAppEnabled = request.InAppEnabled;
                preference.EmailEnabled = request.EmailEnabled;
                preference.PushEnabled = request.PushEnabled;
                preference.EmailFrequency = request.EmailFrequency;
                preference.UpdatedAt = DateTime.UtcNow;

                await _dbContext.SaveChangesAsync();
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando preferencia de notificación");
                return false;
            }
        }

        public async Task SendEmailNotificationAsync(int userId, string title, string message)
        {
            try
            {
                var user = await _dbContext.Users.FindAsync(userId);
                if (user == null || string.IsNullOrEmpty(user.Email))
                {
                    return;
                }

                // Usar el servicio de email para enviar notificación
                // Por ahora solo logueamos, en producción usar SendGrid, Mailgun, etc.
                _logger.LogInformation("Enviando notificación por email a {Email}: {Title}", user.Email, title);
                
                // TODO: Implementar envío real de email
                await Task.CompletedTask;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error enviando notificación por email");
            }
        }

        public async Task NotifyUserAsync(int userId, string type, string title, string message, string? actionUrl = null, int priority = 0)
        {
            try
            {
                var request = new CreateNotificationRequest
                {
                    UserId = userId,
                    Type = type,
                    Title = title,
                    Message = message,
                    ActionUrl = actionUrl,
                    Priority = priority
                };

                await CreateNotificationAsync(request);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error notificando usuario {UserId}", userId);
            }
        }

        private async Task<NotificationPreferenceModel?> GetPreferenceForTypeAsync(int userId, string notificationType)
        {
            // Determinar el tipo de notificación basado en el tipo
            var preferenceType = notificationType switch
            {
                "email_received" => "email_received",
                "rule_executed" => "rule_executed",
                "model_trained" => "model_trained",
                "subscription" => "subscription",
                _ => "general"
            };

            var preference = await _dbContext.NotificationPreferences
                .FirstOrDefaultAsync(p => p.UserId == userId && p.NotificationType == preferenceType);

            return preference != null ? MapToPreferenceModel(preference) : null;
        }

        private async Task<List<NotificationPreferenceModel>> CreateDefaultPreferencesAsync(int userId)
        {
            var defaultTypes = new[]
            {
                "email_received",
                "rule_executed",
                "model_trained",
                "subscription",
                "system",
                "general"
            };

            var preferences = new List<NotificationPreference>();

            foreach (var type in defaultTypes)
            {
                preferences.Add(new NotificationPreference
                {
                    UserId = userId,
                    NotificationType = type,
                    InAppEnabled = true,
                    EmailEnabled = type == "subscription" || type == "system", // Solo email para importantes
                    PushEnabled = false,
                    EmailFrequency = "immediate",
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                });
            }

            _dbContext.NotificationPreferences.AddRange(preferences);
            await _dbContext.SaveChangesAsync();

            return preferences.Select(p => MapToPreferenceModel(p)).ToList();
        }

        private string GetDefaultIcon(string type)
        {
            return type switch
            {
                "success" => "fa-check-circle",
                "error" => "fa-exclamation-circle",
                "warning" => "fa-exclamation-triangle",
                "info" => "fa-info-circle",
                "email" => "fa-envelope",
                "system" => "fa-cog",
                _ => "fa-bell"
            };
        }

        private NotificationModel MapToNotificationModel(Notification notification)
        {
            return new NotificationModel
            {
                Id = notification.Id.ToString(),
                Type = notification.Type,
                Title = notification.Title,
                Message = notification.Message,
                ActionUrl = notification.ActionUrl,
                ActionText = notification.ActionText,
                IsRead = notification.IsRead,
                CreatedAt = notification.CreatedAt,
                ReadAt = notification.ReadAt,
                ExpiresAt = notification.ExpiresAt,
                Priority = notification.Priority,
                Icon = notification.Icon
            };
        }

        private NotificationPreferenceModel MapToPreferenceModel(NotificationPreference preference)
        {
            return new NotificationPreferenceModel
            {
                Id = preference.Id.ToString(),
                NotificationType = preference.NotificationType,
                InAppEnabled = preference.InAppEnabled,
                EmailEnabled = preference.EmailEnabled,
                PushEnabled = preference.PushEnabled,
                EmailFrequency = preference.EmailFrequency
            };
        }
    }

    // SignalR Hub para notificaciones en tiempo real
    public class NotificationHub : Hub
    {
        private readonly ILogger<NotificationHub> _logger;

        public NotificationHub(ILogger<NotificationHub> logger)
        {
            _logger = logger;
        }

        public override async Task OnConnectedAsync()
        {
            try
            {
                _logger.LogInformation("Cliente conectado al NotificationHub: {ConnectionId}", Context.ConnectionId);
                await base.OnConnectedAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en OnConnectedAsync para ConnectionId {ConnectionId}", Context.ConnectionId);
                await base.OnConnectedAsync();
            }
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            if (exception != null)
            {
                _logger.LogWarning(exception, "Cliente desconectado del NotificationHub con error: {ConnectionId}", Context.ConnectionId);
            }
            else
            {
                _logger.LogInformation("Cliente desconectado del NotificationHub: {ConnectionId}", Context.ConnectionId);
            }
            await base.OnDisconnectedAsync(exception);
        }

        public async Task JoinUserGroup(string userId)
        {
            try
            {
                if (string.IsNullOrEmpty(userId))
                {
                    _logger.LogWarning("Intento de unirse a grupo sin userId: {ConnectionId}", Context.ConnectionId);
                    return;
                }

                await Groups.AddToGroupAsync(Context.ConnectionId, $"user_{userId}");
                _logger.LogInformation("Usuario {UserId} unido al grupo en NotificationHub: {ConnectionId}", userId, Context.ConnectionId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error uniendo usuario {UserId} al grupo: {ConnectionId}", userId, Context.ConnectionId);
            }
        }
    }
}

