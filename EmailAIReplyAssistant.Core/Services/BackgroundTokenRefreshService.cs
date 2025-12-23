using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EmailAIReplyAssistant.Core.Services
{
    public class BackgroundTokenRefreshService : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<BackgroundTokenRefreshService> _logger;
        private readonly TimeSpan _refreshInterval = TimeSpan.FromMinutes(30); // Refrescar cada 30 minutos

        public BackgroundTokenRefreshService(
            IServiceProvider serviceProvider,
            ILogger<BackgroundTokenRefreshService> logger)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using (var scope = _serviceProvider.CreateScope())
                    {
                        var tokenRefreshService = scope.ServiceProvider.GetRequiredService<ITokenRefreshService>();
                        await tokenRefreshService.RefreshExpiredTokensAsync();
                    }

                    await Task.Delay(_refreshInterval, stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error en servicio de refresh automático de tokens");
                    await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken); // Esperar 5 minutos antes de reintentar
                }
            }
        }
    }
}

