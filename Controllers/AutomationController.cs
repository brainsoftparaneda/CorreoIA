using Microsoft.AspNetCore.Mvc;
using EmailAIReplyAssistant.Core.Services;
using EmailAIReplyAssistant.Models;
using EmailAIReplyAssistant.Models.Requests;

namespace EmailAIReplyAssistant.Controllers
{
    [Route("automation")]
    public class AutomationController : Controller
    {
        private readonly IRuleService _ruleService;
        private readonly ILogger<AutomationController> _logger;

        public AutomationController(
            IRuleService ruleService,
            ILogger<AutomationController> logger)
        {
            _ruleService = ruleService;
            _logger = logger;
        }

        [HttpGet("rules")]
        public async Task<IActionResult> Rules()
        {
            // Verificar autenticación
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth", new { returnUrl = "/automation/rules" });
            }

            try
            {
                var rules = await _ruleService.GetRulesAsync(int.Parse(userId));
                ViewBag.Rules = rules;
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cargando reglas");
                ViewBag.Error = "Error al cargar las reglas";
                return View();
            }
        }

        [HttpGet("rules/create")]
        public IActionResult CreateRule([FromQuery] string? mode = null)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth", new { returnUrl = "/automation/rules/create" });
            }

            // Si mode=wizard, mostrar formulario paso a paso
            if (mode == "wizard")
            {
                return View("CreateRuleWizard");
            }

            // Por defecto, mostrar editor visual
            return View();
        }

        [HttpGet("rules/{id}/edit")]
        public async Task<IActionResult> EditRule(string id)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth");
            }

            try
            {
                var rule = await _ruleService.GetRuleAsync(int.Parse(userId), id);
                if (rule == null)
                {
                    return RedirectToAction("Rules");
                }

                ViewBag.Rule = rule;
                return View("CreateRule");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cargando regla para editar");
                return RedirectToAction("Rules");
            }
        }

        [HttpPost("api/rules")]
        public async Task<IActionResult> CreateRuleApi([FromBody] CreateRuleRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var rule = await _ruleService.CreateRuleAsync(int.Parse(userId), request);
                return Ok(new { success = true, rule });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creando regla");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPut("api/rules/{id}")]
        public async Task<IActionResult> UpdateRuleApi(string id, [FromBody] UpdateRuleRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                request.Id = id;
                var rule = await _ruleService.UpdateRuleAsync(int.Parse(userId), request);
                return Ok(new { success = true, rule });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando regla");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpDelete("api/rules/{id}")]
        public async Task<IActionResult> DeleteRuleApi(string id)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var success = await _ruleService.DeleteRuleAsync(int.Parse(userId), id);
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando regla");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/rules/{id}/toggle")]
        public async Task<IActionResult> ToggleRuleApi(string id, [FromBody] bool isActive)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var success = await _ruleService.ToggleRuleAsync(int.Parse(userId), id, isActive);
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cambiando estado de regla");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/rules/validate")]
        public async Task<IActionResult> ValidateRuleApi([FromBody] AutomationRuleModel rule)
        {
            try
            {
                var validation = await _ruleService.ValidateRuleAsync(rule);
                return Ok(validation);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validando regla");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpGet("api/rules/{id}/export")]
        public async Task<IActionResult> ExportRuleApi(string id)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var ruleJson = await _ruleService.ExportRuleAsync(int.Parse(userId), id);
                return Content(ruleJson, "application/json");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error exportando regla");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/rules/import")]
        public async Task<IActionResult> ImportRuleApi([FromBody] ImportRuleRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var rule = await _ruleService.ImportRuleAsync(int.Parse(userId), request.RuleJson);
                return Ok(new { success = true, rule });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error importando regla");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpGet("api/rules")]
        public async Task<IActionResult> GetRulesApi()
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var rules = await _ruleService.GetRulesAsync(int.Parse(userId));
                
                // Obtener historial de ejecuciones para cada regla
                var rulesWithHistory = new List<object>();
                foreach (var rule in rules)
                {
                    var executionHistory = await _ruleService.GetRuleExecutionHistoryAsync(int.Parse(userId), rule.Id, limit: 5);
                    
                    rulesWithHistory.Add(new
                    {
                        id = rule.Id,
                        name = rule.Name,
                        description = rule.Description,
                        isActive = rule.IsActive,
                        priority = rule.Priority,
                        version = rule.Version,
                        executionCount = rule.ExecutionCount,
                        lastExecutedAt = rule.LastExecutedAt,
                        createdAt = rule.CreatedAt,
                        updatedAt = rule.UpdatedAt,
                        triggers = rule.Triggers?.Count ?? 0,
                        conditions = rule.Conditions?.Count ?? 0,
                        actions = rule.Actions?.Count ?? 0,
                        recentExecutions = executionHistory.Select(e => new
                        {
                            success = e.Success,
                            message = e.Message,
                            executedAt = e.ExecutedAt,
                            executionData = e.ExecutionData
                        }).ToList()
                    });
                }

                return Ok(new
                {
                    success = true,
                    rules = rulesWithHistory,
                    total = rulesWithHistory.Count,
                    active = rules.Count(r => r.IsActive),
                    inactive = rules.Count(r => !r.IsActive)
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo reglas");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/rules/draft")]
        public async Task<IActionResult> SaveDraft([FromBody] RuleDraftRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                // Guardar draft en sesión o base de datos temporal
                var draftKey = $"rule_draft_{userId}_{request.RuleId ?? "new"}";
                HttpContext.Session.SetString(draftKey, System.Text.Json.JsonSerializer.Serialize(request.RuleData));
                
                return Ok(new { success = true, message = "Draft guardado" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error guardando draft");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpGet("api/rules/draft/{ruleId?}")]
        public IActionResult GetDraft(string? ruleId = null)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var draftKey = $"rule_draft_{userId}_{ruleId ?? "new"}";
                var draftData = HttpContext.Session.GetString(draftKey);
                
                if (string.IsNullOrEmpty(draftData))
                {
                    return Ok(new { success = true, draft = (object?)null });
                }

                var draft = System.Text.Json.JsonSerializer.Deserialize<object>(draftData);
                return Ok(new { success = true, draft });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo draft");
                return StatusCode(500, new { error = ex.Message });
            }
        }
    }

    public class RuleDraftRequest
    {
        public string? RuleId { get; set; }
        public object RuleData { get; set; } = new();
    }

    public class ImportRuleRequest
    {
        public string RuleJson { get; set; } = string.Empty;
    }
}

