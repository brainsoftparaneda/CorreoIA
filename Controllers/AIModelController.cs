using Microsoft.AspNetCore.Mvc;
using EmailAIReplyAssistant.Core.Services;
using EmailAIReplyAssistant.Models;

namespace EmailAIReplyAssistant.Controllers
{
    [Route("ai")]
    public class AIModelController : Controller
    {
        private readonly IAIModelService _aiModelService;
        private readonly ILogger<AIModelController> _logger;

        public AIModelController(
            IAIModelService aiModelService,
            ILogger<AIModelController> logger)
        {
            _aiModelService = aiModelService;
            _logger = logger;
        }

        [HttpGet("models")]
        public async Task<IActionResult> Models()
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth", new { returnUrl = "/ai/models" });
            }

            try
            {
                var models = await _aiModelService.GetModelsAsync(int.Parse(userId));
                ViewBag.Models = models;
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cargando modelos");
                ViewBag.Error = "Error al cargar los modelos";
                return View();
            }
        }

        [HttpGet("models/create")]
        public IActionResult CreateModel()
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth");
            }

            return View();
        }

        [HttpGet("models/{id}")]
        public async Task<IActionResult> ModelDetails(string id)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Auth");
            }

            try
            {
                var model = await _aiModelService.GetModelAsync(int.Parse(userId), id);
                if (model == null)
                {
                    return RedirectToAction("Models");
                }

                var versions = await _aiModelService.GetModelVersionsAsync(int.Parse(userId), id);
                ViewBag.Model = model;
                ViewBag.Versions = versions;
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cargando detalles del modelo");
                return RedirectToAction("Models");
            }
        }

        [HttpPost("api/models")]
        public async Task<IActionResult> CreateModelApi([FromBody] CreateModelRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var model = await _aiModelService.CreateModelAsync(int.Parse(userId), request);
                return Ok(new { success = true, model });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creando modelo");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPut("api/models/{id}")]
        public async Task<IActionResult> UpdateModelApi(string id, [FromBody] CreateModelRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var model = await _aiModelService.UpdateModelAsync(int.Parse(userId), id, request);
                return Ok(new { success = true, model });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando modelo");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpDelete("api/models/{id}")]
        public async Task<IActionResult> DeleteModelApi(string id)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var success = await _aiModelService.DeleteModelAsync(int.Parse(userId), id);
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando modelo");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/models/{id}/training-data")]
        public async Task<IActionResult> AddTrainingDataApi(string id, [FromBody] TrainingDataRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                request.ModelId = int.Parse(id);
                var success = await _aiModelService.AddTrainingDataAsync(int.Parse(userId), request);
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error agregando datos de entrenamiento");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/models/{id}/train")]
        public async Task<IActionResult> StartTrainingApi(string id, [FromBody] StartTrainingRequest request)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                request.ModelId = int.Parse(id);
                var progress = await _aiModelService.StartTrainingAsync(int.Parse(userId), request);
                return Ok(new { success = true, progress });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error iniciando entrenamiento");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpGet("api/models/{id}/training-progress")]
        public async Task<IActionResult> GetTrainingProgressApi(string id)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var progress = await _aiModelService.GetTrainingProgressAsync(int.Parse(userId), int.Parse(id));
                return Ok(new { success = true, progress });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo progreso de entrenamiento");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/models/{id}/versions/{versionNumber}/evaluate")]
        public async Task<IActionResult> EvaluateModelApi(string id, int versionNumber)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var metrics = await _aiModelService.EvaluateModelAsync(int.Parse(userId), id, versionNumber);
                return Ok(new { success = true, metrics });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error evaluando modelo");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/models/{id}/versions/{versionNumber}/deploy")]
        public async Task<IActionResult> DeployModelApi(string id, int versionNumber)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var success = await _aiModelService.DeployModelAsync(int.Parse(userId), id, versionNumber);
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error desplegando modelo");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("api/models/{id}/archive")]
        public async Task<IActionResult> ArchiveModelApi(string id)
        {
            try
            {
                var userId = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { error = "Usuario no autenticado" });
                }

                var success = await _aiModelService.ArchiveModelAsync(int.Parse(userId), id);
                return Ok(new { success });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error archivando modelo");
                return StatusCode(500, new { error = ex.Message });
            }
        }
    }
}

