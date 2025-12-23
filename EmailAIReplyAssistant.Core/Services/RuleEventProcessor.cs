using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using EmailAIReplyAssistant.Models;

namespace EmailAIReplyAssistant.Core.Services
{
    // Servicio de procesamiento de eventos para reglas
    // Simula una arquitectura event-driven básica
    public class RuleEventProcessor : IHostedService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<RuleEventProcessor> _logger;
        private readonly Queue<RuleEvent> _eventQueue;
        private readonly SemaphoreSlim _semaphore;
        private CancellationTokenSource? _cancellationTokenSource;
        private Task? _processingTask;

        public RuleEventProcessor(
            IServiceProvider serviceProvider,
            ILogger<RuleEventProcessor> logger)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
            _eventQueue = new Queue<RuleEvent>();
            _semaphore = new SemaphoreSlim(1, 1);
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            _cancellationTokenSource = new CancellationTokenSource();
            _processingTask = ProcessEventsAsync(_cancellationTokenSource.Token);
            _logger.LogInformation("RuleEventProcessor iniciado");
            return Task.CompletedTask;
        }

        public async Task StopAsync(CancellationToken cancellationToken)
        {
            _cancellationTokenSource?.Cancel();
            if (_processingTask != null)
            {
                await _processingTask;
            }
            _logger.LogInformation("RuleEventProcessor detenido");
        }

        // Método para encolar eventos (llamado desde otros servicios)
        public async Task EnqueueEventAsync(RuleEvent ruleEvent)
        {
            await _semaphore.WaitAsync();
            try
            {
                _eventQueue.Enqueue(ruleEvent);
                _logger.LogDebug("Evento encolado: {EventType} para usuario {UserId}", ruleEvent.EventType, ruleEvent.UserId);
            }
            finally
            {
                _semaphore.Release();
            }
        }

        private async Task ProcessEventsAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    RuleEvent? ruleEvent = null;

                    // Obtener evento de la cola
                    await _semaphore.WaitAsync(cancellationToken);
                    try
                    {
                        if (_eventQueue.Count > 0)
                        {
                            ruleEvent = _eventQueue.Dequeue();
                        }
                    }
                    finally
                    {
                        _semaphore.Release();
                    }

                    if (ruleEvent != null)
                    {
                        await ProcessEventAsync(ruleEvent);
                    }
                    else
                    {
                        // Esperar un poco si no hay eventos
                        await Task.Delay(1000, cancellationToken);
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error procesando eventos");
                    await Task.Delay(5000, cancellationToken);
                }
            }
        }

        private async Task ProcessEventAsync(RuleEvent ruleEvent)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var ruleExecutionService = scope.ServiceProvider.GetRequiredService<IRuleExecutionService>();

                _logger.LogInformation("Procesando evento {EventType} para usuario {UserId}", ruleEvent.EventType, ruleEvent.UserId);

                switch (ruleEvent.EventType)
                {
                    case "email_received":
                    case "email_read":
                        if (ruleEvent.Email != null)
                        {
                            await ruleExecutionService.ProcessEmailEventAsync(ruleEvent.EventType, ruleEvent.Email, ruleEvent.UserId);
                        }
                        break;

                    case "scheduled_rule":
                        if (!string.IsNullOrEmpty(ruleEvent.RuleId))
                        {
                            await ruleExecutionService.ProcessScheduledRuleAsync(ruleEvent.RuleId, ruleEvent.UserId);
                        }
                        break;

                    default:
                        _logger.LogWarning("Tipo de evento desconocido: {EventType}", ruleEvent.EventType);
                        break;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error procesando evento {EventType}", ruleEvent.EventType);
            }
        }
    }

    public class RuleEvent
    {
        public string EventType { get; set; } = string.Empty; // "email_received", "email_read", "scheduled_rule"
        public int UserId { get; set; }
        public EmailMessage? Email { get; set; }
        public string? RuleId { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    }
}

