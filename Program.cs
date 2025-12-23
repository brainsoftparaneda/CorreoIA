using Microsoft.EntityFrameworkCore;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Core.Services;
using NLog;
using NLog.Web;
using Pomelo.EntityFrameworkCore.MySql.Infrastructure;

// Configurar NLog con manejo de errores
NLog.ILogger? logger = null;
try
{
    var nlogConfigPath = Path.Combine(Directory.GetCurrentDirectory(), "nlog.config");
    if (File.Exists(nlogConfigPath))
    {
        logger = NLog.LogManager.Setup()
            .LoadConfigurationFromFile(nlogConfigPath)
            .GetCurrentClassLogger();
        logger.Debug("Iniciando aplicación EmailAIReplyAssistant");
        logger.Info("NLog configurado desde: {ConfigPath}", nlogConfigPath);
    }
    else
    {
        // Si no existe nlog.config, crear logger básico
        logger = NLog.LogManager.GetCurrentClassLogger();
        logger.Warn("nlog.config no encontrado, usando configuración por defecto");
    }
}
catch (Exception ex)
{
    // Si falla la configuración de NLog, usar logger por defecto
    try
    {
        logger = NLog.LogManager.GetCurrentClassLogger();
        logger.Error(ex, "Error configurando NLog, usando configuración por defecto");
    }
    catch
    {
        // Si incluso el logger por defecto falla, usar Console
        Console.WriteLine($"Error configurando NLog: {ex.Message}");
    }
}

