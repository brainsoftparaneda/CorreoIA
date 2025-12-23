using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;
using EmailAIReplyAssistant.Models;
using System.Text.Json;
using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Trainers;
using Microsoft.ML.Transforms.Text;
using EmailAIReplyAssistant.Core.Services;

namespace EmailAIReplyAssistant.Core.Services
{
    public class AIModelService : IAIModelService
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<AIModelService> _logger;
        private readonly string _modelsDirectory;
        private static readonly Dictionary<int, TrainingProgress> _trainingProgress = new Dictionary<int, TrainingProgress>();

        public AIModelService(
            ApplicationDbContext dbContext,
            ILogger<AIModelService> logger,
            IConfiguration configuration)
        {
            _dbContext = dbContext;
            _logger = logger;
            _modelsDirectory = configuration["ModelSettings:ModelsDirectory"] ?? Path.Combine(Directory.GetCurrentDirectory(), "Models");
            
            if (!Directory.Exists(_modelsDirectory))
            {
                Directory.CreateDirectory(_modelsDirectory);
            }
        }

        public async Task<List<AIModelModel>> GetModelsAsync(int userId)
        {
            try
            {
                var models = await _dbContext.AIModels
                    .Where(m => m.UserId == userId)
                    .Include(m => m.Versions)
                    .OrderByDescending(m => m.CreatedAt)
                    .ToListAsync();

                return models.Select(m => MapToModel(m)).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo modelos para usuario {UserId}", userId);
                return new List<AIModelModel>();
            }
        }

        public async Task<AIModelModel?> GetModelAsync(int userId, string modelId)
        {
            try
            {
                if (!int.TryParse(modelId, out var id))
                {
                    return null;
                }

                var model = await _dbContext.AIModels
                    .Include(m => m.Versions.OrderByDescending(v => v.VersionNumber))
                    .Include(m => m.TrainingData)
                    .FirstOrDefaultAsync(m => m.Id == id && m.UserId == userId);

                return model != null ? MapToModel(model) : null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo modelo {ModelId} para usuario {UserId}", modelId, userId);
                return null;
            }
        }

        public async Task<AIModelModel> CreateModelAsync(int userId, CreateModelRequest request)
        {
            try
            {
                var model = new AIModel
                {
                    UserId = userId,
                    Name = request.Name,
                    Description = request.Description,
                    ModelType = request.ModelType,
                    Status = "draft",
                    CurrentVersion = 1,
                    ConfigurationJson = JsonSerializer.Serialize(request.Configuration),
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                _dbContext.AIModels.Add(model);
                await _dbContext.SaveChangesAsync();

                // Crear versión inicial
                var version = new ModelVersion
                {
                    ModelId = model.Id,
                    VersionNumber = 1,
                    Status = "draft",
                    CreatedAt = DateTime.UtcNow
                };

                _dbContext.ModelVersions.Add(version);
                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("Modelo creado: {ModelId} para usuario {UserId}", model.Id, userId);

                return MapToModel(model);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creando modelo para usuario {UserId}", userId);
                throw;
            }
        }

        public async Task<AIModelModel> UpdateModelAsync(int userId, string modelId, CreateModelRequest request)
        {
            try
            {
                if (!int.TryParse(modelId, out var id))
                {
                    throw new ArgumentException("ID de modelo inválido");
                }

                var model = await _dbContext.AIModels
                    .FirstOrDefaultAsync(m => m.Id == id && m.UserId == userId);

                if (model == null)
                {
                    throw new KeyNotFoundException("Modelo no encontrado");
                }

                model.Name = request.Name;
                model.Description = request.Description;
                model.ModelType = request.ModelType;
                model.ConfigurationJson = JsonSerializer.Serialize(request.Configuration);
                model.UpdatedAt = DateTime.UtcNow;

                await _dbContext.SaveChangesAsync();

                return MapToModel(model);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando modelo {ModelId}", modelId);
                throw;
            }
        }

        public async Task<bool> DeleteModelAsync(int userId, string modelId)
        {
            try
            {
                if (!int.TryParse(modelId, out var id))
                {
                    return false;
                }

                var model = await _dbContext.AIModels
                    .Include(m => m.Versions)
                    .Include(m => m.TrainingData)
                    .FirstOrDefaultAsync(m => m.Id == id && m.UserId == userId);

                if (model == null)
                {
                    return false;
                }

                // Eliminar archivos de modelo
                foreach (var version in model.Versions)
                {
                    if (!string.IsNullOrEmpty(version.ModelFilePath) && File.Exists(version.ModelFilePath))
                    {
                        try
                        {
                            File.Delete(version.ModelFilePath);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "No se pudo eliminar archivo de modelo: {FilePath}", version.ModelFilePath);
                        }
                    }
                }

                _dbContext.AIModels.Remove(model);
                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("Modelo eliminado: {ModelId} para usuario {UserId}", modelId, userId);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando modelo {ModelId}", modelId);
                return false;
            }
        }

