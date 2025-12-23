using Microsoft.AspNetCore.Mvc;
using EmailAIReplyAssistant.Core.Services;
using EmailAIReplyAssistant.Models;
using EmailAIReplyAssistant.Data;
using Microsoft.EntityFrameworkCore;
using EmailAIReplyAssistant.Data.Models;
using Microsoft.Extensions.DependencyInjection;

namespace EmailAIReplyAssistant.Controllers
{
    [Route("api")]
    [ApiController]
    public class DashboardController : ControllerBase
    {
        private readonly IDashboardService _dashboardService;
        private readonly ILogger<DashboardController> _logger;
        private readonly ApplicationDbContext _dbContext;
        private readonly IEmailAccountService _emailAccountService;
        private readonly IAIService _aiService;
        private readonly INotificationService _notificationService;

        public DashboardController(
            IDashboardService dashboardService,
            ILogger<DashboardController> logger,
            ApplicationDbContext dbContext,
            IEmailAccountService emailAccountService,
            IAIService aiService,
            INotificationService notificationService)
        {
            _dashboardService = dashboardService;
            _logger = logger;
            _dbContext = dbContext;
            _emailAccountService = emailAccountService;
            _aiService = aiService;
            _notificationService = notificationService;
        }

        private int? GetUserId()
        {
            var userIdStr = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
            {
                return null;
            }
            return userId;
        }

