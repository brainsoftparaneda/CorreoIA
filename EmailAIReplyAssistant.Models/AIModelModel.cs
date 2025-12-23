namespace EmailAIReplyAssistant.Models
{
    public class AIModelModel
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string ModelType { get; set; } = string.Empty;
        public string Status { get; set; } = "draft";
        public int CurrentVersion { get; set; } = 1;
        public int TrainingDataCount { get; set; } = 0;
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public DateTime? LastTrainedAt { get; set; }
        public DateTime? LastDeployedAt { get; set; }
        public bool IsActive { get; set; } = false;
        public Dictionary<string, object> Configuration { get; set; } = new Dictionary<string, object>();
        public ModelMetrics? Metrics { get; set; }
        public List<ModelVersionModel> Versions { get; set; } = new List<ModelVersionModel>();
    }

    public class ModelVersionModel
    {
        public string Id { get; set; } = string.Empty;
        public int VersionNumber { get; set; }
        public string Status { get; set; } = "training";
        public double? Accuracy { get; set; }
        public double? Precision { get; set; }
        public double? Recall { get; set; }
        public double? F1Score { get; set; }
        public ModelMetrics? Metrics { get; set; }
        public int TrainingDataCount { get; set; } = 0;
        public DateTime CreatedAt { get; set; }
        public DateTime? TrainedAt { get; set; }
        public DateTime? DeployedAt { get; set; }
        public bool IsActive { get; set; } = false;
        public string? TrainingProgress { get; set; }
    }

    public class ModelMetrics
    {
        public double Accuracy { get; set; }
        public double Precision { get; set; }
        public double Recall { get; set; }
        public double F1Score { get; set; }
        public Dictionary<string, double> ClassMetrics { get; set; } = new Dictionary<string, double>();
        public Dictionary<string, object> CustomMetrics { get; set; } = new Dictionary<string, object>();
    }

    public class TrainingProgress
    {
        public int ModelId { get; set; }
        public int VersionNumber { get; set; }
        public string Status { get; set; } = string.Empty; // "preparing", "training", "evaluating", "completed", "failed"
        public int CurrentEpoch { get; set; }
        public int TotalEpochs { get; set; }
        public double CurrentLoss { get; set; }
        public double? CurrentAccuracy { get; set; }
        public int ProcessedSamples { get; set; }
        public int TotalSamples { get; set; }
        public string? Message { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime? EstimatedCompletion { get; set; }
    }

    public class CreateModelRequest
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string ModelType { get; set; } = string.Empty;
        public Dictionary<string, object> Configuration { get; set; } = new Dictionary<string, object>();
    }

    public class TrainingDataRequest
    {
        public int ModelId { get; set; }
        public List<string> EmailIds { get; set; } = new List<string>();
        public string? Label { get; set; }
        public string? Category { get; set; }
        public string DataSet { get; set; } = "train"; // "train", "validation", "test"
    }

    public class StartTrainingRequest
    {
        public int ModelId { get; set; }
        public Dictionary<string, object> TrainingParameters { get; set; } = new Dictionary<string, object>();
    }
}

