using Microsoft.AspNetCore.Mvc;
using EmailAIReplyAssistant.Core.Services;
using EmailAIReplyAssistant.Models;

namespace EmailAIReplyAssistant.Controllers
{
    [Route("notifications")]
    public class NotificationController : Controller
    {
        private readonly INotificationService _notificationService;
        private readonly ILogger<NotificationController> _logger;

        public NotificationController(
            INotificationService notificationService,
            ILogger<NotificationController> logger)
        {
            _notificationService = notificationService;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth", new { returnUrl = "/notifications" });
            }

            try
            {
                var notifications = await _notificationService.GetUserNotificationsAsync(int.Parse(userId));
                var stats = await _notificationService.GetNotificationStatsAsync(int.Parse(userId));
                
                ViewBag.Notifications = notifications;
                ViewBag.Stats = stats;
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cargando notificaciones");
                ViewBag.Error = "Error al cargar las notificaciones";
                return View();
            }
        }

        [HttpGet("api/notifications")]
        public async Task<IActionResult> GetNotificationsApi([FromQuery] bool? unreadOnly = null, [FromQuery] int limit = 50)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var notifications = await _notificationService.GetUserNotificationsAsync(int.Parse(userId), unreadOnly, limit);
                return Ok(new { success = true, notifications });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo notificaciones");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpGet("api/notifications/stats")]
        public async Task<IActionResult> GetStatsApi()
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var stats = await _notificationService.GetNotificationStatsAsync(int.Parse(userId));
                return Ok(new { success = true, stats });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo estadísticas");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/notifications/{id}/read")]
        public async Task<IActionResult> MarkAsReadApi(string id)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var success = await _notificationService.MarkAsReadAsync(int.Parse(userId), id);
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error marcando notificación como leída");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/notifications/read-all")]
        public async Task<IActionResult> MarkAllAsReadApi()
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var success = await _notificationService.MarkAllAsReadAsync(int.Parse(userId));
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error marcando todas las notificaciones como leídas");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpDelete("api/notifications/{id}")]
        public async Task<IActionResult> DeleteNotificationApi(string id)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var success = await _notificationService.DeleteNotificationAsync(int.Parse(userId), id);
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando notificación");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpDelete("api/notifications")]
        public async Task<IActionResult> DeleteAllNotificationsApi()
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var success = await _notificationService.DeleteAllNotificationsAsync(int.Parse(userId));
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando todas las notificaciones");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpGet("api/preferences")]
        public async Task<IActionResult> GetPreferencesApi()
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var preferences = await _notificationService.GetPreferencesAsync(int.Parse(userId));
                return Ok(new { success = true, preferences });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo preferencias");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPut("api/preferences")]
        public async Task<IActionResult> UpdatePreferenceApi([FromBody] UpdateNotificationPreferenceRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var success = await _notificationService.UpdatePreferenceAsync(int.Parse(userId), request);
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando preferencia");
                return StatusCode(500, new { error = ex.Message });
            }
        }
    }
}

