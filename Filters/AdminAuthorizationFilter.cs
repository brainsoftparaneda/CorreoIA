using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace EmailAIReplyAssistant.Filters
{
    /// <summary>
    /// Filtro de autorización para endpoints de administración
    /// Verifica que el usuario esté autenticado como administrador
    /// </summary>
    public class AdminAuthorizationFilter : IAuthorizationFilter
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<AdminAuthorizationFilter> _logger;

        public AdminAuthorizationFilter(
            IConfiguration configuration,
            ILogger<AdminAuthorizationFilter> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        public void OnAuthorization(AuthorizationFilterContext context)
        {
            // Verificar si el usuario está autenticado como administrador
            var isAdminAuthenticated = context.HttpContext.Session.GetString("AdminAuthenticated") == "true";

            if (!isAdminAuthenticated)
            {
                _logger.LogWarning("Intento de acceso no autorizado a endpoint de administración desde {IpAddress}", 
                    context.HttpContext.Connection.RemoteIpAddress?.ToString());

                context.Result = new JsonResult(new
                {
                    success = false,
                    message = "No autorizado. Se requiere autenticación de administrador.",
                    requiresAuth = true
                })
                {
                    StatusCode = 401
                };
            }
        }
    }

    /// <summary>
    /// Atributo para aplicar el filtro de autorización de administrador
    /// </summary>
    public class AdminAuthorizeAttribute : TypeFilterAttribute
    {
        public AdminAuthorizeAttribute() : base(typeof(AdminAuthorizationFilter))
        {
        }
    }
}
