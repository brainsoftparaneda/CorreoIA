using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;
using EmailAIReplyAssistant.Models;
using System.Text.Json;
using System.Text;
using DataAlert = EmailAIReplyAssistant.Data.Models.AnalyticsAlert;
using ModelAlert = EmailAIReplyAssistant.Models.AnalyticsAlert;

namespace EmailAIReplyAssistant.Core.Services
{
    public class AnalyticsService : IAnalyticsService
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<AnalyticsService> _logger;

        public AnalyticsService(
            ApplicationDbContext dbContext,
            ILogger<AnalyticsService> logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        public async Task<AnalyticsDashboardModel> GetDashboardDataAsync(int userId, AnalyticsFilter filter)
        {
            try
            {
                var dashboard = new AnalyticsDashboardModel();

                // Email Volume
                dashboard.EmailVolume = await GetTimeSeriesDataAsync(userId, "emails_processed", filter);

                // Reply Generation
                dashboard.ReplyGeneration = await GetTimeSeriesDataAsync(userId, "replies_generated", filter);

                // Time Saved
                dashboard.TimeSaved = await GetTimeSeriesDataAsync(userId, "time_saved", filter);

                // Email Distribution
                dashboard.EmailDistribution = await GetDistributionDataAsync(userId, "email_by_category", filter);

                // Reply Tone Distribution
                dashboard.ReplyToneDistribution = await GetDistributionDataAsync(userId, "reply_tone", filter);

                // Productivity Metrics
                dashboard.Productivity = await GetProductivityMetricsAsync(userId, filter);

                // Automation Metrics
                dashboard.Automation = await GetAutomationMetricsAsync(userId, filter);

                // AI Metrics
                dashboard.AI = await GetAIMetricsAsync(userId, filter);

                return dashboard;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo datos del dashboard");
                return new AnalyticsDashboardModel();
            }
        }

        public async Task<TimeSeriesData> GetTimeSeriesDataAsync(int userId, string metricName, AnalyticsFilter filter)
        {
            try
            {
                var query = _dbContext.AnalyticsMetrics
                    .Where(m => m.UserId == userId && m.MetricName == metricName);

                if (filter.StartDate.HasValue)
                {
                    query = query.Where(m => m.Date >= filter.StartDate.Value);
                }
                if (filter.EndDate.HasValue)
                {
                    query = query.Where(m => m.Date <= filter.EndDate.Value);
                }

                var metrics = await query
                    .OrderBy(m => m.Date)
                    .ToListAsync();

                var result = new TimeSeriesData
                {
                    Labels = metrics.Select(m => m.Date).ToList(),
                    Values = metrics.Select(m => m.Value).ToList(),
                    Unit = metrics.FirstOrDefault()?.Unit ?? "count"
                };

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo datos de serie temporal");
                return new TimeSeriesData();
            }
        }

        public async Task<DistributionData> GetDistributionDataAsync(int userId, string metricName, AnalyticsFilter filter)
        {
            try
            {
                var query = _dbContext.AnalyticsMetrics
                    .Where(m => m.UserId == userId && m.MetricName == metricName);

                if (filter.StartDate.HasValue)
                {
                    query = query.Where(m => m.Date >= filter.StartDate.Value);
                }
                if (filter.EndDate.HasValue)
                {
                    query = query.Where(m => m.Date <= filter.EndDate.Value);
                }

                var metrics = await query.ToListAsync();

                var items = metrics
                    .SelectMany(m => 
                    {
                        var dims = !string.IsNullOrEmpty(m.DimensionsJson)
                            ? JsonSerializer.Deserialize<Dictionary<string, object>>(m.DimensionsJson) ?? new Dictionary<string, object>()
                            : m.Dimensions;
                        
                        var category = dims.ContainsKey("category") ? dims["category"]?.ToString() ?? "unknown" : "unknown";
                        return new[] { new { Category = category, Value = m.Value } };
                    })
                    .ToList();

                var grouped = items
                    .GroupBy(x => x.Category)
                    .Select(g => new { Label = g.Key, Value = g.Sum(x => x.Value) })
                    .ToList();

                return new DistributionData
                {
                    Labels = grouped.Select(g => g.Label).ToList(),
                    Values = grouped.Select(g => g.Value).ToList()
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo datos de distribución");
                return new DistributionData();
            }
        }

        public async Task<List<TrendData>> GetTrendsAsync(int userId, AnalyticsFilter filter)
        {
            try
            {
                var trends = new List<TrendData>();

                // Calcular tendencias para métricas clave
                var metrics = new[] { "emails_processed", "replies_generated", "time_saved" };

                foreach (var metric in metrics)
                {
                    var currentPeriod = await GetTimeSeriesDataAsync(userId, metric, filter);
                    var previousFilter = new AnalyticsFilter
                    {
                        StartDate = filter.StartDate?.AddDays(-(filter.EndDate?.Subtract(filter.StartDate ?? DateTime.UtcNow).Days ?? 30)),
                        EndDate = filter.StartDate
                    };
                    var previousPeriod = await GetTimeSeriesDataAsync(userId, metric, previousFilter);

                    var currentValue = currentPeriod.Values.Sum();
                    var previousValue = previousPeriod.Values.Sum();
                    var change = currentValue - previousValue;
                    var changePercent = previousValue != 0 ? (change / previousValue) * 100 : 0;

                    trends.Add(new TrendData
                    {
                        Metric = metric,
                        CurrentValue = currentValue,
                        PreviousValue = previousValue,
                        ChangePercent = changePercent,
                        Trend = changePercent > 5 ? "up" : changePercent < -5 ? "down" : "stable"
                    });
                }

                return trends;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo tendencias");
                return new List<TrendData>();
            }
        }

        public async Task<List<ComparisonResult>> ComparePeriodsAsync(int userId, ComparisonRequest request)
        {
            try
            {
                var results = new List<ComparisonResult>();
                var metrics = new[] { "emails_processed", "replies_generated", "time_saved" };

                foreach (var metric in metrics)
                {
                    var period1Filter = new AnalyticsFilter
                    {
                        StartDate = request.Period1Start,
                        EndDate = request.Period1End
                    };
                    var period2Filter = new AnalyticsFilter
                    {
                        StartDate = request.Period2Start,
                        EndDate = request.Period2End
                    };

                    var period1Data = await GetTimeSeriesDataAsync(userId, metric, period1Filter);
                    var period2Data = await GetTimeSeriesDataAsync(userId, metric, period2Filter);

                    var period1Value = period1Data.Values.Sum();
                    var period2Value = period2Data.Values.Sum();
                    var change = period2Value - period1Value;
                    var changePercent = period1Value != 0 ? (change / period1Value) * 100 : 0;

                    results.Add(new ComparisonResult
                    {
                        Metric = metric,
                        Period1Value = period1Value,
                        Period2Value = period2Value,
                        Change = change,
                        ChangePercent = changePercent,
                        Trend = changePercent > 0 ? "up" : changePercent < 0 ? "down" : "stable"
                    });
                }

                return results;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error comparando períodos");
                return new List<ComparisonResult>();
            }
        }

        public async Task<byte[]> ExportDataAsync(int userId, ExportRequest request)
        {
            try
            {
                if (request.Format == "csv")
                {
                    return await ExportToCsvAsync(userId, request);
                }
                else if (request.Format == "pdf")
                {
                    return await ExportToPdfAsync(userId, request);
                }

                throw new NotSupportedException($"Formato no soportado: {request.Format}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error exportando datos");
                throw;
            }
        }

        public async Task TrackEventAsync(int userId, string eventType, string category, Dictionary<string, object>? metadata = null)
        {
            try
            {
                var analyticsEvent = new AnalyticsEvent
                {
                    UserId = userId,
                    EventType = eventType,
                    Category = category,
                    Timestamp = DateTime.UtcNow,
                    Metadata = metadata ?? new Dictionary<string, object>(),
                    MetadataJson = metadata != null ? JsonSerializer.Serialize(metadata) : null,
                    Success = true
                };

                _dbContext.AnalyticsEvents.Add(analyticsEvent);
                await _dbContext.SaveChangesAsync();

                // Actualizar métricas agregadas
                await UpdateAggregatedMetricsAsync(userId, eventType, category);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error registrando evento de analítica");
            }
        }

        public async Task<List<ModelAlert>> GetAlertsAsync(int userId)
        {
            try
            {
                var alerts = await _dbContext.AnalyticsAlerts
                    .Where(a => a.UserId == userId && a.IsActive)
                    .OrderByDescending(a => a.CreatedAt)
                    .ToListAsync();

                return alerts.Select(a => MapToAlertModel(a)).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo alertas");
                return new List<ModelAlert>();
            }
        }

        public async Task<ModelAlert> CreateAlertAsync(int userId, ModelAlert alert)
        {
            try
            {
                var alertEntity = new DataAlert
                {
                    UserId = userId,
                    AlertType = alert.AlertType,
                    MetricName = alert.MetricName,
                    Condition = alert.Condition,
                    Threshold = alert.Threshold,
                    IsActive = true,
                    NotificationEmail = alert.NotificationEmail,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                _dbContext.AnalyticsAlerts.Add(alertEntity);
                await _dbContext.SaveChangesAsync();

                return MapToAlertModel(alertEntity);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creando alerta");
                throw;
            }
        }

        public async Task<bool> UpdateAlertAsync(int userId, int alertId, ModelAlert alert)
        {
            try
            {
                var alertEntity = await _dbContext.AnalyticsAlerts
                    .FirstOrDefaultAsync(a => a.Id == alertId && a.UserId == userId);

                if (alertEntity == null)
                {
                    return false;
                }

                alertEntity.AlertType = alert.AlertType;
                alertEntity.MetricName = alert.MetricName;
                alertEntity.Condition = alert.Condition;
                alertEntity.Threshold = alert.Threshold;
                alertEntity.IsActive = alert.IsActive;
                alertEntity.NotificationEmail = alert.NotificationEmail;
                alertEntity.UpdatedAt = DateTime.UtcNow;

                await _dbContext.SaveChangesAsync();
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando alerta");
                return false;
            }
        }

        public async Task<bool> DeleteAlertAsync(int userId, int alertId)
        {
            try
            {
                var alertEntity = await _dbContext.AnalyticsAlerts
                    .FirstOrDefaultAsync(a => a.Id == alertId && a.UserId == userId);

                if (alertEntity == null)
                {
                    return false;
                }

                _dbContext.AnalyticsAlerts.Remove(alertEntity);
                await _dbContext.SaveChangesAsync();
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando alerta");
                return false;
            }
        }

        public async Task CheckAlertsAsync(int userId)
        {
            try
            {
                var alerts = await _dbContext.AnalyticsAlerts
                    .Where(a => a.UserId == userId && a.IsActive)
                    .ToListAsync();

                foreach (var alert in alerts)
                {
                    var metric = await _dbContext.AnalyticsMetrics
                        .Where(m => m.UserId == userId && m.MetricName == alert.MetricName)
                        .OrderByDescending(m => m.Date)
                        .FirstOrDefaultAsync();

                    if (metric != null)
                    {
                        var shouldTrigger = alert.Condition switch
                        {
                            "greater_than" => metric.Value > alert.Threshold,
                            "less_than" => metric.Value < alert.Threshold,
                            "equals" => metric.Value == alert.Threshold,
                            _ => false
                        };

                        if (shouldTrigger)
                        {
                            alert.LastTriggeredAt = DateTime.UtcNow;
                            alert.TriggerCount++;
                            await _dbContext.SaveChangesAsync();

                            // Enviar notificación (implementar servicio de notificaciones)
                            _logger.LogInformation("Alerta activada para usuario {UserId}, métrica {MetricName}", userId, alert.MetricName);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error verificando alertas");
            }
        }

        private async Task<ProductivityMetrics> GetProductivityMetricsAsync(int userId, AnalyticsFilter filter)
        {
            var emailsProcessed = await GetMetricSumAsync(userId, "emails_processed", filter);
            var repliesGenerated = await GetMetricSumAsync(userId, "replies_generated", filter);
            var timeSavedSeconds = await GetMetricSumAsync(userId, "time_saved", filter);

            return new ProductivityMetrics
            {
                TotalEmailsProcessed = (int)emailsProcessed,
                TotalRepliesGenerated = (int)repliesGenerated,
                TotalTimeSaved = TimeSpan.FromSeconds((double)timeSavedSeconds),
                AverageReplyTime = repliesGenerated > 0 ? TimeSpan.FromSeconds((double)(timeSavedSeconds / repliesGenerated)) : TimeSpan.Zero,
                ProductivityScore = CalculateProductivityScore(emailsProcessed, repliesGenerated, timeSavedSeconds),
                Trends = await GetTrendsAsync(userId, filter)
            };
        }

        private async Task<AutomationMetrics> GetAutomationMetricsAsync(int userId, AnalyticsFilter filter)
        {
            var rulesExecuted = await GetMetricSumAsync(userId, "rules_executed", filter);
            var rulesSuccessful = await GetMetricSumAsync(userId, "rules_successful", filter);
            var rulesFailed = await GetMetricSumAsync(userId, "rules_failed", filter);

            return new AutomationMetrics
            {
                TotalRulesActive = await _dbContext.AutomationRules.CountAsync(r => r.UserId == userId && r.IsActive),
                TotalRulesExecuted = (int)rulesExecuted,
                SuccessfulExecutions = (int)rulesSuccessful,
                FailedExecutions = (int)rulesFailed,
                SuccessRate = rulesExecuted > 0 ? (rulesSuccessful / rulesExecuted) * 100 : 0,
                TopRules = await GetTopRulesAsync(userId, filter)
            };
        }

        private async Task<AIMetrics> GetAIMetricsAsync(int userId, AnalyticsFilter filter)
        {
            var models = await _dbContext.AIModels
                .Where(m => m.UserId == userId)
                .Include(m => m.Versions.Where(v => v.IsActive))
                .ToListAsync();

            var totalPredictions = await GetMetricSumAsync(userId, "ai_predictions", filter);
            var avgAccuracy = models.Any() 
                ? models.Average(m => m.Versions.FirstOrDefault()?.Accuracy ?? 0) 
                : 0;

            return new AIMetrics
            {
                TotalModelsTrained = models.Count,
                TotalPredictions = (int)totalPredictions,
                AverageAccuracy = (decimal)avgAccuracy,
                TopModels = await GetTopModelsAsync(userId)
            };
        }

        private async Task<decimal> GetMetricSumAsync(int userId, string metricName, AnalyticsFilter filter)
        {
            var query = _dbContext.AnalyticsMetrics
                .Where(m => m.UserId == userId && m.MetricName == metricName);

            if (filter.StartDate.HasValue)
            {
                query = query.Where(m => m.Date >= filter.StartDate.Value);
            }
            if (filter.EndDate.HasValue)
            {
                query = query.Where(m => m.Date <= filter.EndDate.Value);
            }

            return await query.SumAsync(m => m.Value);
        }

        private decimal CalculateProductivityScore(decimal emails, decimal replies, decimal timeSaved)
        {
            // Score basado en emails procesados, respuestas generadas y tiempo ahorrado
            var emailScore = Math.Min(emails / 100, 1) * 30;
            var replyScore = Math.Min(replies / 50, 1) * 40;
            var timeScore = Math.Min(timeSaved / 3600, 1) * 30; // Normalizar a horas
            return emailScore + replyScore + timeScore;
        }

        private async Task<List<RulePerformanceData>> GetTopRulesAsync(int userId, AnalyticsFilter filter)
        {
            var rules = await _dbContext.AutomationRules
                .Where(r => r.UserId == userId && r.IsActive)
                .OrderByDescending(r => r.ExecutionCount)
                .Take(5)
                .ToListAsync();

            return rules.Select(r => new RulePerformanceData
            {
                RuleId = r.Id.ToString(),
                RuleName = r.Name,
                ExecutionCount = r.ExecutionCount,
                SuccessCount = r.SuccessCount,
                SuccessRate = r.ExecutionCount > 0 ? (r.SuccessCount / (decimal)r.ExecutionCount) * 100 : 0
            }).ToList();
        }

        private async Task<List<ModelPerformanceData>> GetTopModelsAsync(int userId)
        {
            var models = await _dbContext.AIModels
                .Where(m => m.UserId == userId)
                .Include(m => m.Versions.Where(v => v.IsActive))
                .ToListAsync();

            var orderedModels = models
                .OrderByDescending(m => 
                {
                    var firstVersion = m.Versions.FirstOrDefault();
                    return firstVersion != null ? firstVersion.Accuracy : 0.0;
                })
                .Take(5)
                .ToList();

            return orderedModels.Select(m => 
            {
                var firstVersion = m.Versions.FirstOrDefault();
                return new ModelPerformanceData
                {
                    ModelId = m.Id.ToString(),
                    ModelName = m.Name,
                    Accuracy = firstVersion?.Accuracy != null ? (decimal)firstVersion.Accuracy.Value : 0,
                    PredictionCount = 0 // Implementar contador de predicciones
                };
            }).ToList();
        }

        private async Task UpdateAggregatedMetricsAsync(int userId, string eventType, string category)
        {
            try
            {
                var today = DateTime.UtcNow.Date;
                var metricName = eventType switch
                {
                    "email_received" => "emails_processed",
                    "reply_generated" => "replies_generated",
                    "rule_executed" => "rules_executed",
                    _ => eventType
                };

                var metric = await _dbContext.AnalyticsMetrics
                    .FirstOrDefaultAsync(m => m.UserId == userId && 
                                             m.MetricName == metricName && 
                                             m.Date == today &&
                                             m.Period == "daily");

                if (metric == null)
                {
                    metric = new AnalyticsMetric
                    {
                        UserId = userId,
                        MetricName = metricName,
                        Date = today,
                        Period = "daily",
                        Value = 1,
                        Unit = "count",
                        CreatedAt = DateTime.UtcNow
                    };
                    _dbContext.AnalyticsMetrics.Add(metric);
                }
                else
                {
                    metric.Value += 1;
                }

                await _dbContext.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error actualizando métricas agregadas");
            }
        }

        private async Task<byte[]> ExportToCsvAsync(int userId, ExportRequest request)
        {
            var csv = new StringBuilder();
            csv.AppendLine("Date,Metric,Value,Unit");

            var query = _dbContext.AnalyticsMetrics.Where(m => m.UserId == userId);

            if (request.Filter?.StartDate.HasValue == true)
            {
                query = query.Where(m => m.Date >= request.Filter.StartDate.Value);
            }
            if (request.Filter?.EndDate.HasValue == true)
            {
                query = query.Where(m => m.Date <= request.Filter.EndDate.Value);
            }

            var metrics = await query.OrderBy(m => m.Date).ThenBy(m => m.MetricName).ToListAsync();

            foreach (var metric in metrics)
            {
                csv.AppendLine($"{metric.Date:yyyy-MM-dd},{metric.MetricName},{metric.Value},{metric.Unit ?? ""}");
            }

            return Encoding.UTF8.GetBytes(csv.ToString());
        }

        private async Task<byte[]> ExportToPdfAsync(int userId, ExportRequest request)
        {
            // Implementación básica de PDF (requiere iTextSharp)
            // Por ahora retornar CSV como PDF placeholder
            var csvData = await ExportToCsvAsync(userId, request);
            return csvData;
        }

        private ModelAlert MapToAlertModel(DataAlert alert)
        {
            return new ModelAlert
            {
                Id = alert.Id,
                AlertType = alert.AlertType,
                MetricName = alert.MetricName,
                Condition = alert.Condition,
                Threshold = alert.Threshold,
                IsActive = alert.IsActive,
                LastTriggeredAt = alert.LastTriggeredAt,
                TriggerCount = alert.TriggerCount,
                NotificationEmail = alert.NotificationEmail
            };
        }
    }
}

