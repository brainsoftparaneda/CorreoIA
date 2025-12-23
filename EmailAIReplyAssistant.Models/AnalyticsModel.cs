namespace EmailAIReplyAssistant.Models
{
    public class AnalyticsDashboardModel
    {
        public TimeSeriesData EmailVolume { get; set; } = new TimeSeriesData();
        public TimeSeriesData ReplyGeneration { get; set; } = new TimeSeriesData();
        public TimeSeriesData TimeSaved { get; set; } = new TimeSeriesData();
        public DistributionData EmailDistribution { get; set; } = new DistributionData();
        public DistributionData ReplyToneDistribution { get; set; } = new DistributionData();
        public ProductivityMetrics Productivity { get; set; } = new ProductivityMetrics();
        public AutomationMetrics Automation { get; set; } = new AutomationMetrics();
        public AIMetrics AI { get; set; } = new AIMetrics();
    }

    public class TimeSeriesData
    {
        public List<DateTime> Labels { get; set; } = new List<DateTime>();
        public List<decimal> Values { get; set; } = new List<decimal>();
        public string Unit { get; set; } = "count";
    }

    public class DistributionData
    {
        public List<string> Labels { get; set; } = new List<string>();
        public List<decimal> Values { get; set; } = new List<decimal>();
    }

    public class ProductivityMetrics
    {
        public int TotalEmailsProcessed { get; set; }
        public int TotalRepliesGenerated { get; set; }
        public TimeSpan TotalTimeSaved { get; set; }
        public TimeSpan AverageReplyTime { get; set; }
        public decimal ProductivityScore { get; set; }
        public List<TrendData> Trends { get; set; } = new List<TrendData>();
    }

    public class AutomationMetrics
    {
        public int TotalRulesActive { get; set; }
        public int TotalRulesExecuted { get; set; }
        public int SuccessfulExecutions { get; set; }
        public int FailedExecutions { get; set; }
        public decimal SuccessRate { get; set; }
        public List<RulePerformanceData> TopRules { get; set; } = new List<RulePerformanceData>();
    }

    public class AIMetrics
    {
        public int TotalModelsTrained { get; set; }
        public int TotalPredictions { get; set; }
        public decimal AverageAccuracy { get; set; }
        public List<ModelPerformanceData> TopModels { get; set; } = new List<ModelPerformanceData>();
    }

    public class TrendData
    {
        public string Metric { get; set; } = string.Empty;
        public decimal CurrentValue { get; set; }
        public decimal PreviousValue { get; set; }
        public decimal ChangePercent { get; set; }
        public string Trend { get; set; } = "stable"; // "up", "down", "stable"
    }

    public class RulePerformanceData
    {
        public string RuleId { get; set; } = string.Empty;
        public string RuleName { get; set; } = string.Empty;
        public int ExecutionCount { get; set; }
        public int SuccessCount { get; set; }
        public decimal SuccessRate { get; set; }
    }

    public class ModelPerformanceData
    {
        public string ModelId { get; set; } = string.Empty;
        public string ModelName { get; set; } = string.Empty;
        public decimal Accuracy { get; set; }
        public int PredictionCount { get; set; }
    }

    public class AnalyticsFilter
    {
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public string? Period { get; set; } // "day", "week", "month", "year"
        public List<string>? EventTypes { get; set; }
        public List<string>? Categories { get; set; }
        public bool? SuccessOnly { get; set; }
        public string? EmailAccountId { get; set; }
    }

    public class ComparisonRequest
    {
        public DateTime? Period1Start { get; set; }
        public DateTime? Period1End { get; set; }
        public DateTime? Period2Start { get; set; }
        public DateTime? Period2End { get; set; }
        public string Metric { get; set; } = string.Empty;
    }

    public class ComparisonResult
    {
        public string Metric { get; set; } = string.Empty;
        public decimal Period1Value { get; set; }
        public decimal Period2Value { get; set; }
        public decimal Change { get; set; }
        public decimal ChangePercent { get; set; }
        public string Trend { get; set; } = "stable";
    }

    public class ExportRequest
    {
        public string Format { get; set; } = "csv"; // "csv", "pdf", "excel"
        public AnalyticsFilter? Filter { get; set; }
        public List<string> Metrics { get; set; } = new List<string>();
    }

    public class AnalyticsAlert
    {
        public int Id { get; set; }
        public string AlertType { get; set; } = string.Empty;
        public string MetricName { get; set; } = string.Empty;
        public string Condition { get; set; } = string.Empty;
        public decimal Threshold { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime? LastTriggeredAt { get; set; }
        public int TriggerCount { get; set; } = 0;
        public string? NotificationEmail { get; set; }
    }
}

