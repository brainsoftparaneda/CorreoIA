namespace EmailAIReplyAssistant.Models
{
    public class TemplateModel
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string Category { get; set; } = "general";
        public List<string> Tags { get; set; } = new List<string>();
        public List<string> Variables { get; set; } = new List<string>();
        public bool IsShared { get; set; } = false;
        public bool IsActive { get; set; } = true;
        public int UsageCount { get; set; } = 0;
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public DateTime? LastUsedAt { get; set; }
    }

    public class TemplateCategoryModel
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Icon { get; set; } = string.Empty;
        public string Color { get; set; } = "bg-gray-500";
        public int TemplateCount { get; set; } = 0;
    }

    public class CreateTemplateRequest
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string Category { get; set; } = "general";
        public List<string> Tags { get; set; } = new List<string>();
        public bool IsShared { get; set; } = false;
    }

    public class UpdateTemplateRequest
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string Category { get; set; } = "general";
        public List<string> Tags { get; set; } = new List<string>();
        public bool IsShared { get; set; } = false;
    }

    public class RenderTemplateRequest
    {
        public string TemplateId { get; set; } = string.Empty;
        public Dictionary<string, string> Variables { get; set; } = new Dictionary<string, string>();
    }

    public class RenderTemplateResponse
    {
        public string Subject { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
    }

    public class SearchTemplatesRequest
    {
        public string? Query { get; set; }
        public string? Category { get; set; }
        public List<string>? Tags { get; set; }
        public bool? IsShared { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }
}