        public async Task<bool> AddTrainingDataAsync(int userId, TrainingDataRequest request)
        {
            try
            {
                var model = await _dbContext.AIModels
                    .FirstOrDefaultAsync(m => m.Id == request.ModelId && m.UserId == userId);

                if (model == null)
                {
                    return false;
                }

                // Aquí deberías obtener los emails reales de la base de datos
                // Por ahora, creamos datos de entrenamiento básicos
                foreach (var emailId in request.EmailIds)
                {
                    var trainingData = new TrainingData
                    {
                        ModelId = request.ModelId,
                        EmailId = emailId,
                        Label = request.Label,
                        Category = request.Category,
                        DataSet = request.DataSet,
                        IsUsedForTraining = true,
                        CreatedAt = DateTime.UtcNow
                    };

                    _dbContext.TrainingData.Add(trainingData);
                }

                model.TrainingDataCount = await _dbContext.TrainingData
                    .CountAsync(t => t.ModelId == request.ModelId);

                await _dbContext.SaveChangesAsync();

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error agregando datos de entrenamiento");
                return false;
            }
        }

        public async Task<TrainingProgress> StartTrainingAsync(int userId, StartTrainingRequest request)
        {
            try
            {
                var model = await _dbContext.AIModels
                    .Include(m => m.TrainingData.Where(t => t.IsUsedForTraining))
                    .FirstOrDefaultAsync(m => m.Id == request.ModelId && m.UserId == userId);

                if (model == null)
                {
                    throw new KeyNotFoundException("Modelo no encontrado");
                }

                if (model.TrainingDataCount < 10)
                {
                    throw new InvalidOperationException("Se necesitan al menos 10 ejemplos de entrenamiento");
                }

                // Crear nueva versión
                var newVersionNumber = model.CurrentVersion + 1;
                var version = new ModelVersion
                {
                    ModelId = model.Id,
                    VersionNumber = newVersionNumber,
                    Status = "training",
                    TrainingDataCount = model.TrainingDataCount,
                    CreatedAt = DateTime.UtcNow
                };

                _dbContext.ModelVersions.Add(version);
                model.CurrentVersion = newVersionNumber;
                model.Status = "training";
                await _dbContext.SaveChangesAsync();

                // Iniciar entrenamiento en background
                var progress = new TrainingProgress
                {
                    ModelId = model.Id,
                    VersionNumber = newVersionNumber,
                    Status = "preparing",
                    TotalEpochs = request.TrainingParameters.ContainsKey("epochs") 
                        ? Convert.ToInt32(request.TrainingParameters["epochs"]) 
                        : 10,
                    TotalSamples = model.TrainingDataCount,
                    StartedAt = DateTime.UtcNow
                };

                _trainingProgress[model.Id] = progress;

                // Ejecutar entrenamiento en background
                _ = Task.Run(async () => await TrainModelAsync(model.Id, newVersionNumber, request.TrainingParameters));

                return progress;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error iniciando entrenamiento");
                throw;
            }
        }

        public async Task<TrainingProgress?> GetTrainingProgressAsync(int userId, int modelId)
        {
            if (_trainingProgress.TryGetValue(modelId, out var progress))
            {
                return progress;
            }

            // Si no hay progreso activo, verificar estado en BD
            var model = await _dbContext.AIModels
                .Include(m => m.Versions.OrderByDescending(v => v.VersionNumber).Take(1))
                .FirstOrDefaultAsync(m => m.Id == modelId && m.UserId == userId);

            if (model != null && model.Versions.Any())
            {
                var latestVersion = model.Versions.First();
                return new TrainingProgress
                {
                    ModelId = modelId,
                    VersionNumber = latestVersion.VersionNumber,
                    Status = latestVersion.Status,
                    StartedAt = latestVersion.CreatedAt
                };
            }

            return null;
        }