try
{
    if (logger != null)
    {
        logger.Info("=== INICIANDO CONFIGURACIÓN DE LA APLICACIÓN ===");
    }
    
    var builder = WebApplication.CreateBuilder(args);
    
    if (logger != null)
    {
        logger.Info("WebApplication builder creado. Entorno: {Environment}", builder.Environment.EnvironmentName);
    }

    // Add services to the container.
    if (logger != null)
    {
        logger.Info("Configurando servicios: ControllersWithViews...");
    }
    builder.Services.AddControllersWithViews()
        .AddJsonOptions(options =>
        {
            options.JsonSerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
            options.JsonSerializerOptions.WriteIndented = false;
        });
    builder.Services.AddHttpClient();
    
    if (logger != null)
    {
        logger.Info("Servicios básicos configurados. Configurando Entity Framework...");
    }

    // Configurar Entity Framework Core con MariaDB
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
    
    if (logger != null)
    {
        if (string.IsNullOrEmpty(connectionString))
        {
            logger.Error("❌ ConnectionString 'DefaultConnection' NO está configurada!");
        }
        else
        {
            // Ocultar la contraseña en los logs
            var safeConnectionString = connectionString.Contains("Password=") 
                ? connectionString.Substring(0, connectionString.IndexOf("Password=") + 9) + "***" 
                : connectionString;
            logger.Info("✅ ConnectionString configurada: {ConnectionString}", safeConnectionString);
        }
    }
    
    // Configurar opciones de conexión con manejo de errores mejorado
    // En Azure App Service, evitar AutoDetect que puede causar timeouts al iniciar
    if (logger != null)
    {
        logger.Info("Configurando DbContext con MySQL 8.0.21...");
    }
    
    builder.Services.AddDbContext<ApplicationDbContext>(options =>
    {
        try
        {
            // Usar versión específica directamente para evitar problemas de detección en Azure
            // MySQL 8.0.21 es compatible con MariaDB 10.5+
            var serverVersion = new MySqlServerVersion(new Version(8, 0, 21));
            options.UseMySql(connectionString, serverVersion, mysqlOptions =>
            {
                mysqlOptions.EnableRetryOnFailure(
                    maxRetryCount: 3,
                    maxRetryDelay: TimeSpan.FromSeconds(5),
                    errorNumbersToAdd: null);
                mysqlOptions.CommandTimeout(120); // 2 minutos para comandos largos
                mysqlOptions.EnableStringComparisonTranslations(); // Habilitar traducción de String.Equals con StringComparison
            });
            
            if (logger != null)
            {
                logger.Info("✅ DbContext configurado exitosamente");
            }
        }
        catch (Exception ex)
        {
            if (logger != null)
            {
                logger.Error(ex, "❌ Error configurando DbContext");
            }
            throw;
        }
    });

    // Registrar servicios
    if (logger != null)
    {
        logger.Info("Registrando servicios de aplicación...");
    }
    
    builder.Services.AddScoped<ApiKeyService>();
    builder.Services.AddScoped<IDeviceTokenService, DeviceTokenService>();
    builder.Services.AddScoped<IUserSessionService, UserSessionService>();
    builder.Services.AddScoped<IApiKeyStorageService, ApiKeyStorageService>();
    builder.Services.AddScoped<ISimpleTokenService, SimpleTokenService>();
    builder.Services.AddScoped<IFlowPaymentService, FlowPaymentService>();
    builder.Services.AddScoped<IEmailService, Outlook365AuthServiceWeb>(); // Mantener para compatibilidad
    builder.Services.AddScoped<IAIService, DeepSeekService>();
    builder.Services.AddScoped<Outlook365AuthServiceWeb>();
    builder.Services.AddScoped<GmailAuthService>();
    builder.Services.AddScoped<EmailProviderService>();
    builder.Services.AddScoped<IEmailAccountService, EmailAccountService>();
    builder.Services.AddScoped<MobileEmailServiceHelper>();
    builder.Services.AddScoped<IAuthService, AuthService>();
    builder.Services.AddScoped<IEmailVerificationService, EmailVerificationService>();
    builder.Services.AddScoped<IDashboardService, DashboardService>();
    builder.Services.AddScoped<ITokenRefreshService, TokenRefreshService>();
    builder.Services.AddScoped<IRuleService, RuleService>();
    builder.Services.AddScoped<EmailAIReplyAssistant.Core.Services.IRuleExecutionService, EmailAIReplyAssistant.Core.Services.RuleExecutionService>();
    builder.Services.AddScoped<IAIModelService, AIModelService>();
    builder.Services.AddScoped<ISubscriptionService, SubscriptionService>();
    builder.Services.AddScoped<IAnalyticsService, AnalyticsService>();
    builder.Services.AddScoped<ITemplateService, TemplateService>();
    builder.Services.AddScoped<IIntegrationService, IntegrationService>();
    builder.Services.AddScoped<INotificationService, NotificationService>();
    builder.Services.AddScoped<ITransactionalEmailService, TransactionalEmailService>();
    builder.Services.AddSignalR(options =>
    {
        options.EnableDetailedErrors = builder.Environment.IsDevelopment();
        options.MaximumReceiveMessageSize = 1024 * 1024; // 1MB
        options.KeepAliveInterval = TimeSpan.FromSeconds(15); // Mantener conexión viva
        options.ClientTimeoutInterval = TimeSpan.FromSeconds(30); // Timeout del cliente
        options.HandshakeTimeout = TimeSpan.FromSeconds(15); // Timeout del handshake
    });
    builder.Services.AddHostedService<BackgroundTokenRefreshService>();
    builder.Services.AddHostedService<EmailAIReplyAssistant.Core.Services.ScheduledNotificationService>();
    builder.Services.AddSingleton<EmailAIReplyAssistant.Core.Services.RuleEventProcessor>();
    builder.Services.AddHostedService<EmailAIReplyAssistant.Core.Services.RuleEventProcessor>(sp => 
        sp.GetRequiredService<EmailAIReplyAssistant.Core.Services.RuleEventProcessor>());

    // Session
    builder.Services.AddSession(options =>
    {
        options.IdleTimeout = TimeSpan.FromMinutes(60);
        options.Cookie.HttpOnly = true;
        options.Cookie.IsEssential = true;
        options.Cookie.Name = "EmailAISession";
        options.Cookie.SameSite = SameSiteMode.Lax; // Importante para OAuth
    });

    // HttpContext Accessor
    builder.Services.AddHttpContextAccessor();

    // Configurar NLog para ASP.NET Core
    if (logger != null)
    {
        logger.Info("Configurando logging con NLog...");
    }
    builder.Logging.ClearProviders();
    builder.Logging.SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Trace);
    builder.Host.UseNLog();

    if (logger != null)
    {
        logger.Info("Construyendo aplicación (builder.Build())...");
    }
    
    var app = builder.Build();
    
    if (logger != null)
    {
        logger.Info("✅ Aplicación construida exitosamente. Configurando pipeline...");
    }

    // NO aplicar migraciones automáticamente - causan loops y errores
    // Las migraciones deben aplicarse manualmente con: dotnet ef database update
    // o a través de scripts SQL si es necesario

    // Configure pipeline
    if (logger != null)
    {
        logger.Info("Configurando middleware pipeline...");
        logger.Info("Entorno: {Environment}, IsDevelopment: {IsDevelopment}", 
            app.Environment.EnvironmentName, app.Environment.IsDevelopment());
    }
    
    if (!app.Environment.IsDevelopment())
    {
        if (logger != null)
        {
            logger.Info("Configurando ExceptionHandler y HSTS para producción...");
        }
        app.UseExceptionHandler("/Home/Error");
        app.UseHsts();
    }
    else
    {
        if (logger != null)
        {
            logger.Info("Modo desarrollo: ExceptionHandler detallado habilitado");
        }
    }

    if (logger != null)
    {
        logger.Info("Configurando HTTPS redirection...");
    }
    app.UseHttpsRedirection();
    
    if (logger != null)
    {
        logger.Info("Configurando archivos estáticos...");
    }
    app.UseStaticFiles();
    
    if (logger != null)
    {
        logger.Info("Configurando routing...");
    }
    app.UseRouting();
    
    if (logger != null)
    {
        logger.Info("Configurando sesión...");
    }
    app.UseSession(); // Session debe estar antes de Authorization y SignalR
    
    if (logger != null)
    {
        logger.Info("Configurando autorización...");
    }
    app.UseAuthorization();
    
    // Middleware para logging de requests y errores
    app.Use(async (context, next) =>
    {
        var path = context.Request.Path;
        var method = context.Request.Method;
        
        if (logger != null)
        {
            logger.Debug("Request recibido: {Method} {Path}", method, path);
        }
        
        try
        {
            await next();
            
            if (logger != null)
            {
                logger.Debug("Response enviado: {Method} {Path} - Status: {StatusCode}", 
                    method, path, context.Response.StatusCode);
                
                if (context.Response.StatusCode >= 500)
                {
                    logger.Error("❌ Error 500 en {Method} {Path} - Status: {StatusCode}", 
                        method, path, context.Response.StatusCode);
                }
            }
        }
        catch (Exception ex)
        {
            if (logger != null)
            {
                logger.Error(ex, "❌ Excepción no manejada en {Method} {Path}", method, path);
            }
            throw;
        }
    });

    // Configurar SignalR ANTES de las rutas de controladores
    // Esto asegura que SignalR pueda manejar las conexiones WebSocket correctamente
    if (logger != null)
    {
        logger.Info("Configurando SignalR Hubs...");
    }
    
    try
    {
        app.MapHub<EmailAIReplyAssistant.Core.Services.NotificationHub>("/notificationHub");
        if (logger != null)
        {
            logger.Info("✅ NotificationHub configurado");
        }
    }
    catch (Exception ex)
    {
        if (logger != null)
        {
            logger.Error(ex, "❌ Error configurando NotificationHub");
        }
        throw;
    }
    
    try
    {
        app.MapHub<EmailAIReplyAssistant.Hubs.DashboardHub>("/ws");
        if (logger != null)
        {
            logger.Info("✅ DashboardHub configurado");
        }
    }
    catch (Exception ex)
    {
        if (logger != null)
        {
            logger.Error(ex, "❌ Error configurando DashboardHub");
        }
        throw;
    }
    
    try
    {
        app.MapHub<EmailAIReplyAssistant.Hubs.RuleEditorHub>("/ruleEditorHub");
        if (logger != null)
        {
            logger.Info("✅ RuleEditorHub configurado");
        }
    }
    catch (Exception ex)
    {
        if (logger != null)
        {
            logger.Error(ex, "❌ Error configurando RuleEditorHub");
        }
        throw;
    }

    if (logger != null)
    {
        logger.Info("Configurando rutas de controladores...");
    }
    
    app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}");
    
    // Ruta específica para dashboard
    app.MapControllerRoute(
        name: "dashboard",
        pattern: "home/dashboard",
        defaults: new { controller = "Home", action = "Dashboard" });

    // En Azure App Service Linux, el puerto se configura automáticamente mediante la variable de entorno PORT
    // Solo configurar URL manualmente en desarrollo local
    if (app.Environment.IsDevelopment())
    {
        if (logger != null)
        {
            logger.Info("Modo desarrollo: Configurando URL en http://0.0.0.0:5001");
        }
        // Configurar para escuchar en HTTP en 0.0.0.0:5001 (5000 está ocupado por AirPlay en macOS)
        app.Urls.Add("http://0.0.0.0:5001");
    }
    else
    {
        if (logger != null)
        {
            var port = Environment.GetEnvironmentVariable("PORT");
            logger.Info("Modo producción: Usando puerto de variable de entorno PORT={Port}", port ?? "NO CONFIGURADO");
        }
    }
    // En producción, Azure App Service Linux usa automáticamente la variable de entorno PORT
    // No es necesario configurar app.Urls manualmente
    
    // Verificar conexión a base de datos antes de iniciar
    if (logger != null)
    {
        logger.Info("Verificando conexión a base de datos...");
    }
    
    try
    {
        using (var scope = app.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var canConnect = await dbContext.Database.CanConnectAsync();
            
            if (logger != null)
            {
                if (canConnect)
                {
                    logger.Info("✅ Conexión a base de datos exitosa");
                }
                else
                {
                    logger.Error("❌ NO se puede conectar a la base de datos");
                }
            }
        }
    }
    catch (Exception ex)
    {
        if (logger != null)
        {
            logger.Error(ex, "❌ Error verificando conexión a base de datos");
        }
        // No lanzar excepción aquí, solo registrar el error
        // La aplicación puede iniciar pero fallará cuando intente usar la BD
    }
    
    if (logger != null)
    {
        logger.Info("=== CONFIGURACIÓN COMPLETA - INICIANDO APLICACIÓN ===");
        logger.Info("La aplicación está lista para recibir requests");
        logger.Info("URLs configuradas: {Urls}", string.Join(", ", app.Urls));
    }
    
    app.Run();
}
catch (Exception ex)
{
    if (logger != null)
    {
        logger.Error(ex, "Error crítico al iniciar la aplicación");
    }
    else
    {
        Console.WriteLine($"Error crítico al iniciar la aplicación: {ex.Message}");
        Console.WriteLine($"StackTrace: {ex.StackTrace}");
    }
    throw;
}
finally
{
    // Asegurar que los logs se escriban antes de cerrar
    try
    {
        NLog.LogManager.Shutdown();
    }
    catch
    {
        // Ignorar errores al cerrar NLog
    }
}
