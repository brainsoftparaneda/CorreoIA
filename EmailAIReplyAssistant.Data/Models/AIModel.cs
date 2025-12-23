namespace EmailAIReplyAssistant.Data.Models
{
    public class AIModel
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string ModelType { get; set; } = string.Empty; // "classification", "reply_generation", "sentiment", "priority"
        public string Status { get; set; } = "draft"; // "draft", "training", "trained", "deployed", "archived"
        public int CurrentVersion { get; set; } = 1;
        public string? ModelFilePath { get; set; }
        public int TrainingDataCount { get; set; } = 0;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? LastTrainedAt { get; set; }
        public DateTime? LastDeployedAt { get; set; }
        public bool IsActive { get; set; } = false;
        public string? ConfigurationJson { get; set; } // JSON con configuración específica del modelo

        // Navegación
        public User User { get; set; } = null!;
        public ICollection<ModelVersion> Versions { get; set; } = new List<ModelVersion>();
        public ICollection<TrainingData> TrainingData { get; set; } = new List<TrainingData>();
    }

    public class ModelVersion
    {
        public int Id { get; set; }
        public int ModelId { get; set; }
        public int VersionNumber { get; set; }
        public string? ModelFilePath { get; set; }
        public string Status { get; set; } = "training"; // "training", "trained", "evaluating", "deployed", "archived"
        public double? Accuracy { get; set; }
        public double? Precision { get; set; }
        public double? Recall { get; set; }
        public double? F1Score { get; set; }
        public string? MetricsJson { get; set; } // JSON con métricas detalladas
        public int TrainingDataCount { get; set; } = 0;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? TrainedAt { get; set; }
        public DateTime? DeployedAt { get; set; }
        public bool IsActive { get; set; } = false;
        public string? TrainingLog { get; set; } // Logs del entrenamiento

        // Navegación
        public AIModel Model { get; set; } = null!;
    }

    public class TrainingData
    {
        public int Id { get; set; }
        public int ModelId { get; set; }
        public string EmailId { get; set; } = string.Empty;
        public string EmailSubject { get; set; } = string.Empty;
        public string EmailBody { get; set; } = string.Empty;
        public string EmailFrom { get; set; } = string.Empty;
        public string? Label { get; set; } // Etiqueta para clasificación
        public string? Category { get; set; } // Categoría del email
        public string? ExpectedReply { get; set; } // Respuesta esperada para modelos de generación
        public string? Sentiment { get; set; } // Sentimiento para modelos de análisis
        public int? Priority { get; set; } // Prioridad para modelos de priorización
        public string? MetadataJson { get; set; } // JSON con metadatos adicionales
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public bool IsUsedForTraining { get; set; } = true;
        public string DataSet { get; set; } = "train"; // "train", "validation", "test"

        // Navegación
        public AIModel Model { get; set; } = null!;
    }

    public class ModelEvaluation
    {
        public int Id { get; set; }
        public int ModelVersionId { get; set; }
        public string EvaluationType { get; set; } = string.Empty; // "accuracy", "precision", "recall", "f1", "custom"
        public double Score { get; set; }
        public string? DetailsJson { get; set; } // JSON con detalles de la evaluación
        public DateTime EvaluatedAt { get; set; } = DateTime.UtcNow;

        // Navegación
        public ModelVersion ModelVersion { get; set; } = null!;
    }
}

