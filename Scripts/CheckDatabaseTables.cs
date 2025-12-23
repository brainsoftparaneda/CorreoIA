using Microsoft.EntityFrameworkCore;
using EmailAIReplyAssistant.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NLog;
using NLog.Web;
using Pomelo.EntityFrameworkCore.MySql.Infrastructure;

namespace EmailAIReplyAssistant.Scripts
{
    public class CheckDatabaseTables
    {
        public static async Task Main(string[] args)
        {
            var logger = NLog.LogManager.Setup()
                .LoadConfigurationFromFile(Path.Combine(Directory.GetCurrentDirectory(), "nlog.config"))
                .GetCurrentClassLogger();

            try
            {
                var configuration = new ConfigurationBuilder()
                    .SetBasePath(Directory.GetCurrentDirectory())
                    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
                    .Build();

                var connectionString = configuration.GetConnectionString("DefaultConnection");

                var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>();
                optionsBuilder.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString), mysqlOptions =>
                {
                    mysqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 3,
                        maxRetryDelay: TimeSpan.FromSeconds(5),
                        errorNumbersToAdd: null);
                    mysqlOptions.CommandTimeout(120);
                });

                using var dbContext = new ApplicationDbContext(optionsBuilder.Options);

                logger.Info("Verificando tablas en la base de datos...");

                // Lista de tablas esperadas según los DbSets en ApplicationDbContext
                var expectedTables = new List<string>
                {
                    "ApiKeys",
                    "Customers",
                    "Purchases",
                    "EmailAccounts",
                    "DeviceTokens",
                    "UserSessions",
                    "Users",
                    "AutomationRules",
                    "AIModels",
                    "ModelVersions",
                    "TrainingData",
                    "ModelEvaluations",
                    "Subscriptions",
                    "Invoices",
                    "InvoiceLineItems",
                    "PaymentMethods",
                    "AnalyticsEvents",
                    "AnalyticsMetrics",
                    "AnalyticsAlerts",
                    "Templates",
                    "TemplateCategories",
                    "SharedTemplates",
                    "Integrations",
                    "IntegrationLogs",
                    "Webhooks",
                    "Notifications",
                    "NotificationPreferences",
                    "ScheduledNotifications"
                };

                var existingTables = new List<string>();
                var missingTables = new List<string>();

                foreach (var tableName in expectedTables)
                {
                    try
                    {
                        var tableExists = await dbContext.Database.ExecuteSqlRawAsync(
                            $"SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = '{tableName}' LIMIT 1");

                        // Verificar si la tabla existe consultando directamente
                        var result = await dbContext.Database.SqlQueryRaw<int>(
                            $"SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = '{tableName}'")
                            .FirstOrDefaultAsync();

                        if (result > 0)
                        {
                            existingTables.Add(tableName);
                            logger.Info($"✓ Tabla '{tableName}' existe");
                        }
                        else
                        {
                            missingTables.Add(tableName);
                            logger.Warn($"✗ Tabla '{tableName}' NO existe");
                        }
                    }
                    catch (Exception ex)
                    {
                        logger.Error(ex, $"Error verificando tabla '{tableName}'");
                        missingTables.Add(tableName);
                    }
                }

                logger.Info($"\nResumen:");
                logger.Info($"Tablas existentes: {existingTables.Count}/{expectedTables.Count}");
                logger.Info($"Tablas faltantes: {missingTables.Count}");

                if (missingTables.Any())
                {
                    logger.Warn("\nTablas faltantes:");
                    foreach (var table in missingTables)
                    {
                        logger.Warn($"  - {table}");
                    }
                    logger.Info("\nEjecuta 'dotnet ef database update' para crear las tablas faltantes.");
                }
                else
                {
                    logger.Info("\n✓ Todas las tablas están creadas correctamente.");
                }
            }
            catch (Exception ex)
            {
                logger.Error(ex, "Error verificando tablas");
                throw;
            }
            finally
            {
                NLog.LogManager.Shutdown();
            }
        }
    }
}

