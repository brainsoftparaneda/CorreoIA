using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Models;

namespace EmailAIReplyAssistant.Core.Services
{
    public class DashboardService : IDashboardService
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<DashboardService> _logger;

        public DashboardService(
            ApplicationDbContext dbContext,
            ILogger<DashboardService> logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        public async Task<DashboardMetrics> GetMetricsAsync(int userId, string period = "week")
        {
            try
            {
                var metrics = new DashboardMetrics();
                var now = DateTime.UtcNow;
                var startDate = period switch
                {
                    "day" => now.Date,
                    "week" => now.AddDays(-7).Date,
                    "month" => now.AddMonths(-1).Date,
                    "year" => now.AddYears(-1).Date,
                    _ => now.AddDays(-7).Date
                };

                // Obtener API Keys del usuario
                var userApiKeys = await _dbContext.ApiKeys
                    .Where(k => k.UserId == userId && k.IsActive)
                    .Select(k => k.Id)
                    .ToListAsync();

                if (!userApiKeys.Any())
                {
                    return metrics; // Retornar métricas vacías si no hay API keys
                }

                // Obtener emails procesados (simulado - necesitarías una tabla de EmailActivity)
                // Por ahora, usaremos datos de ApiKeys y EmailAccounts como proxy
                var totalApiKeys = userApiKeys.Count;
                var totalEmailAccounts = await _dbContext.EmailAccounts
                    .Where(ea => userApiKeys.Contains(ea.ApiKeyId))
                    .CountAsync();

                // Métricas simuladas basadas en uso de API keys
                var apiKeyUsage = await _dbContext.ApiKeys
                    .Where(k => userApiKeys.Contains(k.Id))
                    .Select(k => new
                    {
                        k.CreditsUsed,
                        k.AiSuggestionsUsed,
                        k.LastUsedAt
                    })
                    .ToListAsync();

                metrics.TotalEmailsProcessed = apiKeyUsage.Sum(u => u.CreditsUsed);
                metrics.TotalRepliesGenerated = apiKeyUsage.Sum(u => u.AiSuggestionsUsed);
                
                // Calcular tiempo ahorrado (estimado: 5 minutos por email procesado)
                metrics.TotalTimeSavedHours = (int)Math.Round(metrics.TotalEmailsProcessed * 5.0 / 60.0);

                // Métricas por período
                var recentUsage = apiKeyUsage
                    .Where(u => u.LastUsedAt.HasValue && u.LastUsedAt.Value >= startDate)
                    .ToList();

                metrics.EmailsToday = apiKeyUsage
                    .Where(u => u.LastUsedAt.HasValue && u.LastUsedAt.Value.Date == now.Date)
                    .Sum(u => u.CreditsUsed);

                metrics.EmailsThisWeek = apiKeyUsage
                    .Where(u => u.LastUsedAt.HasValue && u.LastUsedAt.Value >= now.AddDays(-7))
                    .Sum(u => u.CreditsUsed);

                metrics.EmailsThisMonth = apiKeyUsage
                    .Where(u => u.LastUsedAt.HasValue && u.LastUsedAt.Value >= now.AddMonths(-1))
                    .Sum(u => u.CreditsUsed);

                metrics.RepliesToday = apiKeyUsage
                    .Where(u => u.LastUsedAt.HasValue && u.LastUsedAt.Value.Date == now.Date)
                    .Sum(u => u.AiSuggestionsUsed);

                metrics.RepliesThisWeek = apiKeyUsage
                    .Where(u => u.LastUsedAt.HasValue && u.LastUsedAt.Value >= now.AddDays(-7))
                    .Sum(u => u.AiSuggestionsUsed);

                metrics.RepliesThisMonth = apiKeyUsage
                    .Where(u => u.LastUsedAt.HasValue && u.LastUsedAt.Value >= now.AddMonths(-1))
                    .Sum(u => u.AiSuggestionsUsed);

                // Obtener métricas diarias
                metrics.DailyMetrics = await GetDailyMetricsAsync(userId, period == "day" ? 1 : period == "week" ? 7 : 30);

                // Distribuciones (simuladas por ahora)
                metrics.EmailTypeDistribution = await GetEmailTypeDistributionAsync(userId, period);
                metrics.ReplyToneDistribution = await GetReplyToneDistributionAsync(userId, period);

                return metrics;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo métricas del dashboard para usuario {UserId}", userId);
                return new DashboardMetrics();
            }
        }

        public async Task<List<DailyMetric>> GetDailyMetricsAsync(int userId, int days = 30)
        {
            try
            {
                var userApiKeys = await _dbContext.ApiKeys
                    .Where(k => k.UserId == userId && k.IsActive)
                    .Select(k => k.Id)
                    .ToListAsync();

                if (!userApiKeys.Any())
                {
                    return new List<DailyMetric>();
                }

                var startDate = DateTime.UtcNow.AddDays(-days).Date;
                var dailyMetrics = new List<DailyMetric>();

                // Generar métricas diarias (simuladas)
                for (int i = 0; i < days; i++)
                {
                    var date = startDate.AddDays(i);
                    var apiKeys = await _dbContext.ApiKeys
                        .Where(k => userApiKeys.Contains(k.Id) && 
                                   k.LastUsedAt.HasValue && 
                                   k.LastUsedAt.Value.Date == date)
                        .ToListAsync();

                    dailyMetrics.Add(new DailyMetric
                    {
                        Date = date,
                        EmailsProcessed = apiKeys.Sum(k => k.CreditsUsed),
                        RepliesGenerated = apiKeys.Sum(k => k.AiSuggestionsUsed),
                        TimeSavedMinutes = apiKeys.Sum(k => k.CreditsUsed) * 5 // 5 minutos por email
                    });
                }

                return dailyMetrics;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo métricas diarias para usuario {UserId}", userId);
                return new List<DailyMetric>();
            }
        }

        public async Task<List<EmailTypeDistribution>> GetEmailTypeDistributionAsync(int userId, string period = "month")
        {
            // Simulado - en producción, esto vendría de una tabla de EmailActivity
            return new List<EmailTypeDistribution>
            {
                new EmailTypeDistribution { Type = "Consulta", Count = 45, Percentage = 45 },
                new EmailTypeDistribution { Type = "Solicitud", Count = 30, Percentage = 30 },
                new EmailTypeDistribution { Type = "Respuesta", Count = 15, Percentage = 15 },
                new EmailTypeDistribution { Type = "Otros", Count = 10, Percentage = 10 }
            };
        }

        public async Task<List<ReplyToneDistribution>> GetReplyToneDistributionAsync(int userId, string period = "month")
        {
            // Simulado - en producción, esto vendría de una tabla de ReplyActivity
            return new List<ReplyToneDistribution>
            {
                new ReplyToneDistribution { Tone = "Profesional", Count = 60, Percentage = 60 },
                new ReplyToneDistribution { Tone = "Amigable", Count = 25, Percentage = 25 },
                new ReplyToneDistribution { Tone = "Formal", Count = 10, Percentage = 10 },
                new ReplyToneDistribution { Tone = "Casual", Count = 5, Percentage = 5 }
            };
        }
    }
}

