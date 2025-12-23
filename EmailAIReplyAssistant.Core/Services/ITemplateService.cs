using EmailAIReplyAssistant.Models;

namespace EmailAIReplyAssistant.Core.Services
{
    public interface ITemplateService
    {
        Task<List<TemplateModel>> GetTemplatesAsync(int userId, string? category = null);
        Task<TemplateModel?> GetTemplateAsync(int userId, string templateId);
        Task<TemplateModel> CreateTemplateAsync(int userId, CreateTemplateRequest request);
        Task<TemplateModel> UpdateTemplateAsync(int userId, UpdateTemplateRequest request);
        Task<bool> DeleteTemplateAsync(int userId, string templateId);
        Task<RenderTemplateResponse> RenderTemplateAsync(int userId, RenderTemplateRequest request);
        Task<List<TemplateCategoryModel>> GetCategoriesAsync();
        Task<List<TemplateModel>> SearchTemplatesAsync(int userId, SearchTemplatesRequest request);
        Task<List<TemplateModel>> GetSharedTemplatesAsync(int page = 1, int pageSize = 20);
        Task<bool> ShareTemplateAsync(int userId, string templateId);
        Task<bool> UnshareTemplateAsync(int userId, string templateId);
        Task<TemplateModel> ImportTemplateAsync(int userId, string templateJson);
        Task<string> ExportTemplateAsync(int userId, string templateId);
        Task<List<string>> ExtractVariablesAsync(string content);
        Task IncrementUsageAsync(int userId, string templateId);
    }
}

