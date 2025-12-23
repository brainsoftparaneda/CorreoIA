using System.Text.Json.Serialization;

namespace EmailAIReplyAssistant.Models
{
    public class AutomationRuleModel
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public int Priority { get; set; } = 0;
        public int Version { get; set; } = 1;
        public List<RuleTrigger> Triggers { get; set; } = new List<RuleTrigger>();
        public List<RuleCondition> Conditions { get; set; } = new List<RuleCondition>();
        public List<RuleAction> Actions { get; set; } = new List<RuleAction>();
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public DateTime? LastExecutedAt { get; set; }
        public int ExecutionCount { get; set; }
        public int SuccessCount { get; set; }
        public int FailureCount { get; set; }
    }

    public class RuleTrigger
    {
        public string Type { get; set; } = string.Empty; // "email_received", "email_sent", "email_read", "time_based"
        public Dictionary<string, object> Parameters { get; set; } = new Dictionary<string, object>();
        public int Order { get; set; }
    }

    public class RuleCondition
    {
        public string Field { get; set; } = string.Empty; // "from", "subject", "body", "has_attachments", etc.
        public string Operator { get; set; } = string.Empty; // "equals", "contains", "starts_with", "ends_with", "greater_than", etc.
        public string Value { get; set; } = string.Empty;
        public string LogicalOperator { get; set; } = "AND"; // "AND", "OR"
        public int Order { get; set; }
    }

    public class RuleAction
    {
        public string Type { get; set; } = string.Empty; // "reply", "forward", "move_to_folder", "mark_as_read", "add_label", "delete", "send_notification"
        public Dictionary<string, object> Parameters { get; set; } = new Dictionary<string, object>();
        public int Order { get; set; }
    }

    public class RuleValidationResult
    {
        public bool IsValid { get; set; }
        public List<string> Errors { get; set; } = new List<string>();
        public List<string> Warnings { get; set; } = new List<string>();
    }

    public class RuleExecutionResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public DateTime ExecutedAt { get; set; }
        public Dictionary<string, object>? ExecutionData { get; set; }
    }
}

