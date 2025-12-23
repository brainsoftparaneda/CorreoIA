using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using EmailAIReplyAssistant.Data;
using EmailAIReplyAssistant.Data.Models;
using EmailAIReplyAssistant.Models.Requests;
using System.Security.Cryptography;
using System.Text;

namespace EmailAIReplyAssistant.Core.Services
{
    public class AuthService : IAuthService
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<AuthService> _logger;
        private readonly IEmailVerificationService _emailVerificationService;

        public AuthService(
            ApplicationDbContext dbContext,
            ILogger<AuthService> logger,
            IEmailVerificationService emailVerificationService)
        {
            _dbContext = dbContext;
            _logger = logger;
            _emailVerificationService = emailVerificationService;
        }

        public async Task<(bool Success, string? ErrorMessage, int? UserId)> RegisterAsync(RegisterRequest request)
        {
            try
            {
                // Verificar si el email ya existe
                var existingUser = await _dbContext.Users
                    .FirstOrDefaultAsync(u => u.Email.ToLower() == request.Email.ToLower());

                if (existingUser != null)
                {
                    return (false, "El email ya está registrado", null);
                }

                // Crear nuevo usuario
                var user = new User
                {
                    Email = request.Email.ToLower(),
                    PasswordHash = HashPassword(request.Password),
                    Name = request.Name,
                    PlanType = request.PlanType ?? "free",
                    IsEmailVerified = false,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                // Generar token de verificación
                user.EmailVerificationToken = GenerateVerificationToken();
                user.EmailVerificationTokenExpiresAt = DateTime.UtcNow.AddDays(7); // Token válido por 7 días

                _dbContext.Users.Add(user);
                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("Usuario registrado: {Email}, ID: {UserId}", user.Email, user.Id);

                // Enviar email de verificación
                try
                {
                    await _emailVerificationService.SendVerificationEmailAsync(user.Email, user.EmailVerificationToken, user.Name);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error enviando email de verificación para {Email}", user.Email);
                    // No fallar el registro si falla el envío del email
                }

                return (true, null, user.Id);
            }
            catch (DbUpdateException dbEx)
            {
                _logger.LogError(dbEx, "Error de base de datos registrando usuario: {Email}", request.Email);
                
                // Verificar si es un error de clave duplicada
                if (dbEx.InnerException?.Message?.Contains("Duplicate entry") == true || 
                    dbEx.InnerException?.Message?.Contains("UNIQUE constraint") == true)
                {
                    return (false, "El email ya está registrado", null);
                }
                
                return (false, "Error al guardar el usuario en la base de datos. Por favor, intenta nuevamente.", null);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error registrando usuario: {Email}, Error: {ErrorMessage}", request.Email, ex.Message);
                
                // Mensaje más específico según el tipo de error
                var errorMessage = ex.Message.Contains("Email") 
                    ? "Error con el email proporcionado. Por favor, verifica que sea válido."
                    : "Error al registrar usuario. Por favor, intenta nuevamente.";
                
                return (false, errorMessage, null);
            }
        }

        public async Task<(bool Success, string? ErrorMessage, int? UserId)> LoginAsync(LoginRequest request)
        {
            try
            {
                var user = await _dbContext.Users
                    .FirstOrDefaultAsync(u => u.Email.ToLower() == request.Email.ToLower());

                if (user == null)
                {
                    return (false, "Email o contraseña incorrectos", null);
                }

                if (!user.IsActive)
                {
                    return (false, "Tu cuenta ha sido desactivada. Contacta al administrador.", null);
                }

                // Verificar contraseña
                if (!VerifyPassword(request.Password, user.PasswordHash))
                {
                    return (false, "Email o contraseña incorrectos", null);
                }

                // Actualizar último login
                user.LastLoginAt = DateTime.UtcNow;
                user.UpdatedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("Usuario autenticado: {Email}, ID: {UserId}", user.Email, user.Id);

                return (true, null, user.Id);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en login: {Email}", request.Email);
                return (false, "Error al iniciar sesión. Por favor, intenta nuevamente.", null);
            }
        }

        public async Task<bool> VerifyEmailAsync(string token)
        {
            try
            {
                var user = await _dbContext.Users
                    .FirstOrDefaultAsync(u => u.EmailVerificationToken == token);

                if (user == null)
                {
                    return false;
                }

                if (user.EmailVerificationTokenExpiresAt.HasValue && 
                    user.EmailVerificationTokenExpiresAt.Value < DateTime.UtcNow)
                {
                    return false; // Token expirado
                }

                user.IsEmailVerified = true;
                user.EmailVerificationToken = null;
                user.EmailVerificationTokenExpiresAt = null;
                user.UpdatedAt = DateTime.UtcNow;

                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("Email verificado: {Email}, ID: {UserId}", user.Email, user.Id);

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error verificando email con token: {Token}", token);
                return false;
            }
        }

        public async Task<bool> ResendVerificationEmailAsync(string email)
        {
            try
            {
                var user = await _dbContext.Users
                    .FirstOrDefaultAsync(u => u.Email.ToLower() == email.ToLower());

                if (user == null)
                {
                    return false;
                }

                if (user.IsEmailVerified)
                {
                    return false; // Ya está verificado
                }

                // Generar nuevo token
                user.EmailVerificationToken = GenerateVerificationToken();
                user.EmailVerificationTokenExpiresAt = DateTime.UtcNow.AddDays(7);
                user.UpdatedAt = DateTime.UtcNow;

                await _dbContext.SaveChangesAsync();

                // Enviar email
                await _emailVerificationService.SendVerificationEmailAsync(user.Email, user.EmailVerificationToken, user.Name);

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error reenviando email de verificación: {Email}", email);
                return false;
            }
        }

        public async Task<bool> IsEmailVerifiedAsync(int userId)
        {
            var user = await _dbContext.Users.FindAsync(userId);
            return user?.IsEmailVerified ?? false;
        }

        public async Task<bool> ForgotPasswordAsync(string email)
        {
            try
            {
                var user = await _dbContext.Users
                    .FirstOrDefaultAsync(u => u.Email.ToLower() == email.ToLower());

                if (user == null)
                {
                    // Por seguridad, no revelar si el email existe o no
                    return true;
                }

                // Generar token de reset
                user.PasswordResetToken = GenerateVerificationToken();
                user.PasswordResetTokenExpiresAt = DateTime.UtcNow.AddHours(24); // Token válido por 24 horas
                user.UpdatedAt = DateTime.UtcNow;

                await _dbContext.SaveChangesAsync();

                // Enviar email con link de reset
                // TODO: Implementar servicio de email para enviar link de reset
                _logger.LogInformation("Token de reset generado para {Email}", user.Email);

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generando token de reset para {Email}", email);
                return false;
            }
        }

        public async Task<(bool Success, string? ErrorMessage)> ResetPasswordAsync(string token, string newPassword)
        {
            try
            {
                var user = await _dbContext.Users
                    .FirstOrDefaultAsync(u => u.PasswordResetToken == token);

                if (user == null)
                {
                    return (false, "Token inválido o expirado");
                }

                if (user.PasswordResetTokenExpiresAt.HasValue && 
                    user.PasswordResetTokenExpiresAt.Value < DateTime.UtcNow)
                {
                    return (false, "El token ha expirado. Por favor, solicita un nuevo link de recuperación.");
                }

                // Actualizar contraseña
                user.PasswordHash = HashPassword(newPassword);
                user.PasswordResetToken = null;
                user.PasswordResetTokenExpiresAt = null;
                user.UpdatedAt = DateTime.UtcNow;

                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("Contraseña restablecida para usuario {Email}, ID: {UserId}", user.Email, user.Id);

                return (true, null);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error restableciendo contraseña con token: {Token}", token);
                return (false, "Error al restablecer la contraseña. Por favor, intenta nuevamente.");
            }
        }

        private string HashPassword(string password)
        {
            using var sha256 = SHA256.Create();
            var hashedBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
            return Convert.ToBase64String(hashedBytes);
        }

        private bool VerifyPassword(string password, string hash)
        {
            var passwordHash = HashPassword(password);
            return passwordHash == hash;
        }

        private string GenerateVerificationToken()
        {
            var bytes = new byte[32];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(bytes);
            return Convert.ToBase64String(bytes).Replace("+", "-").Replace("/", "_").Replace("=", "");
        }
    }
}

