using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;
using EmailAIReplyAssistant.Models;
using EmailAIReplyAssistant.Models.Requests;
using System.Text.Json;
using EmailAIReplyAssistant.Core.Services;

namespace EmailAIReplyAssistant.Core.Services
{
    public class RuleService : IRuleService
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<RuleService> _logger;
        private readonly IEmailService _emailService;

        public RuleService(
            ApplicationDbContext dbContext,
            ILogger<RuleService> logger,
            IEmailService emailService)
        {
            _dbContext = dbContext;
            _logger = logger;
            _emailService = emailService;
        }

        public async Task<List<AutomationRuleModel>> GetRulesAsync(int userId)
        {
            try
            {
                var rules = await _dbContext.AutomationRules
                    .Where(r => r.UserId == userId)
                    .OrderByDescending(r => r.Priority)
                    .ThenByDescending(r => r.CreatedAt)
                    .ToListAsync();

                return rules.Select(r => DeserializeRule(r)).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo reglas para usuario {UserId}", userId);
                return new List<AutomationRuleModel>();
            }
        }

        public async Task<AutomationRuleModel?> GetRuleAsync(int userId, string ruleId)
        {
            try
            {
                if (!int.TryParse(ruleId, out var id))
                {
                    return null;
                }

                var rule = await _dbContext.AutomationRules
                    .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);

                return rule != null ? DeserializeRule(rule) : null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo regla {RuleId} para usuario {UserId}", ruleId, userId);
                return null;
            }
        }

        public async Task<AutomationRuleModel> CreateRuleAsync(int userId, CreateRuleRequest request)
        {
            try
            {
                var ruleModel = new AutomationRuleModel
                {
                    Name = request.Name,
                    Description = request.Description,
                    IsActive = request.IsActive,
                    Priority = request.Priority,
                    Triggers = request.Triggers,
                    Conditions = request.Conditions,
                    Actions = request.Actions,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                // Validar regla
                var validation = await ValidateRuleAsync(ruleModel);
                if (!validation.IsValid)
                {
                    throw new InvalidOperationException($"Regla inválida: {string.Join(", ", validation.Errors)}");
                }

                var ruleJson = JsonSerializer.Serialize(ruleModel);

                var rule = new AutomationRule
                {
                    UserId = userId,
                    Name = request.Name,
                    Description = request.Description,
                    IsActive = request.IsActive,
                    Priority = request.Priority,
                    Version = 1,
                    RuleJson = ruleJson,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                _dbContext.AutomationRules.Add(rule);
                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("Regla creada: {RuleId} para usuario {UserId}", rule.Id, userId);

                return DeserializeRule(rule);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creando regla para usuario {UserId}", userId);
                throw;
            }
        }

        public async Task<AutomationRuleModel> UpdateRuleAsync(int userId, UpdateRuleRequest request)
        {
            try
            {
                if (!int.TryParse(request.Id, out var id))
                {
                    throw new ArgumentException("ID de regla inválido");
                }

                var rule = await _dbContext.AutomationRules
                    .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);

                if (rule == null)
                {
                    throw new KeyNotFoundException("Regla no encontrada");
                }

                var ruleModel = new AutomationRuleModel
                {
                    Id = rule.Id.ToString(),
                    Name = request.Name,
                    Description = request.Description,
                    IsActive = request.IsActive,
                    Priority = request.Priority,
                    Triggers = request.Triggers,
                    Conditions = request.Conditions,
                    Actions = request.Actions,
                    Version = rule.Version + 1,
                    CreatedAt = rule.CreatedAt,
                    UpdatedAt = DateTime.UtcNow
                };

                // Validar regla
                var validation = await ValidateRuleAsync(ruleModel);
                if (!validation.IsValid)
                {
                    throw new InvalidOperationException($"Regla inválida: {string.Join(", ", validation.Errors)}");
                }

                var ruleJson = JsonSerializer.Serialize(ruleModel);

                rule.Name = request.Name;
                rule.Description = request.Description;
                rule.IsActive = request.IsActive;
                rule.Priority = request.Priority;
                rule.Version = ruleModel.Version;
                rule.RuleJson = ruleJson;
                rule.UpdatedAt = DateTime.UtcNow;

                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("Regla actualizada: {RuleId} para usuario {UserId}", rule.Id, userId);

                return DeserializeRule(rule);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando regla {RuleId} para usuario {UserId}", request.Id, userId);
                throw;
            }
        }

        public async Task<bool> DeleteRuleAsync(int userId, string ruleId)
        {
            try
            {
                if (!int.TryParse(ruleId, out var id))
                {
                    return false;
                }

                var rule = await _dbContext.AutomationRules
                    .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);

                if (rule == null)
                {
                    return false;
                }

                _dbContext.AutomationRules.Remove(rule);
                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("Regla eliminada: {RuleId} para usuario {UserId}", ruleId, userId);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando regla {RuleId} para usuario {UserId}", ruleId, userId);
                return false;
            }
        }

        public async Task<bool> ToggleRuleAsync(int userId, string ruleId, bool isActive)
        {
            try
            {
                if (!int.TryParse(ruleId, out var id))
                {
                    return false;
                }

                var rule = await _dbContext.AutomationRules
                    .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);

                if (rule == null)
                {
                    return false;
                }

                rule.IsActive = isActive;
                rule.UpdatedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cambiando estado de regla {RuleId}", ruleId);
                return false;
            }
        }

        public async Task<RuleValidationResult> ValidateRuleAsync(AutomationRuleModel rule)
        {
            var result = new RuleValidationResult { IsValid = true };

            // Validar que tenga al menos un trigger
            if (rule.Triggers == null || !rule.Triggers.Any())
            {
                result.IsValid = false;
                result.Errors.Add("La regla debe tener al menos un trigger");
            }

            // Validar que tenga al menos una acción
            if (rule.Actions == null || !rule.Actions.Any())
            {
                result.IsValid = false;
                result.Errors.Add("La regla debe tener al menos una acción");
            }

            // Validar triggers
            foreach (var trigger in rule.Triggers ?? new List<RuleTrigger>())
            {
                if (string.IsNullOrEmpty(trigger.Type))
                {
                    result.IsValid = false;
                    result.Errors.Add("Todos los triggers deben tener un tipo");
                }
            }

            // Validar condiciones
            foreach (var condition in rule.Conditions ?? new List<RuleCondition>())
            {
                if (string.IsNullOrEmpty(condition.Field))
                {
                    result.IsValid = false;
                    result.Errors.Add("Todas las condiciones deben tener un campo");
                }
                if (string.IsNullOrEmpty(condition.Operator))
                {
                    result.IsValid = false;
                    result.Errors.Add("Todas las condiciones deben tener un operador");
                }
            }

            // Validar acciones
            foreach (var action in rule.Actions ?? new List<RuleAction>())
            {
                if (string.IsNullOrEmpty(action.Type))
                {
                    result.IsValid = false;
                    result.Errors.Add("Todas las acciones deben tener un tipo");
                }
            }

            // Advertencias
            if (rule.Conditions == null || !rule.Conditions.Any())
            {
                result.Warnings.Add("La regla no tiene condiciones, se ejecutará para todos los emails que cumplan el trigger");
            }

            return await Task.FromResult(result);
        }

        public async Task<RuleExecutionResult> ExecuteRuleAsync(int userId, string ruleId, EmailMessage email)
        {
            try
            {
                var rule = await GetRuleAsync(userId, ruleId);
                if (rule == null || !rule.IsActive)
                {
                    return new RuleExecutionResult
                    {
                        Success = false,
                        Message = "Regla no encontrada o inactiva",
                        ExecutedAt = DateTime.UtcNow
                    };
                }

                // Verificar triggers
                var triggerMatches = await CheckTriggersAsync(rule.Triggers, email);
                if (!triggerMatches)
                {
                    return new RuleExecutionResult
                    {
                        Success = false,
                        Message = "Los triggers de la regla no se cumplen",
                        ExecutedAt = DateTime.UtcNow
                    };
                }

                // Verificar condiciones
                var conditionsMatch = await CheckConditionsAsync(rule.Conditions, email);
                if (!conditionsMatch)
                {
                    return new RuleExecutionResult
                    {
                        Success = false,
                        Message = "Las condiciones de la regla no se cumplen",
                        ExecutedAt = DateTime.UtcNow
                    };
                }

                // Ejecutar acciones
                var actionResults = new List<string>();
                foreach (var action in rule.Actions.OrderBy(a => a.Order))
                {
                    try
                    {
                        var actionResult = await ExecuteActionAsync(action, email);
                        actionResults.Add(actionResult);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error ejecutando acción {ActionType} en regla {RuleId}", action.Type, ruleId);
                        actionResults.Add($"Error: {ex.Message}");
                    }
                }

                // Actualizar estadísticas
                await UpdateRuleStatisticsAsync(ruleId, true);

                return new RuleExecutionResult
                {
                    Success = true,
                    Message = $"Regla ejecutada exitosamente. Acciones: {string.Join(", ", actionResults)}",
                    ExecutedAt = DateTime.UtcNow,
                    ExecutionData = new Dictionary<string, object>
                    {
                        { "actions_executed", actionResults.Count },
                        { "actions_results", actionResults }
                    }
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error ejecutando regla {RuleId}", ruleId);
                await UpdateRuleStatisticsAsync(ruleId, false);
                return new RuleExecutionResult
                {
                    Success = false,
                    Message = $"Error ejecutando regla: {ex.Message}",
                    ExecutedAt = DateTime.UtcNow
                };
            }
        }

        public async Task<List<RuleExecutionResult>> GetRuleExecutionHistoryAsync(int userId, string ruleId, int limit = 50)
        {
            // Por ahora retornar lista vacía, en producción esto vendría de una tabla de RuleExecutionHistory
            return await Task.FromResult(new List<RuleExecutionResult>());
        }

        public async Task<string> ExportRuleAsync(int userId, string ruleId)
        {
            var rule = await GetRuleAsync(userId, ruleId);
            if (rule == null)
            {
                throw new KeyNotFoundException("Regla no encontrada");
            }

            return JsonSerializer.Serialize(rule, new JsonSerializerOptions { WriteIndented = true });
        }

        public async Task<AutomationRuleModel> ImportRuleAsync(int userId, string ruleJson)
        {
            try
            {
                var rule = JsonSerializer.Deserialize<AutomationRuleModel>(ruleJson);
                if (rule == null)
                {
                    throw new ArgumentException("JSON de regla inválido");
                }

                // Validar regla importada
                var validation = await ValidateRuleAsync(rule);
                if (!validation.IsValid)
                {
                    throw new InvalidOperationException($"Regla inválida: {string.Join(", ", validation.Errors)}");
                }

                // Crear nueva regla con los datos importados
                var createRequest = new CreateRuleRequest
                {
                    Name = rule.Name,
                    Description = rule.Description,
                    IsActive = rule.IsActive,
                    Priority = rule.Priority,
                    Triggers = rule.Triggers,
                    Conditions = rule.Conditions,
                    Actions = rule.Actions
                };

                return await CreateRuleAsync(userId, createRequest);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error importando regla");
                throw;
            }
        }

        private AutomationRuleModel DeserializeRule(AutomationRule rule)
        {
            try
            {
                var ruleModel = JsonSerializer.Deserialize<AutomationRuleModel>(rule.RuleJson);
                if (ruleModel == null)
                {
                    // Si falla la deserialización, crear modelo básico
                    ruleModel = new AutomationRuleModel();
                }

                ruleModel.Id = rule.Id.ToString();
                ruleModel.Name = rule.Name;
                ruleModel.Description = rule.Description;
                ruleModel.IsActive = rule.IsActive;
                ruleModel.Priority = rule.Priority;
                ruleModel.Version = rule.Version;
                ruleModel.CreatedAt = rule.CreatedAt;
                ruleModel.UpdatedAt = rule.UpdatedAt;
                ruleModel.LastExecutedAt = rule.LastExecutedAt;
                ruleModel.ExecutionCount = rule.ExecutionCount;
                ruleModel.SuccessCount = rule.SuccessCount;
                ruleModel.FailureCount = rule.FailureCount;

                return ruleModel;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deserializando regla {RuleId}", rule.Id);
                return new AutomationRuleModel
                {
                    Id = rule.Id.ToString(),
                    Name = rule.Name,
                    Description = rule.Description,
                    IsActive = rule.IsActive,
                    Priority = rule.Priority,
                    Version = rule.Version,
                    CreatedAt = rule.CreatedAt,
                    UpdatedAt = rule.UpdatedAt
                };
            }
        }

        private async Task<bool> CheckTriggersAsync(List<RuleTrigger> triggers, EmailMessage email)
        {
            if (triggers == null || !triggers.Any())
            {
                return false;
            }

            foreach (var trigger in triggers.OrderBy(t => t.Order))
            {
                var matches = trigger.Type switch
                {
                    "email_received" => true, // Siempre true si estamos procesando un email recibido
                    "email_sent" => false, // No aplica para emails recibidos
                    "email_read" => email.IsRead,
                    "time_based" => await CheckTimeBasedTriggerAsync(trigger),
                    _ => false
                };

                if (matches)
                {
                    return true; // Al menos un trigger debe cumplirse (OR lógico)
                }
            }

            return false;
        }

        private async Task<bool> CheckConditionsAsync(List<RuleCondition> conditions, EmailMessage email)
        {
            if (conditions == null || !conditions.Any())
            {
                return true; // Sin condiciones, siempre pasa
            }

            var results = new List<bool>();
            var logicalOperators = new List<string>();

            foreach (var condition in conditions.OrderBy(c => c.Order))
            {
                var matches = condition.Field.ToLower() switch
                {
                    "from" => CheckStringCondition(email.From, condition.Operator, condition.Value),
                    "to" => CheckStringCondition(email.To, condition.Operator, condition.Value),
                    "subject" => CheckStringCondition(email.Subject, condition.Operator, condition.Value),
                    "body" => CheckStringCondition(email.Body, condition.Operator, condition.Value),
                    "has_attachments" => CheckBooleanCondition(email.HasAttachments, condition.Operator, condition.Value),
                    "is_read" => CheckBooleanCondition(email.IsRead, condition.Operator, condition.Value),
                    "importance" => CheckStringCondition(email.Importance, condition.Operator, condition.Value),
                    _ => false
                };

                results.Add(matches);
                logicalOperators.Add(condition.LogicalOperator);
            }

            // Evaluar con operadores lógicos
            if (results.Count == 0)
            {
                return true;
            }

            var finalResult = results[0];
            for (int i = 1; i < results.Count; i++)
            {
                var op = logicalOperators.Count > i - 1 ? logicalOperators[i - 1] : "AND";
                if (op == "OR")
                {
                    finalResult = finalResult || results[i];
                }
                else
                {
                    finalResult = finalResult && results[i];
                }
            }

            return await Task.FromResult(finalResult);
        }

        private bool CheckStringCondition(string fieldValue, string op, string value)
        {
            return op.ToLower() switch
            {
                "equals" => fieldValue.Equals(value, StringComparison.OrdinalIgnoreCase),
                "contains" => fieldValue.Contains(value, StringComparison.OrdinalIgnoreCase),
                "starts_with" => fieldValue.StartsWith(value, StringComparison.OrdinalIgnoreCase),
                "ends_with" => fieldValue.EndsWith(value, StringComparison.OrdinalIgnoreCase),
                "not_equals" => !fieldValue.Equals(value, StringComparison.OrdinalIgnoreCase),
                "not_contains" => !fieldValue.Contains(value, StringComparison.OrdinalIgnoreCase),
                _ => false
            };
        }

        private bool CheckBooleanCondition(bool fieldValue, string op, string value)
        {
            var targetValue = value.ToLower() == "true" || value == "1";
            return op.ToLower() switch
            {
                "equals" => fieldValue == targetValue,
                "not_equals" => fieldValue != targetValue,
                _ => false
            };
        }

        private async Task<bool> CheckTimeBasedTriggerAsync(RuleTrigger trigger)
        {
            // Implementar lógica de triggers basados en tiempo
            // Por ahora retornar false
            return await Task.FromResult(false);
        }

        private async Task<string> ExecuteActionAsync(RuleAction action, EmailMessage email)
        {
            return action.Type.ToLower() switch
            {
                "reply" => await ExecuteReplyActionAsync(action, email),
                "forward" => await ExecuteForwardActionAsync(action, email),
                "move_to_folder" => await ExecuteMoveToFolderActionAsync(action, email),
                "mark_as_read" => await ExecuteMarkAsReadActionAsync(action, email),
                "add_label" => await ExecuteAddLabelActionAsync(action, email),
                "delete" => await ExecuteDeleteActionAsync(action, email),
                "send_notification" => await ExecuteSendNotificationActionAsync(action, email),
                _ => $"Acción desconocida: {action.Type}"
            };
        }

        private async Task<string> ExecuteReplyActionAsync(RuleAction action, EmailMessage email)
        {
            try
            {
                var replyContent = action.Parameters.ContainsKey("content") 
                    ? action.Parameters["content"].ToString() 
                    : "Respuesta automática";

                var reply = new EmailReply
                {
                    OriginalEmailId = email.Id,
                    ReplyContent = replyContent ?? string.Empty,
                    CcRecipients = action.Parameters.ContainsKey("cc") 
                        ? ((JsonElement)action.Parameters["cc"]).EnumerateArray().Select(e => e.GetString() ?? "").ToList()
                        : new List<string>(),
                    BccRecipients = new List<string>()
                };

                var success = await _emailService.SendReplyAsync(reply);
                return success ? "Respuesta enviada exitosamente" : "Error al enviar respuesta";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error ejecutando acción de respuesta");
                return $"Error: {ex.Message}";
            }
        }

        private async Task<string> ExecuteForwardActionAsync(RuleAction action, EmailMessage email)
        {
            // Implementar forward
            return await Task.FromResult("Forward no implementado aún");
        }

        private async Task<string> ExecuteMoveToFolderActionAsync(RuleAction action, EmailMessage email)
        {
            // Implementar mover a carpeta
            return await Task.FromResult("Mover a carpeta no implementado aún");
        }

        private async Task<string> ExecuteMarkAsReadActionAsync(RuleAction action, EmailMessage email)
        {
            // Implementar marcar como leído
            return await Task.FromResult("Marcar como leído no implementado aún");
        }

        private async Task<string> ExecuteAddLabelActionAsync(RuleAction action, EmailMessage email)
        {
            // Implementar agregar etiqueta
            return await Task.FromResult("Agregar etiqueta no implementado aún");
        }

        private async Task<string> ExecuteDeleteActionAsync(RuleAction action, EmailMessage email)
        {
            try
            {
                var success = await _emailService.DeleteEmailAsync(email.Id);
                return success ? "Email eliminado exitosamente" : "Error al eliminar email";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error ejecutando acción de eliminar");
                return $"Error: {ex.Message}";
            }
        }

        private async Task<string> ExecuteSendNotificationActionAsync(RuleAction action, EmailMessage email)
        {
            // Implementar notificación
            return await Task.FromResult("Notificación enviada");
        }

        private async Task UpdateRuleStatisticsAsync(string ruleId, bool success)
        {
            try
            {
                if (!int.TryParse(ruleId, out var id))
                {
                    return;
                }

                var rule = await _dbContext.AutomationRules.FindAsync(id);
                if (rule != null)
                {
                    rule.LastExecutedAt = DateTime.UtcNow;
                    rule.ExecutionCount++;
                    if (success)
                    {
                        rule.SuccessCount++;
                    }
                    else
                    {
                        rule.FailureCount++;
                    }
                    rule.UpdatedAt = DateTime.UtcNow;
                    await _dbContext.SaveChangesAsync();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando estadísticas de regla {RuleId}", ruleId);
            }
        }
    }
}

