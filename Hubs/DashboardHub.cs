using Microsoft.AspNetCore.SignalR;

namespace EmailAIReplyAssistant.Hubs
{
    public class DashboardHub : Hub
    {
        private readonly ILogger<DashboardHub> _logger;

        public DashboardHub(ILogger<DashboardHub> logger)
        {
            _logger = logger;
        }

        public override async Task OnConnectedAsync()
        {
            try
            {
                var httpContext = Context.GetHttpContext();
                var userId = httpContext?.Session?.GetString("UserId");
                
                // Si no hay userId en sesión, intentar obtenerlo del query string
                if (string.IsNullOrEmpty(userId))
                {
                    userId = httpContext?.Request?.Query["userId"].ToString();
                }
                
                if (!string.IsNullOrEmpty(userId))
                {
                    // Agregar usuario a grupo específico
                    await Groups.AddToGroupAsync(Context.ConnectionId, $"user_{userId}");
                    _logger.LogInformation("Usuario {UserId} conectado al DashboardHub con ConnectionId {ConnectionId}", userId, Context.ConnectionId);
                }
                else
                {
                    _logger.LogWarning("Intento de conexión sin autenticación. ConnectionId: {ConnectionId}", Context.ConnectionId);
                    // No abortar la conexión, solo loguear el warning
                    // Permitir conexión pero sin grupos específicos
                }

                await base.OnConnectedAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en OnConnectedAsync para ConnectionId {ConnectionId}", Context.ConnectionId);
                // No abortar, permitir que la conexión continúe
                await base.OnConnectedAsync();
            }
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            var userId = Context.GetHttpContext()?.Session?.GetString("UserId");
            
            if (!string.IsNullOrEmpty(userId))
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"user_{userId}");
                _logger.LogInformation("Usuario {UserId} desconectado del DashboardHub", userId);
            }

            await base.OnDisconnectedAsync(exception);
        }

        // Método para que el cliente se suscriba a eventos específicos
        public async Task SubscribeToEvents(string[] eventTypes)
        {
            var userId = Context.GetHttpContext()?.Session?.GetString("UserId");
            
            if (string.IsNullOrEmpty(userId))
            {
                return;
            }

            foreach (var eventType in eventTypes)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, $"user_{userId}_{eventType}");
            }
        }
    }
}

