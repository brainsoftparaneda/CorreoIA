using Microsoft.AspNetCore.Mvc;
using EmailAIReplyAssistant.Core.Services;
using EmailAIReplyAssistant.Models;

namespace EmailAIReplyAssistant.Controllers
{
    [Route("analytics")]
    public class AnalyticsController : Controller
    {
        private readonly IAnalyticsService _analyticsService;
        private readonly ILogger<AnalyticsController> _logger;

        public AnalyticsController(
            IAnalyticsService analyticsService,
            ILogger<AnalyticsController> logger)
        {
            _analyticsService = analyticsService;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth", new { returnUrl = "/analytics" });
            }

            try
            {
                var filter = new AnalyticsFilter
                {
                    StartDate = DateTime.UtcNow.AddDays(-30),
                    EndDate = DateTime.UtcNow,
                    Period = "day"
                };

                var dashboard = await _analyticsService.GetDashboardDataAsync(int.Parse(userId), filter);
                ViewBag.Dashboard = dashboard;
                ViewBag.Filter = filter;
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cargando analíticas");
                ViewBag.Error = "Error al cargar las analíticas";
                return View();
            }
        }

        [HttpPost("api/dashboard")]
        public async Task<IActionResult> GetDashboardDataApi([FromBody] AnalyticsFilter filter)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var dashboard = await _analyticsService.GetDashboardDataAsync(int.Parse(userId), filter);
                return Ok(new { success = true, data = dashboard });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo datos del dashboard");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/timeseries")]
        public async Task<IActionResult> GetTimeSeriesApi([FromBody] TimeSeriesRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var data = await _analyticsService.GetTimeSeriesDataAsync(int.Parse(userId), request.MetricName, request.Filter);
                return Ok(new { success = true, data });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo serie temporal");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/distribution")]
        public async Task<IActionResult> GetDistributionApi([FromBody] DistributionRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var data = await _analyticsService.GetDistributionDataAsync(int.Parse(userId), request.MetricName, request.Filter);
                return Ok(new { success = true, data });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo distribución");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/compare")]
        public async Task<IActionResult> ComparePeriodsApi([FromBody] ComparisonRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var results = await _analyticsService.ComparePeriodsAsync(int.Parse(userId), request);
                return Ok(new { success = true, results });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error comparando períodos");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/export")]
        public async Task<IActionResult> ExportDataApi([FromBody] ExportRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var data = await _analyticsService.ExportDataAsync(int.Parse(userId), request);
                var contentType = request.Format == "csv" ? "text/csv" : "application/pdf";
                var fileName = $"analytics_{DateTime.UtcNow:yyyyMMddHHmmss}.{request.Format}";

                return File(data, contentType, fileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error exportando datos");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpGet("api/alerts")]
        public async Task<IActionResult> GetAlertsApi()
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var alerts = await _analyticsService.GetAlertsAsync(int.Parse(userId));
                return Ok(new { success = true, alerts });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo alertas");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/alerts")]
        public async Task<IActionResult> CreateAlertApi([FromBody] AnalyticsAlert alert)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var createdAlert = await _analyticsService.CreateAlertAsync(int.Parse(userId), alert);
                return Ok(new { success = true, alert = createdAlert });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creando alerta");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPut("api/alerts/{id}")]
        public async Task<IActionResult> UpdateAlertApi(int id, [FromBody] AnalyticsAlert alert)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var success = await _analyticsService.UpdateAlertAsync(int.Parse(userId), id, alert);
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando alerta");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpDelete("api/alerts/{id}")]
        public async Task<IActionResult> DeleteAlertApi(int id)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var success = await _analyticsService.DeleteAlertAsync(int.Parse(userId), id);
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando alerta");
                return StatusCode(500, new { error = ex.Message });
            }
        }
    }

    public class TimeSeriesRequest
    {
        public string MetricName { get; set; } = string.Empty;
        public AnalyticsFilter Filter { get; set; } = new AnalyticsFilter();
    }

    public class DistributionRequest
    {
        public string MetricName { get; set; } = string.Empty;
        public AnalyticsFilter Filter { get; set; } = new AnalyticsFilter();
    }
}

