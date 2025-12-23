using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;
using EmailAIReplyAssistant.Models;

namespace EmailAIReplyAssistant.Core.Services
{
    public interface IRuleExecutionService
    {
        Task ProcessEmailEventAsync(string eventType, EmailMessage email, int userId);
        Task ProcessScheduledRuleAsync(string ruleId, int userId);
        Task<RuleExecutionResult> ExecuteRuleAsync(AutomationRule rule, EmailMessage? email = null);
    }

    public class RuleExecutionService : IRuleExecutionService
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<RuleExecutionService> _logger;
        private readonly IRuleService _ruleService;
        private readonly IEmailAccountService _emailAccountService;

        public RuleExecutionService(
            ApplicationDbContext dbContext,
            ILogger<RuleExecutionService> logger,
            IRuleService ruleService,
            IEmailAccountService emailAccountService)
        {
            _dbContext = dbContext;
            _logger = logger;
            _ruleService = ruleService;
            _emailAccountService = emailAccountService;
        }

        public async Task ProcessEmailEventAsync(string eventType, EmailMessage email, int userId)
        {
            try
            {
                _logger.LogInformation("Procesando evento {EventType} para email {EmailId}, usuario {UserId}", eventType, email.Id, userId);

                // Obtener reglas activas del usuario que coincidan con el evento
                var rules = await _dbContext.AutomationRules
                    .Where(r => r.UserId == userId && r.IsActive)
                    .ToListAsync();

                var applicableRules = new List<AutomationRule>();

                foreach (var rule in rules)
                {
                    // Deserializar la regla para verificar triggers
                    var ruleModel = await _ruleService.GetRuleAsync(userId, rule.Id.ToString());
                    if (ruleModel == null) continue;

                    // Verificar si algún trigger coincide con el evento
                    var matches = ruleModel.Triggers?.Any(t => 
                        (t.Type == "email_received" && eventType == "email_received") ||
                        (t.Type == "email_read" && eventType == "email_read")
                    ) ?? false;

                    if (matches)
                    {
                        applicableRules.Add(rule);
                    }
                }

                // Ejecutar reglas aplicables en paralelo
                var executionTasks = applicableRules.Select(rule => 
                    ExecuteRuleAsync(rule, email)
                );

                var results = await Task.WhenAll(executionTasks);

                _logger.LogInformation("Procesadas {Count} reglas para evento {EventType}", results.Length, eventType);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error procesando evento {EventType} para usuario {UserId}", eventType, userId);
            }
        }

        public async Task ProcessScheduledRuleAsync(string ruleId, int userId)
        {
            try
            {
                var rule = await _dbContext.AutomationRules
                    .FirstOrDefaultAsync(r => r.Id.ToString() == ruleId && r.UserId == userId && r.IsActive);

                if (rule == null)
                {
                    _logger.LogWarning("Regla {RuleId} no encontrada o inactiva para usuario {UserId}", ruleId, userId);
                    return;
                }

                await ExecuteRuleAsync(rule);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error procesando regla programada {RuleId} para usuario {UserId}", ruleId, userId);
            }
        }

        public async Task<RuleExecutionResult> ExecuteRuleAsync(AutomationRule rule, EmailMessage? email = null)
        {
            var result = new RuleExecutionResult
            {
                Success = false,
                ExecutedAt = DateTime.UtcNow,
                Message = "Regla ejecutada",
                ExecutionData = new Dictionary<string, object>
                {
                    { "ruleId", rule.Id.ToString() }
                }
            };

            try
            {
                // Deserializar la regla
                var ruleModel = await _ruleService.GetRuleAsync(rule.UserId, rule.Id.ToString());
                if (ruleModel == null)
                {
                    result.Message = "No se pudo deserializar la regla";
                    return result;
                }

                // Verificar condiciones si hay email
                if (email != null && ruleModel.Conditions != null && ruleModel.Conditions.Any())
                {
                    var conditionsMet = EvaluateConditions(ruleModel.Conditions, email);
                    if (!conditionsMet)
                    {
                        result.Message = "Condiciones no cumplidas";
                        result.Success = true; // No es un error, simplemente no se ejecuta
                        return result;
                    }
                }

                // Ejecutar acciones
                if (ruleModel.Actions != null && ruleModel.Actions.Any())
                {
                    foreach (var action in ruleModel.Actions.OrderBy(a => a.Order))
                    {
                        try
                        {
                            await ExecuteActionAsync(action, email, rule.UserId);
                        }
                        catch (Exception actionEx)
                        {
                            _logger.LogError(actionEx, "Error ejecutando acción {ActionType} en regla {RuleId}", action.Type, rule.Id);
                            result.Message += $"; Error en acción {action.Type}: {actionEx.Message}";
                        }
                    }
                }

                // Actualizar contador de ejecuciones
                rule.ExecutionCount++;
                rule.LastExecutedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();

                result.Success = true;
                result.Message = "Regla ejecutada exitosamente";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error ejecutando regla {RuleId}", rule.Id);
                result.Message = $"Error: {ex.Message}";
            }

            return result;
        }

        private bool EvaluateConditions(List<RuleCondition> conditions, EmailMessage email)
        {
            foreach (var condition in conditions)
            {
                var conditionMet = EvaluateCondition(condition, email);
                if (!conditionMet)
                {
                    return false; // Si alguna condición no se cumple, retornar false
                }
            }
            return true;
        }

        private bool EvaluateCondition(RuleCondition condition, EmailMessage email)
        {
            string? fieldValue = condition.Field?.ToLower() switch
            {
                "sender" => email.From?.ToLower(),
                "subject" => email.Subject?.ToLower(),
                "body" => email.Body?.ToLower(),
                _ => null
            };

            if (fieldValue == null) return false;

            var conditionValue = condition.Value?.ToLower() ?? "";

            return condition.Operator?.ToLower() switch
            {
                "contains" => fieldValue.Contains(conditionValue),
                "equals" => fieldValue == conditionValue,
                "starts_with" => fieldValue.StartsWith(conditionValue),
                "ends_with" => fieldValue.EndsWith(conditionValue),
                _ => false
            };
        }

        private async Task ExecuteActionAsync(RuleAction action, EmailMessage? email, int userId)
        {
            switch (action.Type?.ToLower())
            {
                case "reply":
                    if (email != null)
                    {
                        // TODO: Implementar envío de respuesta
                        _logger.LogInformation("Ejecutando acción reply para email {EmailId}", email.Id);
                    }
                    break;

                case "forward":
                    if (email != null && action.Parameters?.ContainsKey("to") == true)
                    {
                        // TODO: Implementar reenvío
                        _logger.LogInformation("Ejecutando acción forward para email {EmailId}", email.Id);
                    }
                    break;

                case "mark_as_read":
                    if (email != null)
                    {
                        // TODO: Marcar email como leído
                        _logger.LogInformation("Ejecutando acción mark_as_read para email {EmailId}", email.Id);
                    }
                    break;

                case "add_label":
                    if (email != null && action.Parameters?.ContainsKey("label") == true)
                    {
                        // TODO: Agregar etiqueta
                        _logger.LogInformation("Ejecutando acción add_label para email {EmailId}", email.Id);
                    }
                    break;

                case "delete":
                    if (email != null)
                    {
                        // TODO: Eliminar email
                        _logger.LogInformation("Ejecutando acción delete para email {EmailId}", email.Id);
                    }
                    break;

                default:
                    _logger.LogWarning("Tipo de acción desconocido: {ActionType}", action.Type);
                    break;
            }
        }
    }
}