        [HttpGet("metrics")]
        public async Task<IActionResult> GetMetrics([FromQuery] string period = "week")
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId) || !int.TryParse(userId, out var userIdInt))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var metrics = await _dashboardService.GetMetricsAsync(userIdInt, period);
                return Ok(metrics);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo métricas del dashboard");
                return StatusCode(500, new { error = "Error al obtener métricas" });
            }
        }

        [HttpGet("daily-metrics")]
        public async Task<IActionResult> GetDailyMetrics([FromQuery] int days = 30)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId) || !int.TryParse(userId, out var userIdInt))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var metrics = await _dashboardService.GetDailyMetricsAsync(userIdInt, days);
                return Ok(metrics);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo métricas diarias");
                return StatusCode(500, new { error = "Error al obtener métricas diarias" });
            }
        }

        [HttpGet("email-distribution")]
        public async Task<IActionResult> GetEmailDistribution([FromQuery] string period = "month")
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId) || !int.TryParse(userId, out var userIdInt))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var distribution = await _dashboardService.GetEmailTypeDistributionAsync(userIdInt, period);
                return Ok(distribution);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo distribución de emails");
                return StatusCode(500, new { error = "Error al obtener distribución" });
            }
        }

        [HttpGet("reply-distribution")]
        public async Task<IActionResult> GetReplyDistribution([FromQuery] string period = "month")
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId) || !int.TryParse(userId, out var userIdInt))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var distribution = await _dashboardService.GetReplyToneDistributionAsync(userIdInt, period);
                return Ok(distribution);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo distribución de respuestas");
                return StatusCode(500, new { error = "Error al obtener distribución" });
            }
        }

        [HttpGet("metrics/today")]
        public async Task<IActionResult> GetTodayMetrics()
        {
            try
            {
                var userId = GetUserId();
                if (!userId.HasValue)
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                // Obtener métricas del día actual
                var today = DateTime.UtcNow.Date;
                var tomorrow = today.AddDays(1);

                // Contar emails procesados hoy
                var emailsProcessed = await _dbContext.AnalyticsEvents
                    .Where(e => e.UserId == userId.Value && 
                               e.EventType == "email_processed" &&
                               e.Timestamp >= today && e.Timestamp < tomorrow)
                    .CountAsync();

                // Calcular tiempo ahorrado (estimado: 2 minutos por email procesado)
                var timeSavedMinutes = emailsProcessed * 2;
                var timeSaved = TimeSpan.FromMinutes(timeSavedMinutes);

                // Contar respuestas generadas hoy
                var repliesGenerated = await _dbContext.AnalyticsEvents
                    .Where(e => e.UserId == userId.Value &&
                               e.EventType == "reply_generated" &&
                               e.Timestamp >= today && e.Timestamp < tomorrow)
                    .CountAsync();

                return Ok(new
                {
                    success = true,
                    metrics = new
                    {
                        emailsToday = emailsProcessed,
                        repliesGenerated = repliesGenerated,
                        timeSaved = new
                        {
                            hours = timeSaved.Hours,
                            minutes = timeSaved.Minutes,
                            totalMinutes = timeSavedMinutes
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo métricas del día");
                return StatusCode(500, new { error = "Error al obtener métricas del día" });
            }
        }

        [HttpGet("emails/recent")]
        public async Task<IActionResult> GetRecentEmails([FromQuery] int limit = 10)
        {
            try
            {
                var userId = GetUserId();
                if (!userId.HasValue)
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                // Obtener cuenta de email del usuario
                // Primero obtener el ApiKey del usuario
                var userApiKey = await _dbContext.ApiKeys
                    .FirstOrDefaultAsync(ak => ak.UserId == userId.Value);
                
                EmailAIReplyAssistant.Data.Models.EmailAccount? emailAccount = null;
                if (userApiKey != null)
                {
                    // Luego buscar la cuenta de email activa asociada
                    // No necesitamos Include ya que solo usamos ApiKeyId
                    emailAccount = await _dbContext.EmailAccounts
                        .FirstOrDefaultAsync(ea => ea.ApiKeyId == userApiKey.Id && ea.IsActive);
                }

                if (emailAccount == null)
                {
                    return Ok(new { success = true, emails = new List<object>() });
                }

                // Obtener emails recientes usando el servicio de email del proveedor
                var emailProviderService = HttpContext.RequestServices.GetRequiredService<EmailProviderService>();
                var emailService = emailProviderService.GetEmailService();
                
                if (emailService == null || !emailService.IsUserAuthenticated())
                {
                    return Ok(new { success = true, emails = new List<object>() });
                }

                var recentEmails = await emailService.GetInboxEmailsAsync(limit);

                return Ok(new
                {
                    success = true,
                    emails = recentEmails.Select(e => new
                    {
                        id = e.Id,
                        subject = e.Subject,
                        from = e.From,
                        body = e.Body?.Length > 100 ? e.Body.Substring(0, 100) + "..." : e.Body,
                        receivedAt = e.ReceivedDateTime,
                        isRead = e.IsRead,
                        hasAttachments = e.HasAttachments,
                        importance = e.Importance
                    }).ToList()
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo emails recientes");
                return StatusCode(500, new { error = "Error al obtener emails recientes" });
            }
        }

        [HttpGet("ai/suggestions")]
        public async Task<IActionResult> GetAISuggestions()
        {
            try
            {
                var userId = GetUserId();
                if (!userId.HasValue)
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                // Obtener sugerencias pendientes de IA
                // Por ahora, retornamos un array vacío ya que la lógica de sugerencias pendientes
                // se implementaría según la arquitectura específica
                var suggestions = new List<object>();

                // TODO: Implementar lógica para obtener sugerencias pendientes
                // Esto podría venir de una tabla de sugerencias pendientes o de un cache

                return Ok(new
                {
                    success = true,
                    suggestions = suggestions
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo sugerencias de IA");
                return StatusCode(500, new { error = "Error al obtener sugerencias" });
            }
        }

        [HttpGet("notifications/unread")]
        public async Task<IActionResult> GetUnreadNotifications()
        {
            try
            {
                var userId = GetUserId();
                if (!userId.HasValue)
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var notifications = await _notificationService.GetUserNotificationsAsync(userId.Value, unreadOnly: true, limit: 10);

                return Ok(new
                {
                    success = true,
                    notifications = notifications.Select(n => new
                    {
                        id = n.Id,
                        title = n.Title,
                        message = n.Message,
                        type = n.Type,
                        createdAt = n.CreatedAt,
                        isRead = n.IsRead
                    }).ToList()
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo notificaciones no leídas");
                return StatusCode(500, new { error = "Error al obtener notificaciones" });
            }
        }
    }
}

