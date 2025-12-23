namespace EmailAIReplyAssistant.Data.Models
{
    public class AutomationRule
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public int Priority { get; set; } = 0; // Mayor número = mayor prioridad
        public int Version { get; set; } = 1;
        public string RuleJson { get; set; } = string.Empty; // JSON con la estructura completa de la regla
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? LastExecutedAt { get; set; }
        public int ExecutionCount { get; set; } = 0;
        public int SuccessCount { get; set; } = 0;
        public int FailureCount { get; set; } = 0;

        // Navegación
        public User User { get; set; } = null!;
    }
}

