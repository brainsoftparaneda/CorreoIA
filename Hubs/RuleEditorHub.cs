using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace EmailAIReplyAssistant.Hubs
{
    public class RuleEditorHub : Hub
    {
        private readonly ILogger<RuleEditorHub> _logger;

        public RuleEditorHub(ILogger<RuleEditorHub> logger)
        {
            _logger = logger;
        }

        public override async Task OnConnectedAsync()
        {
            var httpContext = Context.GetHttpContext();
            var userId = httpContext?.Session?.GetString("UserId");
            
            if (!string.IsNullOrEmpty(userId))
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, $"user_{userId}");
                _logger.LogInformation("Usuario {UserId} conectado al RuleEditorHub", userId);
            }

            await base.OnConnectedAsync();
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            var httpContext = Context.GetHttpContext();
            var userId = httpContext?.Session?.GetString("UserId");
            
            if (!string.IsNullOrEmpty(userId))
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"user_{userId}");
                _logger.LogInformation("Usuario {UserId} desconectado del RuleEditorHub", userId);
            }

            await base.OnDisconnectedAsync(exception);
        }

        // Guardar draft en tiempo real
        public async Task SaveDraft(string ruleId, object ruleData)
        {
            var httpContext = Context.GetHttpContext();
            var userId = httpContext?.Session?.GetString("UserId");
            
            if (string.IsNullOrEmpty(userId))
            {
                await Clients.Caller.SendAsync("Error", "Usuario no autenticado");
                return;
            }

            try
            {
                // Notificar a otros clientes del mismo usuario sobre el cambio
                await Clients.Group($"user_{userId}").SendAsync("DraftUpdated", new
                {
                    ruleId = ruleId ?? "new",
                    data = ruleData,
                    updatedBy = Context.ConnectionId,
                    timestamp = DateTime.UtcNow
                });

                _logger.LogDebug("Draft guardado para usuario {UserId}, regla {RuleId}", userId, ruleId ?? "new");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error guardando draft");
                await Clients.Caller.SendAsync("Error", "Error al guardar draft");
            }
        }

        // Unirse a un grupo de colaboración para una regla específica
        public async Task JoinRuleGroup(string ruleId)
        {
            var httpContext = Context.GetHttpContext();
            var userId = httpContext?.Session?.GetString("UserId");
            
            if (string.IsNullOrEmpty(userId))
            {
                return;
            }

            var groupName = $"rule_{ruleId}_{userId}";
            await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
            _logger.LogDebug("Cliente {ConnectionId} se unió al grupo {GroupName}", Context.ConnectionId, groupName);
        }

        // Salir de un grupo de colaboración
        public async Task LeaveRuleGroup(string ruleId)
        {
            var httpContext = Context.GetHttpContext();
            var userId = httpContext?.Session?.GetString("UserId");
            
            if (string.IsNullOrEmpty(userId))
            {
                return;
            }

            var groupName = $"rule_{ruleId}_{userId}";
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);
            _logger.LogDebug("Cliente {ConnectionId} salió del grupo {GroupName}", Context.ConnectionId, groupName);
        }
    }
}

