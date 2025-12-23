using Microsoft.EntityFrameworkCore;
using EmailAIReplyAssistant.Data;
using Microsoft.Extensions.Configuration;
using Pomelo.EntityFrameworkCore.MySql.Infrastructure;

namespace EmailAIReplyAssistant.Scripts
{
    public class VerifyTables
    {
        public static async Task RunAsync()
        {
            var configuration = new ConfigurationBuilder()
                .SetBasePath(Directory.GetCurrentDirectory())
                .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
                .Build();

            var connectionString = configuration.GetConnectionString("DefaultConnection");

            var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>();
            
            try
            {
                var serverVersion = ServerVersion.AutoDetect(connectionString);
                optionsBuilder.UseMySql(connectionString, serverVersion, mysqlOptions =>
                {
                    mysqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 3,
                        maxRetryDelay: TimeSpan.FromSeconds(5),
                        errorNumbersToAdd: null);
                    mysqlOptions.CommandTimeout(120);
                });
            }
            catch
            {
                optionsBuilder.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 21)), mysqlOptions =>
                {
                    mysqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 3,
                        maxRetryDelay: TimeSpan.FromSeconds(5),
                        errorNumbersToAdd: null);
                    mysqlOptions.CommandTimeout(120);
                });
            }

            using var dbContext = new ApplicationDbContext(optionsBuilder.Options);

            Console.WriteLine("Verificando tablas en la base de datos...\n");

            var expectedTables = new List<string>
            {
                "ApiKeys", "Customers", "Purchases", "EmailAccounts", "DeviceTokens",
                "UserSessions", "Users", "AutomationRules", "AIModels", "ModelVersions",
                "TrainingData", "ModelEvaluations", "Subscriptions", "Invoices",
                "InvoiceLineItems", "PaymentMethods", "AnalyticsEvents", "AnalyticsMetrics",
                "AnalyticsAlerts", "Templates", "TemplateCategories", "SharedTemplates",
                "Integrations", "IntegrationLogs", "Webhooks", "Notifications",
                "NotificationPreferences", "ScheduledNotifications"
            };

            var existingTables = new List<string>();
            var missingTables = new List<string>();

            foreach (var tableName in expectedTables)
            {
                try
                {
                    var sql = $"SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = '{tableName}'";
                    var result = await dbContext.Database.SqlQueryRaw<int>(sql).FirstOrDefaultAsync();
                    
                    if (result > 0)
                    {
                        existingTables.Add(tableName);
                        Console.WriteLine($"✓ {tableName}");
                    }
                    else
                    {
                        missingTables.Add(tableName);
                        Console.WriteLine($"✗ {tableName} - FALTA");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"✗ {tableName} - ERROR: {ex.Message}");
                    missingTables.Add(tableName);
                }
            }

            Console.WriteLine($"\nResumen: {existingTables.Count}/{expectedTables.Count} tablas existen");
            
            if (missingTables.Any())
            {
                Console.WriteLine($"\nTablas faltantes ({missingTables.Count}):");
                foreach (var table in missingTables)
                {
                    Console.WriteLine($"  - {table}");
                }
                Console.WriteLine("\nEjecuta 'dotnet ef database update' para crear las tablas faltantes.");
            }
            else
            {
                Console.WriteLine("\n✓ Todas las tablas están creadas correctamente.");
            }
        }
    }
}

