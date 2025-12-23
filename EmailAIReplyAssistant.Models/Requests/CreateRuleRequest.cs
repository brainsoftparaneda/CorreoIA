using System.ComponentModel.DataAnnotations;

namespace EmailAIReplyAssistant.Models.Requests
{
    public class CreateRuleRequest
    {
        [Required(ErrorMessage = "El nombre de la regla es requerido")]
        [MaxLength(255, ErrorMessage = "El nombre no puede exceder 255 caracteres")]
        public string Name { get; set; } = string.Empty;

        [MaxLength(1000, ErrorMessage = "La descripción no puede exceder 1000 caracteres")]
        public string Description { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;
        public int Priority { get; set; } = 0;
        public List<RuleTrigger> Triggers { get; set; } = new List<RuleTrigger>();
        public List<RuleCondition> Conditions { get; set; } = new List<RuleCondition>();
        public List<RuleAction> Actions { get; set; } = new List<RuleAction>();
    }

    public class UpdateRuleRequest
    {
        [Required(ErrorMessage = "El ID de la regla es requerido")]
        public string Id { get; set; } = string.Empty;

        [Required(ErrorMessage = "El nombre de la regla es requerido")]
        [MaxLength(255, ErrorMessage = "El nombre no puede exceder 255 caracteres")]
        public string Name { get; set; } = string.Empty;

        [MaxLength(1000, ErrorMessage = "La descripción no puede exceder 1000 caracteres")]
        public string Description { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;
        public int Priority { get; set; } = 0;
        public List<RuleTrigger> Triggers { get; set; } = new List<RuleTrigger>();
        public List<RuleCondition> Conditions { get; set; } = new List<RuleCondition>();
        public List<RuleAction> Actions { get; set; } = new List<RuleAction>();
    }
}

