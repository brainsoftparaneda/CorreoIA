using EmailAIReplyAssistant.Models;

namespace EmailAIReplyAssistant.Core.Services
{
    public interface IAIModelService
    {
        Task<List<AIModelModel>> GetModelsAsync(int userId);
        Task<AIModelModel?> GetModelAsync(int userId, string modelId);
        Task<AIModelModel> CreateModelAsync(int userId, CreateModelRequest request);
        Task<AIModelModel> UpdateModelAsync(int userId, string modelId, CreateModelRequest request);
        Task<bool> DeleteModelAsync(int userId, string modelId);
        Task<bool> AddTrainingDataAsync(int userId, TrainingDataRequest request);
        Task<TrainingProgress> StartTrainingAsync(int userId, StartTrainingRequest request);
        Task<TrainingProgress?> GetTrainingProgressAsync(int userId, int modelId);
        Task<ModelMetrics?> EvaluateModelAsync(int userId, string modelId, int versionNumber);
        Task<bool> DeployModelAsync(int userId, string modelId, int versionNumber);
        Task<bool> ArchiveModelAsync(int userId, string modelId);
        Task<string> PredictAsync(int userId, string modelId, EmailMessage email);
        Task<List<ModelVersionModel>> GetModelVersionsAsync(int userId, string modelId);
    }
}