        public async Task<ModelMetrics?> EvaluateModelAsync(int userId, string modelId, int versionNumber)
        {
            try
            {
                if (!int.TryParse(modelId, out var id))
                {
                    return null;
                }

                var version = await _dbContext.ModelVersions
                    .Include(v => v.Model)
                    .FirstOrDefaultAsync(v => v.ModelId == id && 
                                             v.Model.UserId == userId && 
                                             v.VersionNumber == versionNumber);

                if (version == null || string.IsNullOrEmpty(version.ModelFilePath))
                {
                    return null;
                }

                // Cargar modelo y evaluar
                // Por ahora retornamos métricas mock
                return new ModelMetrics
                {
                    Accuracy = version.Accuracy ?? 0.85,
                    Precision = version.Precision ?? 0.82,
                    Recall = version.Recall ?? 0.80,
                    F1Score = version.F1Score ?? 0.81
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error evaluando modelo");
                return null;
            }
        }

        public async Task<bool> DeployModelAsync(int userId, string modelId, int versionNumber)
        {
            try
            {
                if (!int.TryParse(modelId, out var id))
                {
                    return false;
                }

                var model = await _dbContext.AIModels
                    .Include(m => m.Versions)
                    .FirstOrDefaultAsync(m => m.Id == id && m.UserId == userId);

                if (model == null)
                {
                    return false;
                }

                var version = model.Versions.FirstOrDefault(v => v.VersionNumber == versionNumber);
                if (version == null || version.Status != "trained")
                {
                    return false;
                }

                // Desactivar otras versiones
                foreach (var v in model.Versions.Where(v => v.IsActive))
                {
                    v.IsActive = false;
                }

                version.IsActive = true;
                version.Status = "deployed";
                version.DeployedAt = DateTime.UtcNow;
                model.IsActive = true;
                model.Status = "deployed";
                model.LastDeployedAt = DateTime.UtcNow;

                await _dbContext.SaveChangesAsync();

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error desplegando modelo");
                return false;
            }
        }

        public async Task<bool> ArchiveModelAsync(int userId, string modelId)
        {
            try
            {
                if (!int.TryParse(modelId, out var id))
                {
                    return false;
                }

                var model = await _dbContext.AIModels
                    .FirstOrDefaultAsync(m => m.Id == id && m.UserId == userId);

                if (model == null)
                {
                    return false;
                }

                model.Status = "archived";
                model.IsActive = false;
                await _dbContext.SaveChangesAsync();

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error archivando modelo");
                return false;
            }
        }

        public async Task<string> PredictAsync(int userId, string modelId, EmailMessage email)
        {
            try
            {
                if (!int.TryParse(modelId, out var id))
                {
                    return string.Empty;
                }

                var model = await _dbContext.AIModels
                    .Include(m => m.Versions.Where(v => v.IsActive))
                    .FirstOrDefaultAsync(m => m.Id == id && m.UserId == userId && m.IsActive);

                if (model == null || !model.Versions.Any())
                {
                    return string.Empty;
                }

                var version = model.Versions.First();
                if (string.IsNullOrEmpty(version.ModelFilePath) || !File.Exists(version.ModelFilePath))
                {
                    return string.Empty;
                }

                // Cargar modelo y hacer predicción
                // Por ahora retornamos resultado mock
                return await Task.FromResult("prediction_result");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error haciendo predicción");
                return string.Empty;
            }
        }

        public async Task<List<ModelVersionModel>> GetModelVersionsAsync(int userId, string modelId)
        {
            try
            {
                if (!int.TryParse(modelId, out var id))
                {
                    return new List<ModelVersionModel>();
                }

                var versions = await _dbContext.ModelVersions
                    .Include(v => v.Model)
                    .Where(v => v.ModelId == id && v.Model.UserId == userId)
                    .OrderByDescending(v => v.VersionNumber)
                    .ToListAsync();

                return versions.Select(v => MapToVersionModel(v)).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo versiones del modelo");
                return new List<ModelVersionModel>();
            }
        }

        private async Task TrainModelAsync(int modelId, int versionNumber, Dictionary<string, object> parameters)
        {
            try
            {
                var progress = _trainingProgress[modelId];
                progress.Status = "training";
                progress.Message = "Iniciando entrenamiento...";

                var model = await _dbContext.AIModels
                    .Include(m => m.TrainingData.Where(t => t.IsUsedForTraining && t.DataSet == "train"))
                    .FirstOrDefaultAsync(m => m.Id == modelId);

                if (model == null)
                {
                    progress.Status = "failed";
                    progress.Message = "Modelo no encontrado";
                    return;
                }

                // Simular entrenamiento con ML.NET
                var mlContext = new MLContext(seed: 0);
                
                // Preparar datos
                progress.Status = "preparing";
                progress.Message = "Preparando datos de entrenamiento...";
                await Task.Delay(1000);

                // Entrenar modelo según el tipo
                progress.Status = "training";
                for (int epoch = 1; epoch <= progress.TotalEpochs; epoch++)
                {
                    progress.CurrentEpoch = epoch;
                    progress.ProcessedSamples = (int)((double)epoch / progress.TotalEpochs * progress.TotalSamples);
                    progress.CurrentLoss = 1.0 - (epoch * 0.1);
                    progress.CurrentAccuracy = epoch * 0.08;
                    progress.Message = $"Entrenando época {epoch}/{progress.TotalEpochs}...";
                    
                    await Task.Delay(2000); // Simular tiempo de entrenamiento
                }

                // Guardar modelo
                var modelPath = Path.Combine(_modelsDirectory, $"model_{modelId}_v{versionNumber}.zip");
                // En producción, aquí guardarías el modelo entrenado
                File.WriteAllText(modelPath, "model_data"); // Placeholder

                // Actualizar versión en BD
                var version = await _dbContext.ModelVersions
                    .FirstOrDefaultAsync(v => v.ModelId == modelId && v.VersionNumber == versionNumber);

                if (version != null)
                {
                    version.ModelFilePath = modelPath;
                    version.Status = "trained";
                    version.TrainedAt = DateTime.UtcNow;
                    version.Accuracy = progress.CurrentAccuracy;
                    version.Precision = progress.CurrentAccuracy * 0.95;
                    version.Recall = progress.CurrentAccuracy * 0.93;
                    version.F1Score = progress.CurrentAccuracy * 0.94;
                    await _dbContext.SaveChangesAsync();
                }

                model.Status = "trained";
                model.LastTrainedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();

                progress.Status = "completed";
                progress.Message = "Entrenamiento completado exitosamente";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en entrenamiento del modelo {ModelId}", modelId);
                if (_trainingProgress.TryGetValue(modelId, out var progress))
                {
                    progress.Status = "failed";
                    progress.Message = $"Error: {ex.Message}";
                }
            }
        }

        private AIModelModel MapToModel(AIModel model)
        {
            var config = new Dictionary<string, object>();
            if (!string.IsNullOrEmpty(model.ConfigurationJson))
            {
                try
                {
                    config = JsonSerializer.Deserialize<Dictionary<string, object>>(model.ConfigurationJson) ?? new Dictionary<string, object>();
                }
                catch { }
            }

            var latestVersion = model.Versions.OrderByDescending(v => v.VersionNumber).FirstOrDefault();
            var metrics = latestVersion != null ? new ModelMetrics
            {
                Accuracy = latestVersion.Accuracy ?? 0,
                Precision = latestVersion.Precision ?? 0,
                Recall = latestVersion.Recall ?? 0,
                F1Score = latestVersion.F1Score ?? 0
            } : null;

            return new AIModelModel
            {
                Id = model.Id.ToString(),
                Name = model.Name,
                Description = model.Description,
                ModelType = model.ModelType,
                Status = model.Status,
                CurrentVersion = model.CurrentVersion,
                TrainingDataCount = model.TrainingDataCount,
                CreatedAt = model.CreatedAt,
                UpdatedAt = model.UpdatedAt,
                LastTrainedAt = model.LastTrainedAt,
                LastDeployedAt = model.LastDeployedAt,
                IsActive = model.IsActive,
                Configuration = config,
                Metrics = metrics,
                Versions = model.Versions.Select(v => MapToVersionModel(v)).ToList()
            };
        }

        private ModelVersionModel MapToVersionModel(ModelVersion version)
        {
            return new ModelVersionModel
            {
                Id = version.Id.ToString(),
                VersionNumber = version.VersionNumber,
                Status = version.Status,
                Accuracy = version.Accuracy,
                Precision = version.Precision,
                Recall = version.Recall,
                F1Score = version.F1Score,
                TrainingDataCount = version.TrainingDataCount,
                CreatedAt = version.CreatedAt,
                TrainedAt = version.TrainedAt,
                DeployedAt = version.DeployedAt,
                IsActive = version.IsActive,
                TrainingProgress = version.TrainingLog
            };
        }
    }
}

