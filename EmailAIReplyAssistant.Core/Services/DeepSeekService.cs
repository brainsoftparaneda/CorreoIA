using System.Text;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using EmailAIReplyAssistant.Models;

namespace EmailAIReplyAssistant.Core.Services
{
    public class DeepSeekService : IAIService
    {
        private readonly string _apiKey;
        private readonly string _apiUrl;
        private readonly HttpClient _httpClient;
        private readonly ILogger<DeepSeekService> _logger;

        public DeepSeekService(IConfiguration configuration, ILogger<DeepSeekService> logger)
        {
            _apiKey = configuration["DeepSeek:ApiKey"] ?? string.Empty;
            _apiUrl = configuration["DeepSeek:ApiUrl"] ?? "https://api.deepseek.com/v1/chat/completions";
            _logger = logger;
            _httpClient = new HttpClient();
            
            if (!string.IsNullOrEmpty(_apiKey))
            {
                _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {_apiKey}");
            }
            else
            {
                _logger.LogWarning("DeepSeek API key no configurada. Usando respuestas de demostración.");
            }
        }

        public async Task<AIResponse> GenerateSuggestedRepliesAsync(string emailContent, string from = "", string subject = "")
        {
            try
            {
                if (string.IsNullOrEmpty(_apiKey))
                {
                    return GenerateDemoResponse(emailContent, from, subject);
                }

                var prompt = $@"Analiza este correo electrónico y proporciona 3 respuestas sugeridas con diferentes tonos:

**Correo original:**
De: {from}
Asunto: {subject}
Contenido: {emailContent}

Proporciona las respuestas en este formato exacto:
1. **TONO PROFESIONAL**: [respuesta profesional y formal]
2. **TONO AMIGABLE**: [respuesta cálida y cercana]
3. **TONO CONCISO**: [respuesta breve y directa]

**Análisis del correo:** [breve análisis del propósito y tono del correo recibido]

**Palabras clave:** [3-5 palabras clave del correo]
**Urgencia:** [baja/media/alta]
**Acción requerida:** [qué acción se solicita]";

                var response = await CallDeepSeekAPI(prompt);
                return ParseAIResponse(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generando respuestas sugeridas");
                return GenerateDemoResponse(emailContent, from, subject);
            }
        }

        public async Task<string> GenerateReplyAsync(string emailContent, string tone = "profesional", string from = "", string subject = "")
        {
            try
            {
                if (string.IsNullOrEmpty(_apiKey))
                {
                    return GenerateDemoReply(emailContent, tone, from, subject);
                }

                var toneDescriptions = new Dictionary<string, string>
                {
                    ["profesional"] = "formal, respetuoso y adecuado para entornos empresariales",
                    ["amigable"] = "cálido, cercano y cordial",
                    ["formal"] = "muy formal, con estructura de carta tradicional",
                    ["casual"] = "informal, como conversación entre colegas",
                    ["conciso"] = "breve, directo al punto"
                };

                var toneDescription = toneDescriptions.ContainsKey(tone.ToLower()) 
                    ? toneDescriptions[tone.ToLower()] 
                    : "profesional";

                var prompt = $@"Genera una respuesta en español con tono {tone} ({toneDescription}) para este correo electrónico:

**CORREO ORIGINAL:**
De: {from}
Asunto: {subject}
Contenido: {emailContent}

**INSTRUCCIONES:**
1. La respuesta debe estar en español
2. Usa el tono: {tone}
3. Incluye un saludo y despedida apropiados
4. Responde al contenido específico del correo
5. Mantén la respuesta natural y coherente
6. **IMPORTANTE:** Formatea la respuesta en HTML básico usando:
   - <p> para párrafos
   - <br> para saltos de línea
   - <strong> para texto en negrita cuando sea apropiado
   - <em> para texto en cursiva cuando sea apropiado
   - NO uses etiquetas complejas como <div>, <span> con estilos, etc.
   - Mantén el HTML simple y limpio

**RESPUESTA GENERADA (en formato HTML):**";

                return await CallDeepSeekAPI(prompt);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generando respuesta");
                return GenerateDemoReply(emailContent, tone, from, subject);
            }
        }

        public async Task<EmailAnalysis> AnalyzeEmailAsync(string emailContent, string from = "", string subject = "")
        {
            try
            {
                if (string.IsNullOrEmpty(_apiKey))
                {
                    return GenerateDemoAnalysis(emailContent, from, subject);
                }

                var prompt = $@"Analiza este correo electrónico y proporciona un análisis estructurado en español:

**CORREO:**
De: {from}
Asunto: {subject}
Contenido: {emailContent}

Proporciona el análisis en formato JSON con estos campos:
{{
  ""summary"": ""resumen breve del correo"",
  ""tone"": ""tono del remitente (formal, informal, urgente, etc.)"",
  ""intent"": ""intención principal (pregunta, solicitud, informe, etc.)"",
  ""urgency"": ""nivel de urgencia (baja, media, alta)"",
  ""required_action"": ""acción que se solicita"",
  ""key_points"": [""lista de puntos clave""],
  ""suggested_response_type"": ""tipo de respuesta recomendada"",
  ""estimated_response_time"": ""tiempo estimado para responder"",
  ""sentiment"": ""sentimiento (positivo, negativo, neutral)""
}}";

                var response = await CallDeepSeekAPI(prompt);
                return ParseAnalysisResponse(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error analizando correo");
                return GenerateDemoAnalysis(emailContent, from, subject);
            }
        }

        public async Task<string> ImproveEmailTextAsync(string text, string improvementType = "grammar")
        {
            try
            {
                if (string.IsNullOrEmpty(_apiKey))
                {
                    return text; // En demo, devolver texto original
                }

                var improvementPrompts = new Dictionary<string, string>
                {
                    ["grammar"] = "Corrige la gramática, ortografía y puntuación de este texto en español:",
                    ["clarity"] = "Mejora la claridad y concisión de este texto en español, haciéndolo más fácil de entender:",
                    ["professional"] = "Convierte este texto en una versión más profesional y formal en español:",
                    ["friendly"] = "Reescribe este texto para que sea más amigable y cálido en español:",
                    ["concise"] = "Acorta este texto manteniendo el significado principal en español:"
                };

                var prompt = improvementPrompts.ContainsKey(improvementType.ToLower())
                    ? $"{improvementPrompts[improvementType.ToLower()]}\n\n{text}"
                    : $"Mejora este texto en español:\n\n{text}";

                return await CallDeepSeekAPI(prompt);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error mejorando texto");
                return text;
            }
        }

        private async Task<string> CallDeepSeekAPI(string prompt)
        {
            try
            {
                var requestBody = new
                {
                    model = "deepseek-chat",
                    messages = new[]
                    {
                        new { 
                            role = "system", 
                            content = "Eres un asistente de correo electrónico profesional que responde únicamente en español. Proporciona respuestas claras, útiles y apropiadas para el contexto empresarial." 
                        },
                        new { 
                            role = "user", 
                            content = prompt 
                        }
                    },
                    max_tokens = 1500,
                    temperature = 0.7,
                    stream = false
                };

                var json = JsonConvert.SerializeObject(requestBody);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                _logger.LogInformation("Enviando solicitud a DeepSeek API");
                var response = await _httpClient.PostAsync(_apiUrl, content);
                response.EnsureSuccessStatusCode();

                var responseContent = await response.Content.ReadAsStringAsync();
                dynamic result = JsonConvert.DeserializeObject(responseContent);
                
                var aiResponse = result?.choices?[0]?.message?.content?.ToString() ?? "No se pudo generar una respuesta.";
                
                //_logger.LogDebug("Respuesta de DeepSeek recibida. Longitud: {Length}", aiResponse.Length);
                return aiResponse;
            }
            catch (HttpRequestException httpEx)
            {
                _logger.LogError(httpEx, "Error HTTP al llamar a DeepSeek API");
                return $"Error de conexión: {httpEx.Message}";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error general al llamar a DeepSeek API");
                return $"Error generando respuesta: {ex.Message}";
            }
        }

        private AIResponse ParseAIResponse(string rawResponse)
        {
            var response = new AIResponse
            {
                Id = Guid.NewGuid().ToString(),
                GeneratedAt = DateTime.Now,
                SuggestedReplies = new List<string>(),
                RawResponse = rawResponse
            };

            try
            {
                var lines = rawResponse.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                
                foreach (var line in lines)
                {
                    if (line.StartsWith("1.", StringComparison.OrdinalIgnoreCase) ||
                        line.StartsWith("2.", StringComparison.OrdinalIgnoreCase) ||
                        line.StartsWith("3.", StringComparison.OrdinalIgnoreCase))
                    {
                        response.SuggestedReplies.Add(line.Trim());
                    }
                    else if (line.StartsWith("**Análisis del correo:**", StringComparison.OrdinalIgnoreCase))
                    {
                        response.Analysis = line.Replace("**Análisis del correo:**", "").Trim();
                    }
                    else if (line.StartsWith("**Palabras clave:**", StringComparison.OrdinalIgnoreCase))
                    {
                        response.Keywords = line.Replace("**Palabras clave:**", "").Trim();
                    }
                    else if (line.StartsWith("**Urgencia:**", StringComparison.OrdinalIgnoreCase))
                    {
                        response.Urgency = line.Replace("**Urgencia:**", "").Trim();
                    }
                    else if (line.StartsWith("**Acción requerida:**", StringComparison.OrdinalIgnoreCase))
                    {
                        response.RequiredAction = line.Replace("**Acción requerida:**", "").Trim();
                    }
                    else if (string.IsNullOrEmpty(response.Analysis) && 
                             !string.IsNullOrWhiteSpace(line) && 
                             !line.StartsWith("#") && 
                             !line.StartsWith("**"))
                    {
                        response.Analysis = line.Trim();
                    }
                }

                // Si no encontramos análisis específico, usar las primeras líneas
                if (string.IsNullOrEmpty(response.Analysis) && lines.Length > 0)
                {
                    var analysisLines = lines.Where(l => 
                        !l.StartsWith("1.", StringComparison.OrdinalIgnoreCase) &&
                        !l.StartsWith("2.", StringComparison.OrdinalIgnoreCase) &&
                        !l.StartsWith("3.", StringComparison.OrdinalIgnoreCase) &&
                        !l.StartsWith("**", StringComparison.OrdinalIgnoreCase)).Take(3);
                    
                    response.Analysis = string.Join(" ", analysisLines);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parseando respuesta de IA");
                response.Analysis = "Error analizando la respuesta. Mostrando respuesta completa.";
                response.SuggestedReplies = new List<string> { rawResponse };
            }

            return response;
        }

        private EmailAnalysis ParseAnalysisResponse(string rawResponse)
        {
            try
            {
                // Intentar parsear como JSON
                if (rawResponse.Contains("{") && rawResponse.Contains("}"))
                {
                    var jsonStart = rawResponse.IndexOf('{');
                    var jsonEnd = rawResponse.LastIndexOf('}');
                    if (jsonStart >= 0 && jsonEnd > jsonStart)
                    {
                        var jsonString = rawResponse.Substring(jsonStart, jsonEnd - jsonStart + 1);
                        return JsonConvert.DeserializeObject<EmailAnalysis>(jsonString);
                    }
                }

                // Si no es JSON válido, crear análisis básico
                return new EmailAnalysis
                {
                    Summary = "Análisis no disponible en formato estructurado.",
                    Tone = "No determinado",
                    Intent = "No determinado",
                    Urgency = "media",
                    RequiredAction = "Revisar contenido",
                    KeyPoints = new List<string> { "Correo requiere análisis manual" },
                    SuggestedResponseType = "personalizada",
                    EstimatedResponseTime = "1-2 días",
                    Sentiment = "neutral",
                    RawResponse = rawResponse
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parseando análisis de correo");
                return GenerateDemoAnalysis("", "", "");
            }
        }

        // Métodos de demostración para cuando no hay API key
        private AIResponse GenerateDemoResponse(string emailContent, string from, string subject)
        {
            var response = new AIResponse
            {
                Id = Guid.NewGuid().ToString(),
                GeneratedAt = DateTime.Now,
                Analysis = "Modo demostración: Análisis básico del correo.",
                Keywords = "ejemplo, demostración, prueba",
                Urgency = "media",
                RequiredAction = "Revisar y responder",
                SuggestedReplies = new List<string>
                {
                    "1. **TONO PROFESIONAL**: Estimado/a, agradezco su mensaje. He revisado el contenido y procederé con el seguimiento correspondiente. Quedo a su disposición para cualquier consulta adicional. Atentamente, [Tu Nombre]",
                    "2. **TONO AMIGABLE**: ¡Hola! Gracias por tu mensaje. Revisaré la información y te responderé pronto. ¡Que tengas un excelente día! Saludos, [Tu Nombre]",
                    "3. **TONO CONCISO**: Recibido. Procesando información. Responderé pronto. Saludos."
                },
                RawResponse = "Respuesta generada en modo demostración."
            };

            return response;
        }

        private string GenerateDemoReply(string emailContent, string tone, string from, string subject)
        {
            var replies = new Dictionary<string, string>
            {
                ["profesional"] = "Estimado/a,\n\nAgradezco su comunicación y la información proporcionada. He revisado el contenido de su mensaje y procederé con el análisis correspondiente.\n\nEn la brevedad posible, le proporcionaré una respuesta completa. Si requiere información adicional en el interín, no dude en contactarme.\n\nQuedo a su disposición.\n\nAtentamente,\n[Tu Nombre]",
                ["amigable"] = "¡Hola!\n\nMuchas gracias por tu mensaje. Me alegra recibir tus comentarios.\n\nRevisaré los detalles que mencionas y te responderé pronto con más información.\n\n¡Que tengas un excelente día!\n\nSaludos cordiales,\n[Tu Nombre]",
                ["formal"] = "Distinguido/a señor/señora:\n\nReciba un cordial saludo y mi agradecimiento por su comunicación.\n\nHe tomado nota de los aspectos señalados en su mensaje y procederé con el análisis correspondiente en la mayor brevedad posible.\n\nSin otro particular, quedo a su entera disposición.\n\nAtentamente,\n[Tu Nombre]",
                ["casual"] = "¡Hola!\n\nGracias por el mensaje. Lo revisaré y te cuento pronto.\n\n¡Nos estamos viendo!\n\nSaludos,\n[Tu Nombre]",
                ["conciso"] = "Recibido. Procesando información. Responderé pronto. Saludos."
            };

            return replies.ContainsKey(tone.ToLower()) 
                ? replies[tone.ToLower()] 
                : replies["profesional"];
        }

        private EmailAnalysis GenerateDemoAnalysis(string emailContent, string from, string subject)
        {
            return new EmailAnalysis
            {
                Summary = "Correo de demostración analizado en modo offline.",
                Tone = "neutral",
                Intent = "información/consulta",
                Urgency = "baja",
                RequiredAction = "responder cuando sea conveniente",
                KeyPoints = new List<string> 
                { 
                    "Correo recibido correctamente",
                    "Contenido procesado en modo demo",
                    "Respuesta pendiente de generación"
                },
                SuggestedResponseType = "profesional",
                EstimatedResponseTime = "24-48 horas",
                Sentiment = "neutral",
                RawResponse = "Análisis generado en modo demostración."
            };
        }

        public Task<string> AnalyzeEmailIntentAsync(string emailContent)
        {
            if (string.IsNullOrEmpty(emailContent))
                return Task.FromResult("No determinado");

            var content = emailContent.ToLower();
            
            if (content.Contains("?") || content.Contains("pregunta") || content.Contains("consult"))
                return Task.FromResult("Pregunta");
            
            if (content.Contains("urgente") || content.Contains("inmediat") || content.Contains("pronto"))
                return Task.FromResult("Solicitud urgente");
            
            if (content.Contains("gracias") || content.Contains("agradec"))
                return Task.FromResult("Agradecimiento");
            
            if (content.Contains("reunión") || content.Contains("meeting") || content.Contains("cita"))
                return Task.FromResult("Coordinación");
            
            if (content.Contains("adjunt") || content.Contains("archivo") || content.Contains("documento"))
                return Task.FromResult("Documentación");
            
            return Task.FromResult("Información general");
        }

        public async Task<string> ChatAsync(string message, List<ChatMessage> conversationHistory = null)
        {
            try
            {
                if (string.IsNullOrEmpty(_apiKey))
                {
                    return GenerateDemoChatResponse(message);
                }

                var messages = new List<object>();
                
                // Mensaje del sistema - ACTUALIZADO para generar HTML
                messages.Add(new
                {
                    role = "system",
                    content = @"Eres un asistente de IA amigable y útil llamado Email AI Assistant. 
Respondes en español de manera clara, concisa y profesional. 
Puedes ayudar con preguntas sobre correos electrónicos, productividad, tecnología y temas generales.

IMPORTANTE: Formatea tus respuestas usando HTML básico para mejorar la legibilidad:
- Usa <p> para párrafos
- Usa <strong> o <b> para texto en negrita
- Usa <em> o <i> para texto en cursiva
- Usa <ul> y <li> para listas
- Usa <code> para código o comandos
- Usa <br> para saltos de línea
- Usa <h3> o <h4> para subtítulos
- NO uses JavaScript, CSS inline complejo, o etiquetas peligrosas como <script>

Ejemplo de formato:
<p>Aquí tienes la información que necesitas:</p>
<ul>
<li><strong>Punto 1:</strong> Descripción</li>
<li><strong>Punto 2:</strong> Descripción</li>
</ul>
<p>Espero que esto te ayude.</p>

Mantén tus respuestas útiles, relevantes y bien formateadas."
                });

                // Historial de conversación
                if (conversationHistory != null && conversationHistory.Any())
                {
                    foreach (var chatMsg in conversationHistory)
                    {
                        messages.Add(new
                        {
                            role = chatMsg.Role,
                            content = chatMsg.Content
                        });
                    }
                }

                // Mensaje actual del usuario
                messages.Add(new
                {
                    role = "user",
                    content = message
                });

                var requestBody = new
                {
                    model = "deepseek-chat",
                    messages = messages,
                    max_tokens = 1500, // Aumentado para permitir más HTML
                    temperature = 0.7,
                    stream = false
                };

                var json = JsonConvert.SerializeObject(requestBody);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                _logger.LogInformation("Enviando mensaje de chat a DeepSeek API");
                var response = await _httpClient.PostAsync(_apiUrl, content);
                response.EnsureSuccessStatusCode();

                var responseContent = await response.Content.ReadAsStringAsync();
                dynamic result = JsonConvert.DeserializeObject(responseContent);
                
                var aiResponse = result?.choices?[0]?.message?.content?.ToString() ?? "Lo siento, no pude procesar tu mensaje.";
                
                return aiResponse;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en chat");
                return GenerateDemoChatResponse(message);
            }
        }

        private string GenerateDemoChatResponse(string message)
        {
            var lowerMessage = message.ToLower();
            
            if (lowerMessage.Contains("hola") || lowerMessage.Contains("saludo"))
            {
                return @"<p>¡Hola! 👋 Soy tu asistente de IA. ¿En qué puedo ayudarte hoy?</p>
<p>Puedo ayudarte con:</p>
<ul>
<li><strong>Correos electrónicos:</strong> Generar respuestas, analizar contenido</li>
<li><strong>Productividad:</strong> Consejos y mejores prácticas</li>
<li><strong>Consultas generales:</strong> Cualquier pregunta que tengas</li>
</ul>";
            }
            
            if (lowerMessage.Contains("correo") || lowerMessage.Contains("email"))
            {
                return @"<p>Puedo ayudarte con tus correos electrónicos. Aquí tienes algunas funciones disponibles:</p>
<ul>
<li><strong>Respuestas automáticas:</strong> Genero respuestas inteligentes basadas en el contexto</li>
<li><strong>Análisis de contenido:</strong> Analizo tus emails para detectar puntos clave</li>
<li><strong>Sugerencias:</strong> Te propongo múltiples opciones de respuesta con diferentes tonos</li>
<li><strong>Gestión:</strong> Organiza y prioriza tus correos</li>
</ul>
<p>¿Qué te gustaría hacer?</p>";
            }
            
            if (lowerMessage.Contains("gracias"))
            {
                return "<p>¡De nada! 😊 Si necesitas algo más, no dudes en preguntar.</p>";
            }
            
            return $@"<p>Entiendo que preguntaste sobre: <strong>""{message}""</strong></p>
<p>En modo demo, estoy simulando una respuesta. Para respuestas reales con IA, configura tu API key de DeepSeek en la configuración.</p>";
        }

        public async Task<string> GenerateRequirementAsync(string emailContent, string from = "", string subject = "")
        {
            try
            {
                if (string.IsNullOrEmpty(_apiKey))
                {
                    return GenerateDemoRequirement(emailContent, from, subject);
                }

                var prompt = $@"Analiza este correo electrónico y genera un JSON con requerimientos técnicos para integrar en un sistema de gestión de requerimientos. El formato debe ser EXACTAMENTE el siguiente:

{{
  ""requerimientos"": [
    {{
      ""id"": 1,
      ""nombre"": ""Nombre del requerimiento"",
      ""aplicacion"": ""Nombre de la aplicación"",
      ""modulo"": ""Módulo o área afectada"",
      ""detalle"": ""Descripción detallada del requerimiento"",
      ""prioridad"": ""Crítico"",
      ""ejemplo"": ""Ejemplo concreto de uso o implementación"",
      ""estado"": ""Pendiente"",
      ""tareas"": [
        ""Tarea 1 específica y accionable"",
        ""Tarea 2 específica y accionable"",
        ""Tarea 3 específica y accionable""
      ]
    }}
  ],
  ""metadata"": {{
    ""total_requerimientos"": 1,
    ""prioridades"": {{
      ""Crítico"": 1
    }},
    ""estados"": {{
      ""Pendiente"": 1
    }}
  }}
}}

**CORREO ORIGINAL:**
De: {from}
Asunto: {subject}
Contenido: {emailContent}

**INSTRUCCIONES CRÍTICAS:**
1. Analiza el correo y extrae TODOS los requerimientos técnicos mencionados
2. Cada requerimiento debe tener un ID único (empezando en 1, incrementando secuencialmente)
3. Identifica la aplicación, módulo y detalles específicos basándote en el contenido del correo
4. Asigna prioridad: ""Crítico"", ""Alto"", ""Medio"" o ""Bajo"" según la urgencia mencionada
5. Incluye ejemplos concretos cuando sea posible (formato, valores de ejemplo, etc.)
6. Define tareas específicas, accionables y técnicas para cada requerimiento
7. Estado puede ser: ""Pendiente"", ""En desarrollo"", ""Esperando info"" o ""Completado""
8. En metadata, calcula correctamente:
   - total_requerimientos: número total de requerimientos
   - prioridades: objeto con conteo de cada prioridad (solo incluye las que se usan)
   - estados: objeto con conteo de cada estado (solo incluye los que se usan)
9. **CRÍTICO:** Devuelve SOLO el JSON válido, sin texto adicional, explicaciones, markdown, o código antes o después
10. Si hay múltiples requerimientos, inclúyelos todos en el array ""requerimientos""
11. El JSON debe ser válido y parseable estrictamente

**EJEMPLO DE FORMATO CORRECTO:**
El JSON debe verse así (sin comillas triples, sin markdown, solo JSON puro):
{{
  ""requerimientos"": [...],
  ""metadata"": {{...}}
}}

**JSON GENERADO (SOLO JSON, SIN TEXTO ADICIONAL):**";

                var response = await CallDeepSeekAPI(prompt);
                
                // Limpiar la respuesta para extraer solo el JSON
                var jsonResponse = ExtractJsonFromResponse(response);
                
                return jsonResponse;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generando requerimiento");
                return GenerateDemoRequirement(emailContent, from, subject);
            }
        }

        private string ExtractJsonFromResponse(string response)
        {
            try
            {
                // Buscar el inicio del JSON (primer {)
                var jsonStart = response.IndexOf('{');
                if (jsonStart < 0)
                {
                    return GenerateDemoRequirement("", "", "");
                }

                // Buscar el final del JSON (último })
                var jsonEnd = response.LastIndexOf('}');
                if (jsonEnd < jsonStart)
                {
                    return GenerateDemoRequirement("", "", "");
                }

                var jsonString = response.Substring(jsonStart, jsonEnd - jsonStart + 1);
                
                // Validar que sea JSON válido
                try
                {
                    JsonConvert.DeserializeObject(jsonString);
                    return jsonString;
                }
                catch
                {
                    // Si no es JSON válido, intentar limpiarlo
                    jsonString = jsonString.Replace("```json", "").Replace("```", "").Trim();
                    JsonConvert.DeserializeObject(jsonString);
                    return jsonString;
                }
            }
            catch
            {
                return GenerateDemoRequirement("", "", "");
            }
        }

        private string GenerateDemoRequirement(string emailContent, string from, string subject)
        {
            return @"{
  ""requerimientos"": [
    {
      ""id"": 1,
      ""nombre"": ""Requerimiento de ejemplo"",
      ""aplicacion"": ""Sistema Principal"",
      ""modulo"": ""Módulo General"",
      ""detalle"": ""Este es un requerimiento de ejemplo generado en modo demostración. Configure su API key de DeepSeek para generar requerimientos reales basados en el contenido del correo."",
      ""prioridad"": ""Medio"",
      ""ejemplo"": ""Ejemplo de implementación"",
      ""estado"": ""Pendiente"",
      ""tareas"": [
        ""Revisar requerimiento"",
        ""Implementar funcionalidad"",
        ""Probar y validar""
      ]
    }
  ],
  ""metadata"": {
    ""total_requerimientos"": 1,
    ""prioridades"": {
      ""Crítico"": 0,
      ""Alto"": 0,
      ""Medio"": 1,
      ""Bajo"": 0
    },
    ""estados"": {
      ""Pendiente"": 1,
      ""En desarrollo"": 0,
      ""Esperando info"": 0,
      ""Completado"": 0
    }
  }
}";
        }
    }
}