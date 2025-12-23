using Microsoft.AspNetCore.Mvc;
using EmailAIReplyAssistant.Core.Services;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Models.Requests;
using EmailAIReplyAssistant.Filters;
using System.Linq;

namespace EmailAIReplyAssistant.Controllers
{
    [Route("api/ai")]
    [ApiController]
    [Produces("application/json")]
    [RequireBearerToken]
    public class ApiAIController : ControllerBase
    {
        private readonly IAIService _aiService;
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<ApiAIController> _logger;

        public ApiAIController(
            IAIService aiService,
            ApplicationDbContext dbContext,
            ILogger<ApiAIController> logger)
        {
            _aiService = aiService;
            _dbContext = dbContext;
            _logger = logger;
        }

        /// <summary>
        /// POST /api/ai/generate-email
        /// Generar o mejorar un email con IA
        /// </summary>
        [HttpPost("generate-email")]
        public async Task<IActionResult> GenerateEmail([FromBody] ApiGenerateEmailRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request.Prompt))
                {
                    return BadRequest(new { message = "El campo 'prompt' es requerido" });
                }

                string generatedContent = "";

                if (request.Type == "complete")
                {
                    // Generar email completo desde cero
                    var context = request.Context;
                    var userStyle = context?.UserStyle ?? "professional";

                    // Construir prompt mejorado
                    var fullPrompt = $"Escribe un email profesional en español. ";
                    if (!string.IsNullOrEmpty(context?.To))
                    {
                        fullPrompt += $"Destinatario: {context.To}. ";
                    }
                    if (!string.IsNullOrEmpty(context?.Subject))
                    {
                        fullPrompt += $"Asunto: {context.Subject}. ";
                    }
                    fullPrompt += $"Estilo: {userStyle}. ";
                    fullPrompt += request.Prompt;

                    var response = await _aiService.GenerateReplyAsync(
                        request.Prompt,
                        userStyle,
                        context?.To ?? "",
                        context?.Subject ?? ""
                    );
                    generatedContent = response ?? "";
                }
                else if (request.Type == "improve")
                {
                    // Mejorar email existente
                    if (string.IsNullOrEmpty(request.Context?.CurrentBody))
                    {
                        return BadRequest(new { message = "Para mejorar un email, se requiere 'context.currentBody'" });
                    }

                    var improvedContent = await _aiService.ImproveEmailTextAsync(
                        request.Context.CurrentBody,
                        "professional"
                    );
                    generatedContent = improvedContent ?? request.Context.CurrentBody;
                }
                else
                {
                    return BadRequest(new { message = "Tipo inválido. Use 'complete' o 'improve'" });
                }

                // Generar sugerencias alternativas
                var suggestions = new List<string>();
                try
                {
                    var suggestionsResponse = await _aiService.GenerateSuggestedRepliesAsync(
                        generatedContent,
                        request.Context?.To ?? "",
                        request.Context?.Subject ?? ""
                    );
                    suggestions = suggestionsResponse.SuggestedReplies.Take(2).ToList();
                }
                catch
                {
                    // Si falla, continuar sin sugerencias
                }

                return Ok(new
                {
                    content = generatedContent,
                    suggestions = suggestions
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generando email con IA");
                return StatusCode(500, new { message = "Error interno del servidor" });
            }
        }

