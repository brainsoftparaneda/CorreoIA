using Microsoft.AspNetCore.Mvc;
using EmailAIReplyAssistant.Core.Services;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;
using EmailAIReplyAssistant.Models.Requests;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;

namespace EmailAIReplyAssistant.Controllers
{
    [Route("api/auth")]
    [ApiController]
    [Produces("application/json")]
    public class ApiAuthController : ControllerBase
    {
        private readonly IAuthService _authService;
        private readonly ISimpleTokenService _tokenService;
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<ApiAuthController> _logger;
        private readonly GmailAuthService _gmailService;
        private readonly Outlook365AuthServiceWeb _outlookService;

        public ApiAuthController(
            IAuthService authService,
            ISimpleTokenService tokenService,
            ApplicationDbContext dbContext,
            ILogger<ApiAuthController> logger,
            GmailAuthService gmailService,
            Outlook365AuthServiceWeb outlookService)
        {
            _authService = authService;
            _tokenService = tokenService;
            _dbContext = dbContext;
            _logger = logger;
            _gmailService = gmailService;
            _outlookService = outlookService;
        }

        /// <summary>
        /// POST /api/auth/login
        /// Iniciar sesión con email y contraseña
        /// </summary>
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] ApiLoginRequest request)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(new { message = "Email y contraseña son requeridos" });
                }

                var loginRequest = new LoginRequest
                {
                    Email = request.Email,
                    Password = request.Password
                };

                var (success, errorMessage, userId) = await _authService.LoginAsync(loginRequest);

                if (!success || !userId.HasValue)
                {
                    return Unauthorized(new { message = errorMessage ?? "Credenciales inválidas" });
                }

                var user = await _dbContext.Users.FindAsync(userId.Value);
                if (user == null)
                {
                    return Unauthorized(new { message = "Usuario no encontrado" });
                }

                // Verificar si el email está verificado
                var isEmailVerified = await _authService.IsEmailVerifiedAsync(userId.Value);
                if (!isEmailVerified)
                {
                    return Unauthorized(new { message = "Email no verificado. Por favor, verifica tu email antes de iniciar sesión." });
                }

                // Generar token
                var token = _tokenService.GenerateToken(user);
                _logger.LogInformation("Token generado para usuario {UserId} ({Email})", user.Id, user.Email);

                // Obtener API Key activa del usuario
                var userApiKey = await _dbContext.ApiKeys
                    .Where(ak => ak.UserId == user.Id && ak.IsActive)
                    .OrderByDescending(ak => ak.CreatedAt)
                    .FirstOrDefaultAsync();

                // Obtener estilo de escritura del usuario (si existe)
                var writingStyle = user.PlanType ?? "professional";

                var response = new
                {
                    token = token,
                    user = new
                    {
                        id = user.Id.ToString(),
                        email = user.Email,
                        firstName = user.Name?.Split(' ').FirstOrDefault() ?? user.Email,
                        name = user.Name ?? user.Email,
                        writingStyle = writingStyle
                    },
                    apiKey = userApiKey?.Key ?? (string?)null
                };

                if (userApiKey != null)
                {
                    _logger.LogInformation("API Key activa encontrada para usuario {UserId}: {ApiKey}", 
                        user.Id, 
                        userApiKey.Key.Substring(0, Math.Min(15, userApiKey.Key.Length)) + "...");
                }
                else
                {
                    _logger.LogInformation("Usuario {UserId} no tiene API Key activa", user.Id);
                }

                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en login API");
                return StatusCode(500, new { message = "Error interno del servidor" });
            }
        }

        /// <summary>
        /// GET /api/auth/validate-token
        /// Endpoint de prueba para validar un token (útil para debugging)
        /// </summary>
        [HttpGet("validate-token")]
        public IActionResult ValidateToken([FromHeader(Name = "Authorization")] string? authorization)
        {
            try
            {
                if (string.IsNullOrEmpty(authorization))
                {
                    return BadRequest(new { message = "Header Authorization requerido" });
                }

                string token = null;
                if (authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                {
                    token = authorization.Substring("Bearer ".Length).Trim();
                }
                else if (authorization.StartsWith("Token ", StringComparison.OrdinalIgnoreCase))
                {
                    token = authorization.Substring("Token ".Length).Trim();
                }
                else
                {
                    token = authorization.Trim();
                }

                if (string.IsNullOrEmpty(token))
                {
                    return BadRequest(new { message = "Token no encontrado en header Authorization" });
                }

                _logger.LogInformation("Validando token (primeros 50 caracteres): {Token}", token.Substring(0, Math.Min(50, token.Length)));

                var (isValid, userId) = _tokenService.ValidateToken(token);

                if (!isValid || !userId.HasValue)
                {
                    return Unauthorized(new 
                    { 
                        message = "Token inválido o expirado",
                        isValid = false,
                        userId = (int?)null
                    });
                }

                var user = _dbContext.Users.Find(userId.Value);

                return Ok(new
                {
                    message = "Token válido",
                    isValid = true,
                    userId = userId.Value,
                    user = user != null ? new
                    {
                        id = user.Id,
                        email = user.Email,
                        name = user.Name
                    } : null
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validando token");
                return StatusCode(500, new { message = "Error interno del servidor", error = ex.Message });
            }
        }

        /// <summary>
        /// POST /api/auth/register
        /// Registrar nuevo usuario
        /// </summary>
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] ApiRegisterRequest request)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(new { message = "Datos inválidos" });
                }

                var registerRequest = new RegisterRequest
                {
                    Email = request.Email,
                    Password = request.Password,
                    ConfirmPassword = request.Password, // Para API no requerimos confirmación
                    Name = request.Name,
                    PlanType = "free"
                };

                var (success, errorMessage, userId) = await _authService.RegisterAsync(registerRequest);

                if (!success || !userId.HasValue)
                {
                    return BadRequest(new { message = errorMessage ?? "Error al registrar usuario" });
                }

                var user = await _dbContext.Users.FindAsync(userId.Value);
                if (user == null)
                {
                    return StatusCode(500, new { message = "Error al crear usuario" });
                }

                // Generar token
                var token = _tokenService.GenerateToken(user);
                _logger.LogInformation("Token generado para nuevo usuario {UserId} ({Email})", user.Id, user.Email);

                // Obtener API Key activa del usuario (puede que no tenga ninguna si es nuevo)
                var userApiKey = await _dbContext.ApiKeys
                    .Where(ak => ak.UserId == user.Id && ak.IsActive)
                    .OrderByDescending(ak => ak.CreatedAt)
                    .FirstOrDefaultAsync();

                var registerResponse = new
                {
                    token = token,
                    user = new
                    {
                        id = user.Id.ToString(),
                        email = user.Email,
                        name = user.Name ?? user.Email
                    },
                    apiKey = userApiKey?.Key ?? (string?)null
                };

                if (userApiKey != null)
                {
                    _logger.LogInformation("API Key activa encontrada para nuevo usuario {UserId}: {ApiKey}", 
                        user.Id, 
                        userApiKey.Key.Substring(0, Math.Min(15, userApiKey.Key.Length)) + "...");
                }

                return Ok(registerResponse);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en register API");
                return StatusCode(500, new { message = "Error interno del servidor" });
            }
        }

        /// <summary>
        /// POST /api/auth/forgot-password
        /// Solicitar recuperación de contraseña
        /// </summary>
        [HttpPost("forgot-password")]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request.Email))
                {
                    return BadRequest(new { message = "Email es requerido" });
                }

                var success = await _authService.ForgotPasswordAsync(request.Email);

                // Por seguridad, siempre retornar el mismo mensaje
                return Ok(new { message = "Si el email existe en nuestro sistema, recibirás un enlace para restablecer tu contraseña." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en forgot-password API");
                return StatusCode(500, new { message = "Error interno del servidor" });
            }
        }

        /// <summary>
        /// POST /api/auth/social-login
        /// Login con proveedores sociales (Google, Microsoft)
        /// </summary>
        [HttpPost("social-login")]
        public async Task<IActionResult> SocialLogin([FromBody] ApiSocialLoginRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request.Provider) || string.IsNullOrEmpty(request.Token))
                {
                    return BadRequest(new { message = "Provider y token son requeridos" });
                }

                string? email = null;
                string? name = null;

                // Validar token y obtener información del usuario según el proveedor
                if (request.Provider.ToLower() == "google")
                {
                    try
                    {
                        using var httpClient = new HttpClient();
                        httpClient.DefaultRequestHeaders.Authorization = 
                            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", request.Token);
                        
                        var response = await httpClient.GetAsync("https://www.googleapis.com/oauth2/v2/userinfo");
                        if (response.IsSuccessStatusCode)
                        {
                            var json = await response.Content.ReadAsStringAsync();
                            var userInfo = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(json);
                            email = userInfo.TryGetProperty("email", out var emailProp) ? emailProp.GetString() : null;
                            name = userInfo.TryGetProperty("name", out var nameProp) ? nameProp.GetString() : null;
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Error validando token de Google");
                    }
                }
                else if (request.Provider.ToLower() == "microsoft")
                {
                    try
                    {
                        using var httpClient = new HttpClient();
                        httpClient.DefaultRequestHeaders.Authorization = 
                            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", request.Token);
                        
                        var response = await httpClient.GetAsync("https://graph.microsoft.com/v1.0/me");
                        if (response.IsSuccessStatusCode)
                        {
                            var json = await response.Content.ReadAsStringAsync();
                            var userInfo = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(json);
                            email = userInfo.TryGetProperty("mail", out var mailProp) ? mailProp.GetString() 
                                   : (userInfo.TryGetProperty("userPrincipalName", out var upnProp) ? upnProp.GetString() : null);
                            name = userInfo.TryGetProperty("displayName", out var nameProp) ? nameProp.GetString() : null;
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Error validando token de Microsoft");
                    }
                }
                else
                {
                    return BadRequest(new { message = "Provider no soportado. Use 'google' o 'microsoft'" });
                }

                if (string.IsNullOrEmpty(email))
                {
                    return Unauthorized(new { message = "Token inválido o expirado" });
                }

                // Buscar o crear usuario
                var user = await _dbContext.Users
                    .FirstOrDefaultAsync(u => u.Email.ToLower() == email.ToLower());

                if (user == null)
                {
                    // Crear nuevo usuario
                    user = new User
                    {
                        Email = email.ToLower(),
                        PasswordHash = "", // No hay contraseña para OAuth
                        Name = name ?? email,
                        PlanType = "free",
                        IsEmailVerified = true,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                        LastLoginAt = DateTime.UtcNow
                    };
                    _dbContext.Users.Add(user);
                    await _dbContext.SaveChangesAsync();
                }
                else
                {
                    // Actualizar usuario existente
                    user.Name = name ?? user.Name ?? email;
                    user.LastLoginAt = DateTime.UtcNow;
                    user.IsEmailVerified = true;
                    user.UpdatedAt = DateTime.UtcNow;
                    await _dbContext.SaveChangesAsync();
                }

                // Generar token
                var token = _tokenService.GenerateToken(user);
                _logger.LogInformation("Token generado para usuario social {UserId} ({Email})", user.Id, user.Email);

                // Obtener API Key activa del usuario
                var userApiKey = await _dbContext.ApiKeys
                    .Where(ak => ak.UserId == user.Id && ak.IsActive)
                    .OrderByDescending(ak => ak.CreatedAt)
                    .FirstOrDefaultAsync();

                var socialResponse = new
                {
                    token = token,
                    user = new
                    {
                        id = user.Id.ToString(),
                        email = user.Email,
                        name = user.Name ?? user.Email
                    },
                    apiKey = userApiKey?.Key ?? (string?)null
                };

                if (userApiKey != null)
                {
                    _logger.LogInformation("API Key activa encontrada para usuario social {UserId}: {ApiKey}", 
                        user.Id, 
                        userApiKey.Key.Substring(0, Math.Min(15, userApiKey.Key.Length)) + "...");
                }
                else
                {
                    _logger.LogInformation("Usuario social {UserId} no tiene API Key activa", user.Id);
                }

                return Ok(socialResponse);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en social-login API");
                return StatusCode(500, new { message = "Error interno del servidor" });
            }
        }
    }
}
