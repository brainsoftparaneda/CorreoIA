namespace EmailAIReplyAssistant.Data.Models
{
    public class Template
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty; // HTML content
        public string Category { get; set; } = "general";
        public List<string> Tags { get; set; } = new List<string>();
        public string? TagsJson { get; set; } // JSON serializado
        public List<string> Variables { get; set; } = new List<string>(); // Variables disponibles: {{name}}, {{email}}, etc.
        public string? VariablesJson { get; set; } // JSON serializado
        public bool IsShared { get; set; } = false; // Template compartido públicamente
        public bool IsActive { get; set; } = true;
        public int UsageCount { get; set; } = 0;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? LastUsedAt { get; set; }

        // Navegación
        public User User { get; set; } = null!;
    }

    public class TemplateCategory
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Icon { get; set; } = string.Empty; // Font Awesome icon class
        public string Color { get; set; } = "bg-gray-500"; // Tailwind color class
        public bool IsSystem { get; set; } = false; // Categoría del sistema
        public int TemplateCount { get; set; } = 0;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    public class SharedTemplate
    {
        public int Id { get; set; }
        public int TemplateId { get; set; }
        public int SharedByUserId { get; set; }
        public int? UsedByUserId { get; set; } // Usuario que usó el template compartido
        public int DownloadCount { get; set; } = 0;
        public int Rating { get; set; } = 0; // 1-5 stars
        public DateTime SharedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UsedAt { get; set; }

        // Navegación
        public Template Template { get; set; } = null!;
        public User SharedByUser { get; set; } = null!;
        public User? UsedByUser { get; set; }
    }
}

