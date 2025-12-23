using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;
using EmailAIReplyAssistant.Models;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace EmailAIReplyAssistant.Core.Services
{
    public class TemplateService : ITemplateService
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<TemplateService> _logger;

        // Variables predefinidas disponibles
        private static readonly Dictionary<string, string> _predefinedVariables = new Dictionary<string, string>
        {
            ["{{name}}"] = "Nombre del destinatario",
            ["{{email}}"] = "Email del destinatario",
            ["{{company}}"] = "Compañía del destinatario",
            ["{{date}}"] = "Fecha actual",
            ["{{time}}"] = "Hora actual",
            ["{{subject}}"] = "Asunto del email original",
            ["{{sender}}"] = "Remitente del email original",
            ["{{myName}}"] = "Tu nombre",
            ["{{myEmail}}"] = "Tu email",
            ["{{myCompany}}"] = "Tu compañía"
        };

        public TemplateService(
            ApplicationDbContext dbContext,
            ILogger<TemplateService> logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        public async Task<List<TemplateModel>> GetTemplatesAsync(int userId, string? category = null)
        {
            try
            {
                var query = _dbContext.Templates
                    .Where(t => t.UserId == userId && t.IsActive);

                if (!string.IsNullOrEmpty(category))
                {
                    query = query.Where(t => t.Category == category);
                }

                var templates = await query
                    .OrderByDescending(t => t.LastUsedAt ?? t.CreatedAt)
                    .ToListAsync();

                return templates.Select(t => MapToTemplateModel(t)).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo templates para usuario {UserId}", userId);
                return new List<TemplateModel>();
            }
        }

        public async Task<TemplateModel?> GetTemplateAsync(int userId, string templateId)
        {
            try
            {
                if (!int.TryParse(templateId, out var id))
                {
                    return null;
                }

                var template = await _dbContext.Templates
                    .FirstOrDefaultAsync(t => t.Id == id && (t.UserId == userId || t.IsShared));

                return template != null ? MapToTemplateModel(template) : null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo template {TemplateId}", templateId);
                return null;
            }
        }

        public async Task<TemplateModel> CreateTemplateAsync(int userId, CreateTemplateRequest request)
        {
            try
            {
                // Extraer variables del contenido
                var variables = ExtractVariablesFromContent(request.Subject + " " + request.Body);

                var template = new Template
                {
                    UserId = userId,
                    Name = request.Name,
                    Description = request.Description,
                    Subject = request.Subject,
                    Body = request.Body,
                    Category = request.Category,
                    Tags = request.Tags ?? new List<string>(),
                    TagsJson = JsonSerializer.Serialize(request.Tags ?? new List<string>()),
                    Variables = variables,
                    VariablesJson = JsonSerializer.Serialize(variables),
                    IsShared = request.IsShared,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                _dbContext.Templates.Add(template);
                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("Template creado: {TemplateId} para usuario {UserId}", template.Id, userId);

                return MapToTemplateModel(template);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creando template para usuario {UserId}", userId);
                throw;
            }
        }

        public async Task<TemplateModel> UpdateTemplateAsync(int userId, UpdateTemplateRequest request)
        {
            try
            {
                if (!int.TryParse(request.Id, out var id))
                {
                    throw new ArgumentException("ID de template inválido");
                }

                var template = await _dbContext.Templates
                    .FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId);

                if (template == null)
                {
                    throw new KeyNotFoundException("Template no encontrado");
                }

                // Extraer variables del contenido actualizado
                var variables = ExtractVariablesFromContent(request.Subject + " " + request.Body);

                template.Name = request.Name;
                template.Description = request.Description;
                template.Subject = request.Subject;
                template.Body = request.Body;
                template.Category = request.Category;
                template.Tags = request.Tags ?? new List<string>();
                template.TagsJson = JsonSerializer.Serialize(request.Tags ?? new List<string>());
                template.Variables = variables;
                template.VariablesJson = JsonSerializer.Serialize(variables);
                template.IsShared = request.IsShared;
                template.UpdatedAt = DateTime.UtcNow;

                await _dbContext.SaveChangesAsync();

                return MapToTemplateModel(template);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando template {TemplateId}", request.Id);
                throw;
            }
        }

        public async Task<bool> DeleteTemplateAsync(int userId, string templateId)
        {
            try
            {
                if (!int.TryParse(templateId, out var id))
                {
                    return false;
                }

                var template = await _dbContext.Templates
                    .FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId);

                if (template == null)
                {
                    return false;
                }

                template.IsActive = false;
                template.UpdatedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando template {TemplateId}", templateId);
                return false;
            }
        }

        public async Task<RenderTemplateResponse> RenderTemplateAsync(int userId, RenderTemplateRequest request)
        {
            try
            {
                var template = await GetTemplateAsync(userId, request.TemplateId);
                if (template == null)
                {
                    throw new KeyNotFoundException("Template no encontrado");
                }

                var subject = RenderContent(template.Subject, request.Variables);
                var body = RenderContent(template.Body, request.Variables);

                // Incrementar uso
                await IncrementUsageAsync(userId, request.TemplateId);

                return new RenderTemplateResponse
                {
                    Subject = subject,
                    Body = body
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error renderizando template {TemplateId}", request.TemplateId);
                throw;
            }
        }

        public async Task<List<TemplateCategoryModel>> GetCategoriesAsync()
        {
            try
            {
                // Categorías del sistema
                var systemCategories = new List<TemplateCategoryModel>
                {
                    new TemplateCategoryModel
                    {
                        Id = "general",
                        Name = "General",
                        Description = "Templates generales",
                        Icon = "fa-file-alt",
                        Color = "bg-gray-500"
                    },
                    new TemplateCategoryModel
                    {
                        Id = "follow-up",
                        Name = "Seguimiento",
                        Description = "Templates de seguimiento",
                        Icon = "fa-reply",
                        Color = "bg-blue-500"
                    },
                    new TemplateCategoryModel
                    {
                        Id = "meeting",
                        Name = "Reuniones",
                        Description = "Templates para reuniones",
                        Icon = "fa-calendar",
                        Color = "bg-green-500"
                    },
                    new TemplateCategoryModel
                    {
                        Id = "support",
                        Name = "Soporte",
                        Description = "Templates de soporte técnico",
                        Icon = "fa-headset",
                        Color = "bg-purple-500"
                    },
                    new TemplateCategoryModel
                    {
                        Id = "sales",
                        Name = "Ventas",
                        Description = "Templates de ventas",
                        Icon = "fa-handshake",
                        Color = "bg-orange-500"
                    }
                };

                // Contar templates por categoría
                var categoryCounts = await _dbContext.Templates
                    .Where(t => t.IsActive)
                    .GroupBy(t => t.Category)
                    .Select(g => new { Category = g.Key, Count = g.Count() })
                    .ToListAsync();

                foreach (var category in systemCategories)
                {
                    var count = categoryCounts.FirstOrDefault(c => c.Category == category.Id);
                    category.TemplateCount = count?.Count ?? 0;
                }

                return systemCategories;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo categorías");
                return new List<TemplateCategoryModel>();
            }
        }

        public async Task<List<TemplateModel>> SearchTemplatesAsync(int userId, SearchTemplatesRequest request)
        {
            try
            {
                var query = _dbContext.Templates
                    .Where(t => (t.UserId == userId || t.IsShared) && t.IsActive);

                if (!string.IsNullOrEmpty(request.Query))
                {
                    query = query.Where(t => 
                        t.Name.Contains(request.Query) || 
                        t.Description.Contains(request.Query) ||
                        t.Subject.Contains(request.Query) ||
                        t.Body.Contains(request.Query));
                }

                if (!string.IsNullOrEmpty(request.Category))
                {
                    query = query.Where(t => t.Category == request.Category);
                }

                if (request.Tags != null && request.Tags.Any())
                {
                    foreach (var tag in request.Tags)
                    {
                        query = query.Where(t => t.Tags.Contains(tag));
                    }
                }

                if (request.IsShared.HasValue)
                {
                    query = query.Where(t => t.IsShared == request.IsShared.Value);
                }

                var templates = await query
                    .OrderByDescending(t => t.UsageCount)
                    .ThenByDescending(t => t.CreatedAt)
                    .Skip((request.Page - 1) * request.PageSize)
                    .Take(request.PageSize)
                    .ToListAsync();

                return templates.Select(t => MapToTemplateModel(t)).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error buscando templates");
                return new List<TemplateModel>();
            }
        }

        public async Task<List<TemplateModel>> GetSharedTemplatesAsync(int page = 1, int pageSize = 20)
        {
            try
            {
                var templates = await _dbContext.Templates
                    .Where(t => t.IsShared && t.IsActive)
                    .OrderByDescending(t => t.UsageCount)
                    .ThenByDescending(t => t.CreatedAt)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();

                return templates.Select(t => MapToTemplateModel(t)).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo templates compartidos");
                return new List<TemplateModel>();
            }
        }

        public async Task<bool> ShareTemplateAsync(int userId, string templateId)
        {
            try
            {
                if (!int.TryParse(templateId, out var id))
                {
                    return false;
                }

                var template = await _dbContext.Templates
                    .FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId);

                if (template == null)
                {
                    return false;
                }

                template.IsShared = true;
                template.UpdatedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error compartiendo template {TemplateId}", templateId);
                return false;
            }
        }

        public async Task<bool> UnshareTemplateAsync(int userId, string templateId)
        {
            try
            {
                if (!int.TryParse(templateId, out var id))
                {
                    return false;
                }

                var template = await _dbContext.Templates
                    .FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId);

                if (template == null)
                {
                    return false;
                }

                template.IsShared = false;
                template.UpdatedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error dejando de compartir template {TemplateId}", templateId);
                return false;
            }
        }

        public async Task<TemplateModel> ImportTemplateAsync(int userId, string templateJson)
        {
            try
            {
                var templateData = JsonSerializer.Deserialize<CreateTemplateRequest>(templateJson);
                if (templateData == null)
                {
                    throw new ArgumentException("JSON de template inválido");
                }

                return await CreateTemplateAsync(userId, templateData);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error importando template");
                throw;
            }
        }

        public async Task<string> ExportTemplateAsync(int userId, string templateId)
        {
            try
            {
                var template = await GetTemplateAsync(userId, templateId);
                if (template == null)
                {
                    throw new KeyNotFoundException("Template no encontrado");
                }

                var exportData = new CreateTemplateRequest
                {
                    Name = template.Name,
                    Description = template.Description,
                    Subject = template.Subject,
                    Body = template.Body,
                    Category = template.Category,
                    Tags = template.Tags,
                    IsShared = false // No compartir al exportar
                };

                return JsonSerializer.Serialize(exportData, new JsonSerializerOptions { WriteIndented = true });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error exportando template");
                throw;
            }
        }

        public async Task<List<string>> ExtractVariablesAsync(string content)
        {
            return await Task.FromResult(ExtractVariablesFromContent(content));
        }

        public async Task IncrementUsageAsync(int userId, string templateId)
        {
            try
            {
                if (!int.TryParse(templateId, out var id))
                {
                    return;
                }

                var template = await _dbContext.Templates
                    .FirstOrDefaultAsync(t => t.Id == id && (t.UserId == userId || t.IsShared));

                if (template != null)
                {
                    template.UsageCount++;
                    template.LastUsedAt = DateTime.UtcNow;
                    await _dbContext.SaveChangesAsync();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error incrementando uso de template {TemplateId}", templateId);
            }
        }

        private List<string> ExtractVariablesFromContent(string content)
        {
            var variables = new HashSet<string>();
            var pattern = @"\{\{(\w+)\}\}";
            var matches = Regex.Matches(content, pattern);

            foreach (Match match in matches)
            {
                if (match.Groups.Count > 1)
                {
                    variables.Add($"{{{{{match.Groups[1].Value}}}}}");
                }
            }

            return variables.ToList();
        }

        private string RenderContent(string content, Dictionary<string, string> variables)
        {
            var rendered = content;

            // Reemplazar variables predefinidas primero
            foreach (var predefinedVar in _predefinedVariables.Keys)
            {
                var varName = predefinedVar.Trim('{');
                varName = varName.Trim('}');
                if (variables.ContainsKey(varName))
                {
                    rendered = rendered.Replace(predefinedVar, variables[varName]);
                }
                else
                {
                    // Usar valores por defecto si están disponibles
                    rendered = rendered.Replace(predefinedVar, GetDefaultVariableValue(varName));
                }
            }

            // Reemplazar variables personalizadas
            foreach (var variable in variables)
            {
                rendered = rendered.Replace($"{{{{{variable.Key}}}}}", variable.Value);
            }

            return rendered;
        }

        private string GetDefaultVariableValue(string varName)
        {
            return varName.ToLower() switch
            {
                "date" => DateTime.Now.ToString("dd/MM/yyyy"),
                "time" => DateTime.Now.ToString("HH:mm"),
                _ => $"{{{{{varName}}}}}"
            };
        }

        private TemplateModel MapToTemplateModel(Template template)
        {
            var tags = new List<string>();
            var variables = new List<string>();

            if (!string.IsNullOrEmpty(template.TagsJson))
            {
                try
                {
                    tags = JsonSerializer.Deserialize<List<string>>(template.TagsJson) ?? new List<string>();
                }
                catch { }
            }

            if (!string.IsNullOrEmpty(template.VariablesJson))
            {
                try
                {
                    variables = JsonSerializer.Deserialize<List<string>>(template.VariablesJson) ?? new List<string>();
                }
                catch { }
            }

            return new TemplateModel
            {
                Id = template.Id.ToString(),
                Name = template.Name,
                Description = template.Description,
                Subject = template.Subject,
                Body = template.Body,
                Category = template.Category,
                Tags = tags,
                Variables = variables,
                IsShared = template.IsShared,
                IsActive = template.IsActive,
                UsageCount = template.UsageCount,
                CreatedAt = template.CreatedAt,
                UpdatedAt = template.UpdatedAt,
                LastUsedAt = template.LastUsedAt
            };
        }
    }
}