        /// <summary>
        /// POST /api/ai/improve-email
        /// Mejorar un email existente con mejoras específicas
        /// </summary>
        [HttpPost("improve-email")]
        public async Task<IActionResult> ImproveEmail([FromBody] ApiImproveEmailRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request.EmailText))
                {
                    return BadRequest(new { message = "El campo 'emailText' es requerido" });
                }

                var improvements = request.Improvements.Any() 
                    ? string.Join(", ", request.Improvements)
                    : "más profesional y claro";

                var prompt = $"Mejora el siguiente email haciéndolo {improvements}:\n\n{request.EmailText}";

                var improvedContent = await _aiService.ImproveEmailTextAsync(
                    request.EmailText,
                    improvements.Contains("profesional") ? "professional" : "grammar"
                );

                return Ok(new
                {
                    content = improvedContent ?? request.EmailText,
                    suggestions = new List<string>()
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error mejorando email con IA");
                return StatusCode(500, new { message = "Error interno del servidor" });
            }
        }

        /// <summary>
        /// POST /api/ai/suggestions
        /// Obtener sugerencias de mejora para un email
        /// </summary>
        [HttpPost("suggestions")]
        public async Task<IActionResult> GetSuggestions([FromBody] ApiSuggestionsRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request.EmailText))
                {
                    return BadRequest(new { message = "El campo 'emailText' es requerido" });
                }

                // Generar sugerencias usando el servicio de IA
                var suggestions = new List<string>();

                try
                {
                    // Usar ChatAsync para generar sugerencias
                    var prompt = $"Analiza el siguiente email y proporciona 3 sugerencias específicas para mejorarlo (formato: 'Sugerencia X: descripción'):\n\n{request.EmailText}";
                    var response = await _aiService.ChatAsync(prompt);
                    
                    if (!string.IsNullOrEmpty(response))
                    {
                        // Dividir respuesta en líneas y filtrar sugerencias
                        var lines = response.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                        suggestions = lines
                            .Where(line => line.Trim().Length > 10 && (line.Contains("Sugerencia") || line.Contains("sugerencia")))
                            .Take(3)
                            .Select(line => line.Trim())
                            .ToList();
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Error generando sugerencias, usando sugerencias genéricas");
                }

                // Si no hay sugerencias, usar genéricas
                if (!suggestions.Any())
                {
                    suggestions = new List<string>
                    {
                        "Sugerencia 1: Considera agregar más detalles sobre el tema principal",
                        "Sugerencia 2: El tono podría ser más profesional",
                        "Sugerencia 3: Revisa la ortografía y gramática"
                    };
                }

                return Ok(new
                {
                    suggestions = suggestions
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo sugerencias");
                return StatusCode(500, new { message = "Error interno del servidor" });
            }
        }

        /// <summary>
        /// POST /api/ai/suggest-replies
        /// Generar sugerencias de respuestas de correo basadas en un email recibido
        /// </summary>
        [HttpPost("suggest-replies")]
        public async Task<IActionResult> SuggestReplies([FromBody] ApiSuggestRepliesRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request.EmailContent))
                {
                    return BadRequest(new { message = "El campo 'emailContent' es requerido" });
                }

                _logger.LogInformation("Generando sugerencias de respuestas para email. From: {From}, Subject: {Subject}", 
                    request.From ?? "N/A", request.Subject ?? "N/A");

                // Generar sugerencias de respuestas usando el servicio de IA
                var aiResponse = await _aiService.GenerateSuggestedRepliesAsync(
                    request.EmailContent,
                    request.From ?? "",
                    request.Subject ?? ""
                );

                if (aiResponse == null || !aiResponse.SuggestedReplies.Any())
                {
                    _logger.LogWarning("No se generaron sugerencias de respuestas");
                    return Ok(new
                    {
                        suggestions = new List<object>()
                    });
                }

                // Formatear sugerencias con información adicional
                var tones = new[] { "Profesional", "Amigable", "Conciso" };
                var formattedSuggestions = aiResponse.SuggestedReplies
                    .Take(3)
                    .Select((text, index) => new
                    {
                        id = $"suggestion_{index}",
                        text = text,
                        content = text, // Alias para compatibilidad
                        tone = index < tones.Length ? tones[index] : "Profesional",
                        score = 0.9 - (index * 0.1), // Score decreciente
                        preview = text.Length > 100 ? text.Substring(0, 100) + "..." : text
                    })
                    .OrderByDescending(s => s.score)
                    .ToList();

                _logger.LogInformation("Generadas {Count} sugerencias de respuestas", formattedSuggestions.Count);

                return Ok(new
                {
                    suggestions = formattedSuggestions,
                    count = formattedSuggestions.Count
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generando sugerencias de respuestas");
                return StatusCode(500, new { message = "Error interno del servidor", error = ex.Message });
            }
        }

        /// <summary>
        /// POST /api/ai/generate-requirement
        /// Convertir cuerpo de correo a requerimientos técnicos usando IA
        /// </summary>
        [HttpPost("generate-requirement")]
        public async Task<IActionResult> GenerateRequirement([FromBody] ApiGenerateRequirementRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request.EmailContent))
                {
                    return BadRequest(new { message = "El campo 'emailContent' es requerido" });
                }

                _logger.LogInformation("Generando requerimientos desde email. From: {From}, Subject: {Subject}", 
                    request.From ?? "N/A", request.Subject ?? "N/A");

                // Generar requerimientos usando el servicio de IA
                var requirementJson = await _aiService.GenerateRequirementAsync(
                    request.EmailContent,
                    request.From ?? "",
                    request.Subject ?? ""
                );

                if (string.IsNullOrEmpty(requirementJson))
                {
                    _logger.LogWarning("No se generaron requerimientos");
                    return Ok(new
                    {
                        requirementJson = "{}",
                        parsed = new { requerimientos = new List<object>(), metadata = new { total_requerimientos = 0 } }
                    });
                }

                // Intentar parsear el JSON para validar y retornar también como objeto
                object? parsedRequirement = null;
                try
                {
                    parsedRequirement = System.Text.Json.JsonSerializer.Deserialize<object>(requirementJson);
                }
                catch (Exception parseEx)
                {
                    _logger.LogWarning(parseEx, "Error parseando JSON de requerimientos, retornando como string");
                }

                _logger.LogInformation("Requerimientos generados exitosamente");

                return Ok(new
                {
                    requirementJson = requirementJson,
                    parsed = parsedRequirement ?? new { requerimientos = new List<object>(), metadata = new { total_requerimientos = 0 } }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generando requerimientos desde email");
                return StatusCode(500, new { message = "Error interno del servidor", error = ex.Message });
            }
        }
    }
}

