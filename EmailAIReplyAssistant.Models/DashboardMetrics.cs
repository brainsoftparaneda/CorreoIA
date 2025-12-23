namespace EmailAIReplyAssistant.Models
{
    public class DashboardMetrics
    {
        public int TotalEmailsProcessed { get; set; }
        public int TotalRepliesGenerated { get; set; }
        public int TotalTimeSavedHours { get; set; }
        public int EmailsToday { get; set; }
        public int EmailsThisWeek { get; set; }
        public int EmailsThisMonth { get; set; }
        public int RepliesToday { get; set; }
        public int RepliesThisWeek { get; set; }
        public int RepliesThisMonth { get; set; }
        public decimal AverageResponseTimeMinutes { get; set; }
        public List<DailyMetric> DailyMetrics { get; set; } = new List<DailyMetric>();
        public List<EmailTypeDistribution> EmailTypeDistribution { get; set; } = new List<EmailTypeDistribution>();
        public List<ReplyToneDistribution> ReplyToneDistribution { get; set; } = new List<ReplyToneDistribution>();
    }

    public class DailyMetric
    {
        public DateTime Date { get; set; }
        public int EmailsProcessed { get; set; }
        public int RepliesGenerated { get; set; }
        public int TimeSavedMinutes { get; set; }
    }

    public class EmailTypeDistribution
    {
        public string Type { get; set; } = string.Empty;
        public int Count { get; set; }
        public decimal Percentage { get; set; }
    }

    public class ReplyToneDistribution
    {
        public string Tone { get; set; } = string.Empty;
        public int Count { get; set; }
        public decimal Percentage { get; set; }
    }

    public class DashboardWidget
    {
        public string Id { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty; // "metric", "chart", "list"
        public int ColumnSpan { get; set; } = 1; // 1-4 columns
        public int RowSpan { get; set; } = 1;
        public int Order { get; set; }
        public bool IsVisible { get; set; } = true;
        public object? Data { get; set; }
    }
}

