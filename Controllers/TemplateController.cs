using Microsoft.AspNetCore.Mvc;
using EmailAIReplyAssistant.Core.Services;
using EmailAIReplyAssistant.Models;

namespace EmailAIReplyAssistant.Controllers
{
    [Route("templates")]
    public class TemplateController : Controller
    {
        private readonly ITemplateService _templateService;
        private readonly ILogger<TemplateController> _logger;

        public TemplateController(
            ITemplateService templateService,
            ILogger<TemplateController> logger)
        {
            _templateService = templateService;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? category = null)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth", new { returnUrl = "/templates" });
            }

            try
            {
                var templates = await _templateService.GetTemplatesAsync(int.Parse(userId), category);
                var categories = await _templateService.GetCategoriesAsync();
                
                ViewBag.Templates = templates;
                ViewBag.Categories = categories;
                ViewBag.SelectedCategory = category;
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cargando templates");
                ViewBag.Error = "Error al cargar los templates";
                return View();
            }
        }

        [HttpGet("create")]
        public async Task<IActionResult> Create()
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth");
            }

            var categories = await _templateService.GetCategoriesAsync();
            ViewBag.Categories = categories;
            return View();
        }

        [HttpGet("{id}/edit")]
        public async Task<IActionResult> Edit(string id)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth");
            }

            try
            {
                var template = await _templateService.GetTemplateAsync(int.Parse(userId), id);
                if (template == null)
                {
                    return RedirectToAction("Index");
                }

                var categories = await _templateService.GetCategoriesAsync();
                ViewBag.Template = template;
                ViewBag.Categories = categories;
                return View("Create");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cargando template para editar");
                return RedirectToAction("Index");
            }
        }

        [HttpPost("api/templates")]
        public async Task<IActionResult> CreateTemplateApi([FromBody] CreateTemplateRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var template = await _templateService.CreateTemplateAsync(int.Parse(userId), request);
                return Ok(new { success = true, template });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creando template");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPut("api/templates/{id}")]
        public async Task<IActionResult> UpdateTemplateApi(string id, [FromBody] UpdateTemplateRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                request.Id = id;
                var template = await _templateService.UpdateTemplateAsync(int.Parse(userId), request);
                return Ok(new { success = true, template });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando template");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpDelete("api/templates/{id}")]
        public async Task<IActionResult> DeleteTemplateApi(string id)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var success = await _templateService.DeleteTemplateAsync(int.Parse(userId), id);
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando template");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/templates/{id}/render")]
        public async Task<IActionResult> RenderTemplateApi(string id, [FromBody] RenderTemplateRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                request.TemplateId = id;
                var result = await _templateService.RenderTemplateAsync(int.Parse(userId), request);
                return Ok(new { success = true, result });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error renderizando template");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/templates/search")]
        public async Task<IActionResult> SearchTemplatesApi([FromBody] SearchTemplatesRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var templates = await _templateService.SearchTemplatesAsync(int.Parse(userId), request);
                return Ok(new { success = true, templates });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error buscando templates");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/templates/{id}/share")]
        public async Task<IActionResult> ShareTemplateApi(string id)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var success = await _templateService.ShareTemplateAsync(int.Parse(userId), id);
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error compartiendo template");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/templates/{id}/unshare")]
        public async Task<IActionResult> UnshareTemplateApi(string id)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var success = await _templateService.UnshareTemplateAsync(int.Parse(userId), id);
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error dejando de compartir template");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpGet("api/templates/{id}/export")]
        public async Task<IActionResult> ExportTemplateApi(string id)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var json = await _templateService.ExportTemplateAsync(int.Parse(userId), id);
                return Content(json, "application/json");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error exportando template");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/templates/import")]
        public async Task<IActionResult> ImportTemplateApi([FromBody] ImportTemplateRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var template = await _templateService.ImportTemplateAsync(int.Parse(userId), request.TemplateJson);
                return Ok(new { success = true, template });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error importando template");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/templates/extract-variables")]
        public async Task<IActionResult> ExtractVariablesApi([FromBody] ExtractVariablesRequest request)
        {
            try
            {
                var variables = await _templateService.ExtractVariablesAsync(request.Content);
                return Ok(new { success = true, variables });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error extrayendo variables");
                return StatusCode(500, new { error = ex.Message });
            }
        }
    }

    public class ImportTemplateRequest
    {
        public string TemplateJson { get; set; } = string.Empty;
    }

    public class ExtractVariablesRequest
    {
        public string Content { get; set; } = string.Empty;
    }
}

