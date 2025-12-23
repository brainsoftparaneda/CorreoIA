using Microsoft.EntityFrameworkCore;
using EmailAIReplyAssistant.Data.Models;
using EmailAccountEntity = EmailAIReplyAssistant.Data.Models.EmailAccount;
using DataAnalyticsAlert = EmailAIReplyAssistant.Data.Models.AnalyticsAlert;

namespace EmailAIReplyAssistant.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<ApiKey> ApiKeys { get; set; }
        public DbSet<Customer> Customers { get; set; }
        public DbSet<Purchase> Purchases { get; set; }
        public DbSet<EmailAccountEntity> EmailAccounts { get; set; }
        public DbSet<DeviceToken> DeviceTokens { get; set; }
        public DbSet<UserSession> UserSessions { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<AutomationRule> AutomationRules { get; set; }
        public DbSet<AIModel> AIModels { get; set; }
        public DbSet<ModelVersion> ModelVersions { get; set; }
        public DbSet<TrainingData> TrainingData { get; set; }
        public DbSet<ModelEvaluation> ModelEvaluations { get; set; }
        public DbSet<Subscription> Subscriptions { get; set; }
        public DbSet<Invoice> Invoices { get; set; }
        public DbSet<InvoiceLineItem> InvoiceLineItems { get; set; }
        public DbSet<PaymentMethod> PaymentMethods { get; set; }
        public DbSet<AnalyticsEvent> AnalyticsEvents { get; set; }
        public DbSet<AnalyticsMetric> AnalyticsMetrics { get; set; }
        public DbSet<DataAnalyticsAlert> AnalyticsAlerts { get; set; }
        public DbSet<Template> Templates { get; set; }
        public DbSet<TemplateCategory> TemplateCategories { get; set; }
        public DbSet<SharedTemplate> SharedTemplates { get; set; }
        public DbSet<Integration> Integrations { get; set; }
        public DbSet<IntegrationLog> IntegrationLogs { get; set; }
        public DbSet<Webhook> Webhooks { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<NotificationPreference> NotificationPreferences { get; set; }
        public DbSet<ScheduledNotification> ScheduledNotifications { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Configuración de ApiKey
            modelBuilder.Entity<ApiKey>(entity =>
            {
                entity.ToTable("ApiKeys");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.Key).IsUnique();
                entity.HasIndex(e => e.CustomerId);
                entity.HasIndex(e => e.UserId);
                entity.HasIndex(e => e.Email);
                
                entity.Property(e => e.Key).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Email).IsRequired().HasMaxLength(255);
                entity.Property(e => e.KeyType).IsRequired().HasMaxLength(50);
                
                entity.HasOne(e => e.Customer)
                    .WithMany(c => c.ApiKeys)
                    .HasForeignKey(e => e.CustomerId)
                    .OnDelete(DeleteBehavior.SetNull);
                
                entity.HasOne(e => e.User)
                    .WithMany(u => u.ApiKeys)
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.SetNull);
                
                // Ignorar explícitamente cualquier shadow property UserId1 que pueda existir
                entity.Ignore("UserId1");
                
                // Ignorar explícitamente cualquier shadow property UserId1 que pueda existir
                entity.Ignore("UserId1");
            });

            // Configuración de Customer
            modelBuilder.Entity<Customer>(entity =>
            {
                entity.ToTable("Customers");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.Email).IsUnique();
                
                entity.Property(e => e.Email).IsRequired().HasMaxLength(255);
                entity.Property(e => e.Name).HasMaxLength(255);
                entity.Property(e => e.Company).HasMaxLength(255);
                entity.Property(e => e.Phone).HasMaxLength(50);
            });

            // Configuración de Purchase
            modelBuilder.Entity<Purchase>(entity =>
            {
                entity.ToTable("Purchases");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.CustomerId);
                entity.HasIndex(e => e.ApiKeyId);
                
                entity.Property(e => e.PlanType).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Currency).HasMaxLength(10).HasDefaultValue("USD");
                entity.Property(e => e.PaymentStatus).IsRequired().HasMaxLength(50).HasDefaultValue("pending");
                entity.Property(e => e.PaymentMethod).HasMaxLength(50);
                entity.Property(e => e.TransactionId).HasMaxLength(255);
                
                entity.HasOne(e => e.Customer)
                    .WithMany(c => c.Purchases)
                    .HasForeignKey(e => e.CustomerId)
                    .OnDelete(DeleteBehavior.Restrict);
                
                entity.HasOne(e => e.ApiKey)
                    .WithMany()
                    .HasForeignKey(e => e.ApiKeyId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // Configuración de EmailAccount
            modelBuilder.Entity<EmailAccountEntity>(entity =>
            {
                entity.ToTable("EmailAccounts");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.ApiKeyId);
                entity.HasIndex(e => new { e.ApiKeyId, e.Email, e.Provider }).IsUnique(); // Una cuenta por email/proveedor por API Key
                
                entity.Property(e => e.Email).IsRequired().HasMaxLength(255);
                entity.Property(e => e.Provider).IsRequired().HasMaxLength(50);
                entity.Property(e => e.ProviderName).HasMaxLength(100);
                entity.Property(e => e.AccessToken).IsRequired();
                entity.Property(e => e.RefreshToken).HasColumnType("TEXT"); // TEXT para soportar refresh tokens largos de Outlook 365
                entity.Property(e => e.DisplayName).HasMaxLength(255);
                entity.Property(e => e.Icon).HasMaxLength(100);
                entity.Property(e => e.Color).HasMaxLength(50);
                
                entity.HasOne(e => e.ApiKey)
                    .WithMany(k => k.EmailAccounts)
                    .HasForeignKey(e => e.ApiKeyId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configuración de DeviceToken
            modelBuilder.Entity<DeviceToken>(entity =>
            {
                entity.ToTable("DeviceTokens");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.ApiKeyId);
                entity.HasIndex(e => e.Token).IsUnique();
                entity.HasIndex(e => new { e.ApiKeyId, e.Token });
                
                entity.Property(e => e.Token).IsRequired().HasMaxLength(255);
                entity.Property(e => e.DeviceName).IsRequired().HasMaxLength(255);
                entity.Property(e => e.DeviceInfo).HasMaxLength(500);
                entity.Property(e => e.IpAddress).HasMaxLength(50);
                
                entity.HasOne(e => e.ApiKey)
                    .WithMany(k => k.DeviceTokens)
                    .HasForeignKey(e => e.ApiKeyId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configuración de UserSession
            modelBuilder.Entity<UserSession>(entity =>
            {
                entity.ToTable("UserSessions");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.UserKey);
                entity.HasIndex(e => e.DeviceToken).IsUnique();
                entity.HasIndex(e => e.ApiKeyId);
                entity.HasIndex(e => new { e.UserKey, e.DeviceToken });
                
                entity.Property(e => e.UserKey).IsRequired().HasMaxLength(255);
                entity.Property(e => e.DeviceToken).IsRequired().HasMaxLength(255);
                entity.Property(e => e.DeviceFingerprint).HasMaxLength(500);
                entity.Property(e => e.BrowserInfo).HasColumnType("TEXT"); // JSON almacenado como TEXT
                
                entity.HasOne(e => e.ApiKey)
                    .WithMany()
                    .HasForeignKey(e => e.ApiKeyId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // Configuración de User
            modelBuilder.Entity<User>(entity =>
            {
                entity.ToTable("Users");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.Email).IsUnique();
                
                entity.Property(e => e.Email).IsRequired().HasMaxLength(255);
                entity.Property(e => e.PasswordHash).IsRequired().HasMaxLength(500);
                entity.Property(e => e.Name).HasMaxLength(255);
                entity.Property(e => e.PlanType).HasMaxLength(50).HasDefaultValue("free");
                entity.Property(e => e.EmailVerificationToken).HasMaxLength(500);
                entity.Property(e => e.PasswordResetToken).HasMaxLength(500);
                
                entity.HasMany(e => e.ApiKeys)
                    .WithOne(ak => ak.User)
                    .HasForeignKey(ak => ak.UserId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // Configuración de AutomationRule
            modelBuilder.Entity<AutomationRule>(entity =>
            {
                entity.ToTable("AutomationRules");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.UserId);
                entity.HasIndex(e => new { e.UserId, e.IsActive });
                
                entity.Property(e => e.Name).IsRequired().HasMaxLength(255);
                entity.Property(e => e.Description).HasMaxLength(1000);
                entity.Property(e => e.RuleJson).HasColumnType("TEXT"); // JSON puede ser largo
                
                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configuración de AIModel
            modelBuilder.Entity<AIModel>(entity =>
            {
                entity.ToTable("AIModels");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.UserId);
                entity.HasIndex(e => new { e.UserId, e.IsActive });
                
                entity.Property(e => e.Name).IsRequired().HasMaxLength(255);
                entity.Property(e => e.Description).HasMaxLength(1000);
                entity.Property(e => e.ModelType).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Status).IsRequired().HasMaxLength(50);
                entity.Property(e => e.ConfigurationJson).HasColumnType("TEXT");
                
                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configuración de ModelVersion
            modelBuilder.Entity<ModelVersion>(entity =>
            {
                entity.ToTable("ModelVersions");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.ModelId);
                entity.HasIndex(e => new { e.ModelId, e.VersionNumber });
                
                entity.Property(e => e.Status).IsRequired().HasMaxLength(50);
                entity.Property(e => e.MetricsJson).HasColumnType("TEXT");
                entity.Property(e => e.TrainingLog).HasColumnType("TEXT");
                
                entity.HasOne(e => e.Model)
                    .WithMany(m => m.Versions)
                    .HasForeignKey(e => e.ModelId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configuración de TrainingData
            modelBuilder.Entity<TrainingData>(entity =>
            {
                entity.ToTable("TrainingData");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.ModelId);
                entity.HasIndex(e => e.EmailId);
                
                entity.Property(e => e.EmailId).IsRequired().HasMaxLength(255);
                entity.Property(e => e.EmailSubject).HasMaxLength(500);
                entity.Property(e => e.EmailFrom).HasMaxLength(255);
                entity.Property(e => e.Label).HasMaxLength(100);
                entity.Property(e => e.Category).HasMaxLength(100);
                entity.Property(e => e.DataSet).IsRequired().HasMaxLength(20);
                entity.Property(e => e.MetadataJson).HasColumnType("TEXT");
                entity.Property(e => e.EmailBody).HasColumnType("TEXT");
                entity.Property(e => e.ExpectedReply).HasColumnType("TEXT");
                
                entity.HasOne(e => e.Model)
                    .WithMany(m => m.TrainingData)
                    .HasForeignKey(e => e.ModelId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configuración de ModelEvaluation
            modelBuilder.Entity<ModelEvaluation>(entity =>
            {
                entity.ToTable("ModelEvaluations");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.ModelVersionId);
                
                entity.Property(e => e.EvaluationType).IsRequired().HasMaxLength(50);
                entity.Property(e => e.DetailsJson).HasColumnType("TEXT");
                
                entity.HasOne(e => e.ModelVersion)
                    .WithMany()
                    .HasForeignKey(e => e.ModelVersionId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configuración de Subscription
            modelBuilder.Entity<Subscription>(entity =>
            {
                entity.ToTable("Subscriptions");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.UserId);
                entity.HasIndex(e => e.StripeSubscriptionId);
                entity.HasIndex(e => e.StripeCustomerId);
                
                entity.Property(e => e.PlanId).IsRequired().HasMaxLength(50);
                entity.Property(e => e.PlanName).IsRequired().HasMaxLength(100);
                entity.Property(e => e.BillingCycle).IsRequired().HasMaxLength(20);
                entity.Property(e => e.Status).IsRequired().HasMaxLength(50);
                
                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configuración de Invoice
            modelBuilder.Entity<Invoice>(entity =>
            {
                entity.ToTable("Invoices");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.UserId);
                entity.HasIndex(e => e.SubscriptionId);
                entity.HasIndex(e => e.InvoiceNumber).IsUnique();
                entity.HasIndex(e => e.StripeInvoiceId);
                
                entity.Property(e => e.InvoiceNumber).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Status).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Currency).IsRequired().HasMaxLength(10);
                entity.Property(e => e.Amount).HasColumnType("decimal(18,2)");
                entity.Property(e => e.TaxAmount).HasColumnType("decimal(18,2)");
                entity.Property(e => e.TotalAmount).HasColumnType("decimal(18,2)");
                
                entity.HasOne(e => e.Subscription)
                    .WithMany(s => s.Invoices)
                    .HasForeignKey(e => e.SubscriptionId)
                    .OnDelete(DeleteBehavior.Cascade);
                
                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configuración de InvoiceLineItem
            modelBuilder.Entity<InvoiceLineItem>(entity =>
            {
                entity.ToTable("InvoiceLineItems");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.InvoiceId);
                
                entity.Property(e => e.Description).IsRequired().HasMaxLength(500);
                entity.Property(e => e.UnitPrice).HasColumnType("decimal(18,2)");
                entity.Property(e => e.TotalPrice).HasColumnType("decimal(18,2)");
                
                entity.HasOne(e => e.Invoice)
                    .WithMany(i => i.LineItems)
                    .HasForeignKey(e => e.InvoiceId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configuración de PaymentMethod
            modelBuilder.Entity<PaymentMethod>(entity =>
            {
                entity.ToTable("PaymentMethods");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.UserId);
                entity.HasIndex(e => e.StripePaymentMethodId);
                
                entity.Property(e => e.Type).IsRequired().HasMaxLength(50);
                entity.Property(e => e.CardBrand).HasMaxLength(50);
                entity.Property(e => e.CardLast4).HasMaxLength(4);
                
                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configuración de AnalyticsEvent
            modelBuilder.Entity<AnalyticsEvent>(entity =>
            {
                entity.ToTable("AnalyticsEvents");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.UserId);
                entity.HasIndex(e => new { e.UserId, e.EventType, e.Timestamp });
                entity.HasIndex(e => e.Timestamp);
                
                entity.Property(e => e.EventType).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Category).IsRequired().HasMaxLength(50);
                entity.Property(e => e.EmailId).HasMaxLength(255);
                entity.Property(e => e.MetadataJson).HasColumnType("TEXT");
                
                // Ignorar la propiedad Metadata ya que se serializa en MetadataJson
                entity.Ignore(e => e.Metadata);
                
                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configuración de AnalyticsMetric
            modelBuilder.Entity<AnalyticsMetric>(entity =>
            {
                entity.ToTable("AnalyticsMetrics");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.UserId);
                entity.HasIndex(e => new { e.UserId, e.MetricName, e.Date });
                entity.HasIndex(e => e.Date);
                
                entity.Property(e => e.MetricName).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Period).IsRequired().HasMaxLength(20);
                entity.Property(e => e.Unit).HasMaxLength(20);
                entity.Property(e => e.Value).HasColumnType("decimal(18,2)");
                entity.Property(e => e.DimensionsJson).HasColumnType("TEXT");
                
                // Ignorar la propiedad Dimensions ya que se serializa en DimensionsJson
                entity.Ignore(e => e.Dimensions);
                
                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configuración de AnalyticsAlert
            modelBuilder.Entity<DataAnalyticsAlert>(entity =>
            {
                entity.ToTable("AnalyticsAlerts");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.UserId);
                entity.HasIndex(e => new { e.UserId, e.IsActive });
                
                entity.Property(e => e.AlertType).IsRequired().HasMaxLength(50);
                entity.Property(e => e.MetricName).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Condition).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Threshold).HasColumnType("decimal(18,2)");
                entity.Property(e => e.NotificationEmail).HasMaxLength(255);
                
                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configuración de Template
            modelBuilder.Entity<Template>(entity =>
            {
                entity.ToTable("Templates");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.UserId);
                entity.HasIndex(e => new { e.UserId, e.Category });
                entity.HasIndex(e => e.IsShared);
                
                entity.Property(e => e.Name).IsRequired().HasMaxLength(255);
                entity.Property(e => e.Description).HasMaxLength(1000);
                entity.Property(e => e.Subject).HasMaxLength(500);
                entity.Property(e => e.Body).HasColumnType("TEXT");
                entity.Property(e => e.Category).IsRequired().HasMaxLength(50);
                entity.Property(e => e.TagsJson).HasColumnType("TEXT");
                entity.Property(e => e.VariablesJson).HasColumnType("TEXT");
                
                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configuración de TemplateCategory
            modelBuilder.Entity<TemplateCategory>(entity =>
            {
                entity.ToTable("TemplateCategories");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                
                entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.Icon).HasMaxLength(50);
                entity.Property(e => e.Color).HasMaxLength(50);
            });

            // Configuración de SharedTemplate
            modelBuilder.Entity<SharedTemplate>(entity =>
            {
                entity.ToTable("SharedTemplates");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.TemplateId);
                entity.HasIndex(e => e.SharedByUserId);
                
                entity.HasOne(e => e.Template)
                    .WithMany()
                    .HasForeignKey(e => e.TemplateId)
                    .OnDelete(DeleteBehavior.Cascade);
                
                entity.HasOne(e => e.SharedByUser)
                    .WithMany()
                    .HasForeignKey(e => e.SharedByUserId)
                    .OnDelete(DeleteBehavior.Cascade);
                
                entity.HasOne(e => e.UsedByUser)
                    .WithMany()
                    .HasForeignKey(e => e.UsedByUserId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // Configuración de Integration
            modelBuilder.Entity<Integration>(entity =>
            {
                entity.ToTable("Integrations");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.UserId);
                entity.HasIndex(e => new { e.UserId, e.IntegrationType });
                
                entity.Property(e => e.IntegrationType).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(255);
                entity.Property(e => e.Status).IsRequired().HasMaxLength(50);
                entity.Property(e => e.ConfigurationJson).HasColumnType("TEXT");
                entity.Property(e => e.LastError).HasMaxLength(1000);
                
                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configuración de IntegrationLog
            modelBuilder.Entity<IntegrationLog>(entity =>
            {
                entity.ToTable("IntegrationLogs");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.IntegrationId);
                entity.HasIndex(e => new { e.IntegrationId, e.CreatedAt });
                
                entity.Property(e => e.EventType).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Status).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Message).IsRequired().HasMaxLength(1000);
                entity.Property(e => e.DetailsJson).HasColumnType("TEXT");
                
                entity.HasOne(e => e.Integration)
                    .WithMany(i => i.Logs)
                    .HasForeignKey(e => e.IntegrationId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configuración de Webhook
            modelBuilder.Entity<Webhook>(entity =>
            {
                entity.ToTable("Webhooks");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.IntegrationId);
                entity.HasIndex(e => new { e.IntegrationId, e.EventType });
                
                entity.Property(e => e.WebhookUrl).IsRequired().HasMaxLength(500);
                entity.Property(e => e.EventType).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Secret).HasMaxLength(255);
                
                entity.HasOne(e => e.Integration)
                    .WithMany(i => i.Webhooks)
                    .HasForeignKey(e => e.IntegrationId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configuración de Notification
            modelBuilder.Entity<Notification>(entity =>
            {
                entity.ToTable("Notifications");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.UserId);
                entity.HasIndex(e => new { e.UserId, e.IsRead });
                entity.HasIndex(e => e.CreatedAt);
                
                entity.Property(e => e.Type).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Title).IsRequired().HasMaxLength(255);
                entity.Property(e => e.Message).IsRequired().HasMaxLength(2000);
                entity.Property(e => e.ActionUrl).HasMaxLength(500);
                entity.Property(e => e.ActionText).HasMaxLength(100);
                entity.Property(e => e.Icon).HasMaxLength(50);
                entity.Property(e => e.MetadataJson).HasColumnType("TEXT");
                
                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configuración de NotificationPreference
            modelBuilder.Entity<NotificationPreference>(entity =>
            {
                entity.ToTable("NotificationPreferences");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.UserId);
                entity.HasIndex(e => new { e.UserId, e.NotificationType });
                
                entity.Property(e => e.NotificationType).IsRequired().HasMaxLength(100);
                entity.Property(e => e.EmailFrequency).HasMaxLength(20);
                
                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configuración de ScheduledNotification
            modelBuilder.Entity<ScheduledNotification>(entity =>
            {
                entity.ToTable("ScheduledNotifications");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.UserId);
                entity.HasIndex(e => new { e.UserId, e.ScheduledFor });
                
                entity.Property(e => e.Type).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Title).IsRequired().HasMaxLength(255);
                entity.Property(e => e.Message).IsRequired().HasMaxLength(2000);
                entity.Property(e => e.ScheduleType).IsRequired().HasMaxLength(20);
                
                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
        }
    }
}

