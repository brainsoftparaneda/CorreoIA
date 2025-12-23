using System.Net.Http.Headers;
using System.Web;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using EmailAIReplyAssistant.Models;
using System.Text.Json;

namespace EmailAIReplyAssistant.Core.Services
{
    public class GmailAuthService : IEmailService
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ILogger<GmailAuthService> _logger;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly string[] _scopes = new[] { 
            "https://www.googleapis.com/auth/gmail.readonly",
            "https://www.googleapis.com/auth/gmail.send",
            "https://www.googleapis.com/auth/userinfo.email",
            "https://www.googleapis.com/auth/userinfo.profile"
        };

        public GmailAuthService(
            IConfiguration configuration,
            IHttpContextAccessor httpContextAccessor,
            ILogger<GmailAuthService> logger,
            IHttpClientFactory httpClientFactory)
        {
            _configuration = configuration;
            _httpContextAccessor = httpContextAccessor;
            _logger = logger;
            _httpClientFactory = httpClientFactory;
        }

        #region Métodos de Autenticación

        public string GetLoginUrl(string redirectUri, string state = null, string? codeChallenge = null, string codeChallengeMethod = "S256")
        {
            var clientId = _configuration["GoogleOAuth:ClientId"];
            var encodedRedirectUri = HttpUtility.UrlEncode(redirectUri);
            var stateValue = state ?? Guid.NewGuid().ToString();
            var encodedState = HttpUtility.UrlEncode(stateValue);
            var scopes = string.Join(" ", _scopes);
            var encodedScopes = HttpUtility.UrlEncode(scopes);
            var pkceChallenge = string.IsNullOrEmpty(codeChallenge) ? string.Empty : $"&code_challenge={HttpUtility.UrlEncode(codeChallenge)}&code_challenge_method={HttpUtility.UrlEncode(codeChallengeMethod)}";
            
            // prompt=consent asegura que se solicite consentimiento cada vez, permitiendo usuarios arbitrarios
            // access_type=offline es necesario para obtener refresh tokens
            // include_granted_scopes=true permite que el usuario otorgue permisos a múltiples cuentas
            return $"https://accounts.google.com/o/oauth2/v2/auth?" +
                   $"client_id={clientId}" +
                   $"&redirect_uri={encodedRedirectUri}" +
                   $"&response_type=code" +
                   $"&scope={encodedScopes}" +
                   $"&access_type=offline" +
                   $"&prompt=consent" +
                   $"&include_granted_scopes=true" +
                   $"&state={encodedState}" +
                   pkceChallenge;
        }

        public async Task<string> ExchangeCodeForTokenAsync(string code, string redirectUri, string? codeVerifier = null)
        {
            try
            {
                var clientId = _configuration["GoogleOAuth:ClientId"];
                var clientSecret = _configuration["GoogleOAuth:ClientSecret"];

                var tokenEndpoint = "https://oauth2.googleapis.com/token";
                
                using var httpClient = _httpClientFactory.CreateClient();
                var parameters = new List<KeyValuePair<string, string>>
                {
                    new("client_id", clientId),
                    new("client_secret", clientSecret),
                    new("code", code),
                    new("redirect_uri", redirectUri),
                    new("grant_type", "authorization_code")
                };

                // PKCE
                if (!string.IsNullOrEmpty(codeVerifier))
                {
                    parameters.Add(new KeyValuePair<string, string>("code_verifier", codeVerifier));
                }

                var content = new FormUrlEncodedContent(parameters);

                var response = await httpClient.PostAsync(tokenEndpoint, content);
                var responseContent = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError("Error en token exchange: {StatusCode} - {Content}", 
                        response.StatusCode, responseContent);
                    throw new Exception($"Error en token exchange: {responseContent}");
                }

                var tokenResponse = JsonSerializer.Deserialize<JsonElement>(responseContent);
                var accessToken = tokenResponse.GetProperty("access_token").GetString();
                
                if (string.IsNullOrEmpty(accessToken))
                {
                    throw new Exception("No se pudo obtener el access token de la respuesta");
                }

                var expiresIn = tokenResponse.TryGetProperty("expires_in", out var expiresInProp) 
                    ? expiresInProp.GetInt32() 
                    : 3600;

                SaveTokenToSession(accessToken, expiresIn);

                var httpContext = _httpContextAccessor.HttpContext;
                if (httpContext != null)
                {
                    // Guardar refresh token si está disponible
                    if (tokenResponse.TryGetProperty("refresh_token", out var refreshTokenProp))
                    {
                        var refreshToken = refreshTokenProp.GetString();
                        if (!string.IsNullOrEmpty(refreshToken))
                        {
                            httpContext.Session.SetString("GmailRefreshToken", refreshToken);
                        }
                    }

                    // Guardar fecha de expiración del token
                    var expiryTime = DateTime.Now.AddSeconds(expiresIn - 300);
                    httpContext.Session.SetString("GmailTokenExpiry", expiryTime.ToString("O"));
                }

                return accessToken;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en exchange code");
                throw;
            }
        }

        public async Task<string> GetUserEmailFromTokenAsync(string accessToken)
        {
            try
            {
                if (string.IsNullOrEmpty(accessToken))
                {
                    _logger.LogWarning("Access token vacío al obtener email del usuario");
                    return "demo@usuario.com";
                }

                using var httpClient = _httpClientFactory.CreateClient();
                httpClient.DefaultRequestHeaders.Authorization = 
                    new AuthenticationHeaderValue("Bearer", accessToken);
                
                var response = await httpClient.GetAsync("https://www.googleapis.com/oauth2/v2/userinfo");
                
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Error obteniendo información del usuario: {StatusCode}", response.StatusCode);
                    return "demo@usuario.com";
                }

                var json = await response.Content.ReadAsStringAsync();
                var userInfo = JsonSerializer.Deserialize<JsonElement>(json);
                var email = userInfo.TryGetProperty("email", out var emailProp) 
                    ? emailProp.GetString() 
                    : "usuario@desconocido.com";
                
                // Actualizar email en sesión
                var httpContext = _httpContextAccessor.HttpContext;
                if (httpContext != null)
                {
                    httpContext.Session.SetString("UserEmail", email);
                    httpContext.Session.SetString("GmailUserEmail", email);
                }
                
                return email ?? "demo@usuario.com";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo email del usuario");
                return "demo@usuario.com";
            }
        }

        public async Task<(string Email, string? Name, string? Picture)> GetUserInfoFromTokenAsync(string accessToken)
        {
            try
            {
                if (string.IsNullOrEmpty(accessToken))
                {
                    _logger.LogWarning("Access token vacío al obtener información del usuario");
                    return ("demo@usuario.com", null, null);
                }

                using var httpClient = _httpClientFactory.CreateClient();
                httpClient.DefaultRequestHeaders.Authorization = 
                    new AuthenticationHeaderValue("Bearer", accessToken);
                
                var response = await httpClient.GetAsync("https://www.googleapis.com/oauth2/v2/userinfo");
                
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Error obteniendo información del usuario: {StatusCode}", response.StatusCode);
                    return ("demo@usuario.com", null, null);
                }

                var json = await response.Content.ReadAsStringAsync();
                var userInfo = JsonSerializer.Deserialize<JsonElement>(json);
                
                var email = userInfo.TryGetProperty("email", out var emailProp) 
                    ? emailProp.GetString() 
                    : "usuario@desconocido.com";
                
                var name = userInfo.TryGetProperty("name", out var nameProp) 
                    ? nameProp.GetString() 
                    : null;
                
                var picture = userInfo.TryGetProperty("picture", out var pictureProp) 
                    ? pictureProp.GetString() 
                    : null;
                
                // Actualizar email en sesión
                var httpContext = _httpContextAccessor.HttpContext;
                if (httpContext != null)
                {
                    httpContext.Session.SetString("UserEmail", email ?? "demo@usuario.com");
                    httpContext.Session.SetString("GmailUserEmail", email ?? "demo@usuario.com");
                    if (!string.IsNullOrEmpty(name))
                    {
                        httpContext.Session.SetString("UserName", name);
                    }
                }
                
                return (email ?? "demo@usuario.com", name, picture);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo información del usuario");
                return ("demo@usuario.com", null, null);
            }
        }

        public bool IsUserAuthenticated()
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null) return false;
            
            var accessToken = httpContext.Session.GetString("GmailAccessToken");
            var refreshToken = httpContext.Session.GetString("GmailRefreshToken");
            var tokenExpiry = httpContext.Session.GetString("GmailTokenExpiry");
            
            // Si hay refresh token, considerar autenticado aunque el access token esté expirado
            // (se renovará automáticamente cuando se necesite)
            if (!string.IsNullOrEmpty(refreshToken))
            {
                return true;
            }
            
            if (string.IsNullOrEmpty(accessToken) || string.IsNullOrEmpty(tokenExpiry))
                return false;
                
            if (DateTime.TryParse(tokenExpiry, out var expiryTime))
            {
                // Considerar autenticado si el token no ha expirado o expira en menos de 5 minutos
                // (se renovará automáticamente)
                return DateTime.Now < expiryTime.AddMinutes(5);
            }

            _logger.LogWarning("No se pudo parsear GmailTokenExpiry: {TokenExpiry}", tokenExpiry);
            return false;
        }

        public async Task<string> RefreshTokenAsync(string refreshToken)
        {
            try
            {
                if (string.IsNullOrEmpty(refreshToken))
                {
                    _logger.LogWarning("Refresh token vacío al intentar renovar token de Gmail");
                    throw new ArgumentException("Refresh token no puede ser vacío", nameof(refreshToken));
                }

                var clientId = _configuration["GoogleOAuth:ClientId"];
                var clientSecret = _configuration["GoogleOAuth:ClientSecret"];

                var tokenEndpoint = "https://oauth2.googleapis.com/token";
                
                using var httpClient = _httpClientFactory.CreateClient();
                var content = new FormUrlEncodedContent(new[]
                {
                    new KeyValuePair<string, string>("client_id", clientId),
                    new KeyValuePair<string, string>("client_secret", clientSecret),
                    new KeyValuePair<string, string>("refresh_token", refreshToken),
                    new KeyValuePair<string, string>("grant_type", "refresh_token")
                });

                var response = await httpClient.PostAsync(tokenEndpoint, content);
                var responseContent = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError("Error renovando token de Gmail: {StatusCode} - {Content}", 
                        response.StatusCode, responseContent);
                    throw new Exception($"Error renovando token: {responseContent}");
                }

                var tokenResponse = JsonSerializer.Deserialize<JsonElement>(responseContent);
                var accessToken = tokenResponse.GetProperty("access_token").GetString();
                
                if (string.IsNullOrEmpty(accessToken))
                {
                    throw new Exception("No se pudo obtener el access token renovado");
                }

                var expiresIn = tokenResponse.TryGetProperty("expires_in", out var expiresInProp) 
                    ? expiresInProp.GetInt32() 
                    : 3600;

                SaveTokenToSession(accessToken, expiresIn);

                // El refresh token puede venir en la respuesta, actualizarlo si está presente
                var httpContext = _httpContextAccessor.HttpContext;
                if (httpContext != null)
                {
                    if (tokenResponse.TryGetProperty("refresh_token", out var newRefreshTokenProp))
                    {
                        var newRefreshToken = newRefreshTokenProp.GetString();
                        if (!string.IsNullOrEmpty(newRefreshToken))
                        {
                            httpContext.Session.SetString("GmailRefreshToken", newRefreshToken);
                            _logger.LogInformation("Refresh token actualizado en sesión");
                        }
                    }
                }

                _logger.LogInformation("Token de Gmail renovado exitosamente");
                return accessToken;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error renovando token de Gmail");
                throw;
            }
        }

        public string GetAccessTokenFromSession()
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null) return string.Empty;

            var accessToken = httpContext.Session.GetString("GmailAccessToken");
            var tokenExpiry = httpContext.Session.GetString("GmailTokenExpiry");
            
            // Si no hay token, retornar vacío
            if (string.IsNullOrEmpty(accessToken))
            {
                return string.Empty;
            }

            // Si el token está expirado o está por expirar, intentar renovarlo
            if (!string.IsNullOrEmpty(tokenExpiry) && DateTime.TryParse(tokenExpiry, out var expiryTime))
            {
                // Renovar si está expirado o expira en menos de 5 minutos
                if (DateTime.Now >= expiryTime.AddMinutes(-5))
                {
                    var refreshToken = httpContext.Session.GetString("GmailRefreshToken");
                    if (!string.IsNullOrEmpty(refreshToken))
                    {
                        try
                        {
                            // Renovar de forma síncrona (esto es un problema de diseño, pero necesario para mantener compatibilidad)
                            var newToken = RefreshTokenAsync(refreshToken).GetAwaiter().GetResult();
                            _logger.LogInformation("Token de Gmail renovado automáticamente");
                            return newToken;
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "No se pudo renovar el token automáticamente, usando token existente");
                            // Continuar con el token existente aunque esté expirado
                        }
                    }
                }
            }

            return accessToken;
        }

        public async Task<string> GetAccessTokenAsync()
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null) return string.Empty;

            var accessToken = httpContext.Session.GetString("GmailAccessToken");
            var tokenExpiry = httpContext.Session.GetString("GmailTokenExpiry");
            
            // Si no hay token, retornar vacío
            if (string.IsNullOrEmpty(accessToken))
            {
                return string.Empty;
            }

            // Si el token está expirado o está por expirar, intentar renovarlo
            if (!string.IsNullOrEmpty(tokenExpiry) && DateTime.TryParse(tokenExpiry, out var expiryTime))
            {
                // Renovar si está expirado o expira en menos de 5 minutos
                if (DateTime.Now >= expiryTime.AddMinutes(-5))
                {
                    var refreshToken = httpContext.Session.GetString("GmailRefreshToken");
                    if (!string.IsNullOrEmpty(refreshToken))
                    {
                        try
                        {
                            var newToken = await RefreshTokenAsync(refreshToken);
                            _logger.LogInformation("Token de Gmail renovado automáticamente");
                            return newToken;
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "No se pudo renovar el token automáticamente, usando token existente");
                            // Continuar con el token existente aunque esté expirado
                        }
                    }
                }
            }

            return accessToken;
        }

        public void SaveTokenToSession(string accessToken, int expiresInSeconds = 3600)
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null) return;
            
            httpContext.Session.SetString("GmailAccessToken", accessToken);
            httpContext.Session.SetString("GmailTokenExpiry", 
                DateTime.Now.AddSeconds(expiresInSeconds - 300).ToString("O"));
            httpContext.Session.SetString("GmailIsAuthenticated", "true");
        }

        public void Logout()
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null) return;
            
            httpContext.Session.Remove("GmailAccessToken");
            httpContext.Session.Remove("GmailTokenExpiry");
            httpContext.Session.Remove("GmailRefreshToken");
            httpContext.Session.Remove("UserEmail");
            httpContext.Session.Remove("GmailIsAuthenticated");
        }

        #endregion

        #region Implementación de IEmailService

        public async Task<List<EmailMessage>> GetInboxEmailsAsync(int top = 50)
        {
            try
            {
                if (!IsUserAuthenticated())
                {
                    _logger.LogWarning("Usuario no autenticado, retornando lista vacía");
                    return new List<EmailMessage>();
                }

                var accessToken = await GetAccessTokenAsync();
                if (string.IsNullOrEmpty(accessToken))
                {
                    _logger.LogWarning("Token de acceso no disponible");
                    throw new UnauthorizedAccessException("Token de acceso no disponible");
                }

                using var httpClient = _httpClientFactory.CreateClient();
                httpClient.DefaultRequestHeaders.Authorization = 
                    new AuthenticationHeaderValue("Bearer", accessToken);
                
                _logger.LogInformation("Obteniendo {Count} emails del inbox de Gmail", top);
                
                var url = $"https://gmail.googleapis.com/gmail/v1/users/me/messages?maxResults={top}&q=in:inbox";
                var response = await httpClient.GetAsync(url);
                
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError("Error obteniendo lista de mensajes: {StatusCode}", response.StatusCode);
                    throw new HttpRequestException($"Error obteniendo emails: {response.StatusCode}");
                }

                var json = await response.Content.ReadAsStringAsync();
                var messagesList = JsonSerializer.Deserialize<JsonElement>(json);
                
                if (!messagesList.TryGetProperty("messages", out var messagesArray))
                {
                    _logger.LogInformation("No se encontraron emails en el inbox");
                    return new List<EmailMessage>();
                }

                var emailMessages = new List<EmailMessage>();
                var messageIds = messagesArray.EnumerateArray().Take(top).ToList();

                foreach (var messageIdElement in messageIds)
                {
                    var messageId = messageIdElement.GetProperty("id").GetString();
                    if (string.IsNullOrEmpty(messageId)) continue;

                    try
                    {
                        var messageUrl = $"https://gmail.googleapis.com/gmail/v1/users/me/messages/{messageId}?format=full";
                        var messageResponse = await httpClient.GetAsync(messageUrl);
                        
                        if (messageResponse.IsSuccessStatusCode)
                        {
                            var messageJson = await messageResponse.Content.ReadAsStringAsync();
                            var message = JsonSerializer.Deserialize<JsonElement>(messageJson);
                            
                            emailMessages.Add(ParseGmailMessage(message));
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Error obteniendo mensaje {MessageId}", messageId);
                    }
                }

                if (emailMessages.Any())
                {
                    _logger.LogInformation("Encontrados {Count} emails reales de Gmail", emailMessages.Count);
                    return emailMessages.OrderByDescending(e => e.ReceivedDateTime).ToList();
                }

                _logger.LogInformation("No se encontraron emails en el inbox de Gmail");
                return new List<EmailMessage>();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo emails de Gmail");
                throw; // Lanzar la excepción en lugar de devolver datos demo
            }
        }

        public async Task<EmailMessage> GetEmailByIdAsync(string id)
        {
            try
            {
                if (string.IsNullOrEmpty(id))
                {
                    _logger.LogWarning("ID de email vacío");
                    throw new ArgumentException("ID de email no puede ser vacío", nameof(id));
                }

                if (!IsUserAuthenticated())
                {
                    _logger.LogWarning("Usuario no autenticado");
                    throw new UnauthorizedAccessException("Usuario no autenticado");
                }

                var accessToken = await GetAccessTokenAsync();
                if (string.IsNullOrEmpty(accessToken))
                {
                    _logger.LogWarning("Token de acceso no disponible");
                    throw new UnauthorizedAccessException("Token de acceso no disponible");
                }

                using var httpClient = _httpClientFactory.CreateClient();
                httpClient.DefaultRequestHeaders.Authorization = 
                    new AuthenticationHeaderValue("Bearer", accessToken);
                
                _logger.LogInformation("Obteniendo email de Gmail con ID: {EmailId}", id);
                
                var url = $"https://gmail.googleapis.com/gmail/v1/users/me/messages/{id}?format=full";
                var response = await httpClient.GetAsync(url);
                
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Email con ID {EmailId} no encontrado", id);
                    throw new KeyNotFoundException($"Email con ID {id} no encontrado");
                }

                var json = await response.Content.ReadAsStringAsync();
                var message = JsonSerializer.Deserialize<JsonElement>(json);
                
                return ParseGmailMessage(message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo email por ID: {EmailId}", id);
                throw; // Lanzar la excepción en lugar de devolver datos demo
            }
        }

        public async Task<byte[]?> GetEmbeddedImageAsync(string emailId, string contentId)
        {
            try
            {
                if (string.IsNullOrEmpty(emailId) || string.IsNullOrEmpty(contentId))
                {
                    _logger.LogWarning("EmailId o ContentId vacío");
                    return null;
                }

                if (!IsUserAuthenticated())
                {
                    _logger.LogWarning("Usuario no autenticado");
                    throw new UnauthorizedAccessException("Usuario no autenticado");
                }

                var accessToken = await GetAccessTokenAsync();
                if (string.IsNullOrEmpty(accessToken))
                {
                    _logger.LogWarning("Token de acceso no disponible");
                    throw new UnauthorizedAccessException("Token de acceso no disponible");
                }

                using var httpClient = _httpClientFactory.CreateClient();
                httpClient.DefaultRequestHeaders.Authorization = 
                    new AuthenticationHeaderValue("Bearer", accessToken);
                
                _logger.LogInformation("Obteniendo imagen embebida para email {EmailId}, Content-ID: {ContentId}", emailId, contentId);
                
                // Obtener el mensaje completo con todas las partes
                var url = $"https://gmail.googleapis.com/gmail/v1/users/me/messages/{emailId}?format=full";
                var response = await httpClient.GetAsync(url);
                
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("No se pudo obtener el mensaje {EmailId}", emailId);
                    return null;
                }

                var json = await response.Content.ReadAsStringAsync();
                var message = JsonSerializer.Deserialize<JsonElement>(json);
                
                // Normalizar el Content-ID (puede venir con o sin < >)
                var normalizedContentId = contentId.Trim('<', '>');
                
                // Buscar en las partes del mensaje
                if (message.TryGetProperty("payload", out var payload))
                {
                    // Función recursiva para buscar en todas las partes
                    byte[]? FindImageInParts(JsonElement parts)
                    {
                        if (parts.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var part in parts.EnumerateArray())
                            {
                                // Verificar si esta parte tiene el Content-ID que buscamos
                                if (part.TryGetProperty("headers", out var headers))
                                {
                                    string? partContentId = null;
                                    foreach (var header in headers.EnumerateArray())
                                    {
                                        if (header.TryGetProperty("name", out var name) && 
                                            name.GetString()?.Equals("Content-ID", StringComparison.OrdinalIgnoreCase) == true)
                                        {
                                            if (header.TryGetProperty("value", out var value))
                                            {
                                                partContentId = value.GetString()?.Trim('<', '>');
                                                break;
                                            }
                                        }
                                    }
                                    
                                    if (!string.IsNullOrEmpty(partContentId) && 
                                        partContentId.Equals(normalizedContentId, StringComparison.OrdinalIgnoreCase))
                                    {
                                        // Esta es la parte que buscamos, obtener su contenido
                                        if (part.TryGetProperty("body", out var body) &&
                                            body.TryGetProperty("data", out var data))
                                        {
                                            var base64Data = data.GetString();
                                            if (!string.IsNullOrEmpty(base64Data))
                                            {
                                                try
                                                {
                                                    // Gmail usa URL-safe base64, necesitamos convertir
                                                    var bytes = Convert.FromBase64String(
                                                        base64Data.Replace("-", "+").Replace("_", "/"));
                                                    _logger.LogInformation("Imagen embebida encontrada: {ContentId}, tamaño: {Size} bytes", contentId, bytes.Length);
                                                    return bytes;
                                                }
                                                catch (Exception ex)
                                                {
                                                    _logger.LogError(ex, "Error decodificando base64 para Content-ID: {ContentId}", contentId);
                                                }
                                            }
                                        }
                                    }
                                }
                                
                                // Buscar recursivamente en sub-partes
                                if (part.TryGetProperty("parts", out var subParts))
                                {
                                    var result = FindImageInParts(subParts);
                                    if (result != null)
                                    {
                                        return result;
                                    }
                                }
                            }
                        }
                        return null;
                    }
                    
                    // Buscar en las partes principales
                    if (payload.TryGetProperty("parts", out var mainParts))
                    {
                        return FindImageInParts(mainParts);
                    }
                    
                    // Si no hay partes, el body puede estar directamente en payload
                    if (payload.TryGetProperty("headers", out var payloadHeaders))
                    {
                        string? payloadContentId = null;
                        foreach (var header in payloadHeaders.EnumerateArray())
                        {
                            if (header.TryGetProperty("name", out var name) && 
                                name.GetString()?.Equals("Content-ID", StringComparison.OrdinalIgnoreCase) == true)
                            {
                                if (header.TryGetProperty("value", out var value))
                                {
                                    payloadContentId = value.GetString()?.Trim('<', '>');
                                    break;
                                }
                            }
                        }
                        
                        if (!string.IsNullOrEmpty(payloadContentId) && 
                            payloadContentId.Equals(normalizedContentId, StringComparison.OrdinalIgnoreCase))
                        {
                            if (payload.TryGetProperty("body", out var payloadBody) &&
                                payloadBody.TryGetProperty("data", out var payloadData))
                            {
                                var base64Data = payloadData.GetString();
                                if (!string.IsNullOrEmpty(base64Data))
                                {
                                    try
                                    {
                                        var bytes = Convert.FromBase64String(
                                            base64Data.Replace("-", "+").Replace("_", "/"));
                                        _logger.LogInformation("Imagen embebida encontrada en payload principal: {ContentId}, tamaño: {Size} bytes", contentId, bytes.Length);
                                        return bytes;
                                    }
                                    catch (Exception ex)
                                    {
                                        _logger.LogError(ex, "Error decodificando base64 para Content-ID: {ContentId}", contentId);
                                    }
                                }
                            }
                        }
                    }
                }
                
                _logger.LogWarning("No se encontró imagen embebida con Content-ID: {ContentId} para email {EmailId}", contentId, emailId);
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo imagen embebida para email {EmailId}, Content-ID: {ContentId}", emailId, contentId);
                return null;
            }
        }

        public async Task<List<EmailAttachment>> GetAttachmentsAsync(string emailId)
        {
            try
            {
                if (string.IsNullOrEmpty(emailId))
                {
                    _logger.LogWarning("EmailId vacío");
                    return new List<EmailAttachment>();
                }

                if (!IsUserAuthenticated())
                {
                    _logger.LogWarning("Usuario no autenticado");
                    throw new UnauthorizedAccessException("Usuario no autenticado");
                }

                var accessToken = await GetAccessTokenAsync();
                if (string.IsNullOrEmpty(accessToken))
                {
                    _logger.LogWarning("Token de acceso no disponible");
                    throw new UnauthorizedAccessException("Token de acceso no disponible");
                }

                using var httpClient = _httpClientFactory.CreateClient();
                httpClient.DefaultRequestHeaders.Authorization = 
                    new AuthenticationHeaderValue("Bearer", accessToken);
                
                _logger.LogInformation("Obteniendo adjuntos para email {EmailId}", emailId);
                
                // Obtener el mensaje completo con todas las partes
                var url = $"https://gmail.googleapis.com/gmail/v1/users/me/messages/{emailId}?format=full";
                var response = await httpClient.GetAsync(url);
                
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("No se pudo obtener el mensaje {EmailId}", emailId);
                    return new List<EmailAttachment>();
                }

                var json = await response.Content.ReadAsStringAsync();
                var message = JsonSerializer.Deserialize<JsonElement>(json);
                
                var attachments = new List<EmailAttachment>();
                var attachmentIndex = 0;
                
                // Función recursiva para buscar adjuntos en todas las partes
                void FindAttachmentsInParts(JsonElement parts)
                {
                    if (parts.ValueKind != JsonValueKind.Array)
                        return;
                    
                    foreach (var part in parts.EnumerateArray())
                    {
                        // Si tiene filename, es un adjunto
                        if (part.TryGetProperty("filename", out var filenameElement) && 
                            !string.IsNullOrEmpty(filenameElement.GetString()))
                        {
                            var filename = filenameElement.GetString() ?? "Sin nombre";
                            var mimeType = part.TryGetProperty("mimeType", out var mimeTypeElement) 
                                ? mimeTypeElement.GetString() ?? "application/octet-stream" 
                                : "application/octet-stream";
                            
                            var body = part.TryGetProperty("body", out var bodyElement) ? bodyElement : default;
                            var attachmentId = body.TryGetProperty("attachmentId", out var attachmentIdElement) 
                                ? attachmentIdElement.GetString() ?? string.Empty 
                                : $"attachment_{attachmentIndex}";
                            
                            var size = body.TryGetProperty("size", out var sizeElement) 
                                ? sizeElement.GetInt64() 
                                : 0;
                            
                            var contentId = part.TryGetProperty("headers", out var headersElement)
                                ? GetHeaderValue(headersElement, "Content-ID")
                                : null;
                            
                            attachments.Add(new EmailAttachment
                            {
                                Id = attachmentId,
                                Name = filename,
                                ContentType = mimeType,
                                Size = size,
                                IsInline = !string.IsNullOrEmpty(contentId),
                                ContentId = contentId
                            });
                            
                            attachmentIndex++;
                        }
                        
                        // Buscar recursivamente en sub-partes
                        if (part.TryGetProperty("parts", out var subParts))
                        {
                            FindAttachmentsInParts(subParts);
                        }
                    }
                }
                
                // Función helper para obtener valores de headers
                string? GetHeaderValue(JsonElement headers, string name)
                {
                    foreach (var header in headers.EnumerateArray())
                    {
                        if (header.TryGetProperty("name", out var headerName) &&
                            headerName.GetString()?.Equals(name, StringComparison.OrdinalIgnoreCase) == true)
                        {
                            if (header.TryGetProperty("value", out var headerValue))
                            {
                                return headerValue.GetString();
                            }
                        }
                    }
                    return null;
                }
                
                // Buscar adjuntos en las partes del mensaje
                if (message.TryGetProperty("payload", out var payload))
                {
                    if (payload.TryGetProperty("parts", out var parts))
                    {
                        FindAttachmentsInParts(parts);
                    }
                    // Si no hay partes, verificar si el mensaje completo es un adjunto
                    else if (payload.TryGetProperty("filename", out var mainFilename) && 
                             !string.IsNullOrEmpty(mainFilename.GetString()))
                    {
                        var filename = mainFilename.GetString() ?? "Sin nombre";
                        var mimeType = payload.TryGetProperty("mimeType", out var mainMimeType) 
                            ? mainMimeType.GetString() ?? "application/octet-stream" 
                            : "application/octet-stream";
                        
                        var body = payload.TryGetProperty("body", out var mainBody) ? mainBody : default;
                        var attachmentId = body.TryGetProperty("attachmentId", out var mainAttachmentId) 
                            ? mainAttachmentId.GetString() ?? "attachment_0" 
                            : "attachment_0";
                        
                        var size = body.TryGetProperty("size", out var mainSize) 
                            ? mainSize.GetInt64() 
                            : 0;
                        
                        attachments.Add(new EmailAttachment
                        {
                            Id = attachmentId,
                            Name = filename,
                            ContentType = mimeType,
                            Size = size,
                            IsInline = false,
                            ContentId = null
                        });
                    }
                }

                _logger.LogInformation("Encontrados {Count} adjuntos para email {EmailId}", attachments.Count, emailId);
                return attachments;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo adjuntos para email {EmailId}", emailId);
                return new List<EmailAttachment>();
            }
        }

        public async Task<byte[]?> GetAttachmentAsync(string emailId, string attachmentId)
        {
            try
            {
                if (string.IsNullOrEmpty(emailId) || string.IsNullOrEmpty(attachmentId))
                {
                    _logger.LogWarning("EmailId o AttachmentId vacío");
                    return null;
                }

                if (!IsUserAuthenticated())
                {
                    _logger.LogWarning("Usuario no autenticado");
                    throw new UnauthorizedAccessException("Usuario no autenticado");
                }

                var accessToken = await GetAccessTokenAsync();
                if (string.IsNullOrEmpty(accessToken))
                {
                    _logger.LogWarning("Token de acceso no disponible");
                    throw new UnauthorizedAccessException("Token de acceso no disponible");
                }

                using var httpClient = _httpClientFactory.CreateClient();
                httpClient.DefaultRequestHeaders.Authorization = 
                    new AuthenticationHeaderValue("Bearer", accessToken);
                
                _logger.LogInformation("Obteniendo adjunto {AttachmentId} para email {EmailId}", attachmentId, emailId);
                
                // Obtener el adjunto desde Gmail API
                var url = $"https://gmail.googleapis.com/gmail/v1/users/me/messages/{emailId}/attachments/{attachmentId}";
                var response = await httpClient.GetAsync(url);
                
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("No se pudo obtener el adjunto {AttachmentId} para email {EmailId}", attachmentId, emailId);
                    return null;
                }

                var json = await response.Content.ReadAsStringAsync();
                var attachmentData = JsonSerializer.Deserialize<JsonElement>(json);
                
                if (attachmentData.TryGetProperty("data", out var dataElement))
                {
                    var base64Data = dataElement.GetString();
                    if (!string.IsNullOrEmpty(base64Data))
                    {
                        // Gmail usa URL-safe base64, necesitamos convertir
                        var base64 = base64Data.Replace("-", "+").Replace("_", "/");
                        // Agregar padding si es necesario
                        switch (base64.Length % 4)
                        {
                            case 2: base64 += "=="; break;
                            case 3: base64 += "="; break;
                        }
                        
                        var bytes = Convert.FromBase64String(base64);
                        _logger.LogInformation("Adjunto obtenido: {AttachmentId}, tamaño: {Size} bytes", attachmentId, bytes.Length);
                        return bytes;
                    }
                }

                _logger.LogWarning("No se encontró contenido para el adjunto {AttachmentId} del email {EmailId}", attachmentId, emailId);
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo adjunto {AttachmentId} para email {EmailId}", attachmentId, emailId);
                return null;
            }
        }

        public async Task<bool> SendReplyAsync(EmailReply reply)
        {
            try
            {
                if (reply == null || string.IsNullOrEmpty(reply.OriginalEmailId))
                {
                    _logger.LogError("EmailReply es null o OriginalEmailId es vacío");
                    return false;
                }

                if (!IsUserAuthenticated())
                {
                    _logger.LogWarning("Usuario no autenticado, simulación de envío");
                    await Task.Delay(500);
                    return true;
                }

                var accessToken = GetAccessTokenFromSession();
                if (string.IsNullOrEmpty(accessToken))
                {
                    return false;
                }

                // Obtener el email original
                var originalMessage = await GetEmailByIdAsync(reply.OriginalEmailId);
                if (originalMessage == null)
                {
                    _logger.LogError("No se encontró el email original con ID: {EmailId}", reply.OriginalEmailId);
                    return false;
                }

                // Crear el mensaje de respuesta
                var to = originalMessage.From;
                var subject = originalMessage.Subject.StartsWith("Re:") 
                    ? originalMessage.Subject 
                    : $"Re: {originalMessage.Subject}";
                
                var rawMessage = CreateRawEmailMessage(to, subject, reply.ReplyContent);
                
                using var httpClient = _httpClientFactory.CreateClient();
                httpClient.DefaultRequestHeaders.Authorization = 
                    new AuthenticationHeaderValue("Bearer", accessToken);
                
                var content = new StringContent(JsonSerializer.Serialize(new { raw = rawMessage }), 
                    System.Text.Encoding.UTF8, "application/json");
                
                var response = await httpClient.PostAsync(
                    "https://gmail.googleapis.com/gmail/v1/users/me/messages/send", 
                    content);
                
                if (response.IsSuccessStatusCode)
                {
                    _logger.LogInformation("Respuesta enviada exitosamente a {RecipientEmail}", to);
                    return true;
                }

                _logger.LogError("Error enviando respuesta: {StatusCode}", response.StatusCode);
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error enviando respuesta");
                return false;
            }
        }

        public async Task<List<EmailMessage>> SearchEmailsAsync(string query)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(query))
                {
                    return new List<EmailMessage>();
                }

                if (!IsUserAuthenticated())
                {
                    _logger.LogWarning("Usuario no autenticado para búsqueda");
                    return new List<EmailMessage>();
                }

                var accessToken = GetAccessTokenFromSession();
                if (string.IsNullOrEmpty(accessToken))
                {
                    return new List<EmailMessage>();
                }

                using var httpClient = _httpClientFactory.CreateClient();
                httpClient.DefaultRequestHeaders.Authorization = 
                    new AuthenticationHeaderValue("Bearer", accessToken);
                
                var url = $"https://gmail.googleapis.com/gmail/v1/users/me/messages?maxResults=50&q={Uri.EscapeDataString(query)}";
                var response = await httpClient.GetAsync(url);
                
                if (!response.IsSuccessStatusCode)
                {
                    return new List<EmailMessage>();
                }

                var json = await response.Content.ReadAsStringAsync();
                var messagesList = JsonSerializer.Deserialize<JsonElement>(json);
                
                if (!messagesList.TryGetProperty("messages", out var messagesArray))
                {
                    return new List<EmailMessage>();
                }

                var emailMessages = new List<EmailMessage>();
                foreach (var messageIdElement in messagesArray.EnumerateArray())
                {
                    var messageId = messageIdElement.GetProperty("id").GetString();
                    if (string.IsNullOrEmpty(messageId)) continue;

                    try
                    {
                        var messageUrl = $"https://gmail.googleapis.com/gmail/v1/users/me/messages/{messageId}?format=full";
                        var messageResponse = await httpClient.GetAsync(messageUrl);
                        
                        if (messageResponse.IsSuccessStatusCode)
                        {
                            var messageJson = await messageResponse.Content.ReadAsStringAsync();
                            var message = JsonSerializer.Deserialize<JsonElement>(messageJson);
                            emailMessages.Add(ParseGmailMessage(message));
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Error obteniendo mensaje {MessageId}", messageId);
                    }
                }

                return emailMessages.OrderByDescending(e => e.ReceivedDateTime).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error buscando emails con query: {Query}", query);
                return new List<EmailMessage>();
            }
        }

        public async Task<bool> DeleteEmailAsync(string emailId)
        {
            try
            {
                if (string.IsNullOrEmpty(emailId))
                {
                    return false;
                }

                if (!IsUserAuthenticated())
                {
                    return true; // Simular éxito en demo
                }

                var accessToken = GetAccessTokenFromSession();
                if (string.IsNullOrEmpty(accessToken))
                {
                    return false;
                }

                using var httpClient = _httpClientFactory.CreateClient();
                httpClient.DefaultRequestHeaders.Authorization = 
                    new AuthenticationHeaderValue("Bearer", accessToken);
                
                var response = await httpClient.DeleteAsync(
                    $"https://gmail.googleapis.com/gmail/v1/users/me/messages/{emailId}");
                
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error eliminando correo {EmailId}", emailId);
                return false;
            }
        }

        public async Task<bool> ArchiveEmailAsync(string emailId)
        {
            try
            {
                if (string.IsNullOrEmpty(emailId))
                {
                    return false;
                }

                if (!IsUserAuthenticated())
                {
                    return true; // Simular éxito en demo
                }

                var accessToken = GetAccessTokenFromSession();
                if (string.IsNullOrEmpty(accessToken))
                {
                    return false;
                }

                using var httpClient = _httpClientFactory.CreateClient();
                httpClient.DefaultRequestHeaders.Authorization = 
                    new AuthenticationHeaderValue("Bearer", accessToken);
                
                // En Gmail, archivar significa remover el label "INBOX"
                // Usamos la API de modificar labels
                var requestBody = new
                {
                    removeLabelIds = new[] { "INBOX" }
                };

                var jsonContent = JsonSerializer.Serialize(requestBody);
                var content = new StringContent(jsonContent, System.Text.Encoding.UTF8, "application/json");
                
                var response = await httpClient.PostAsync(
                    $"https://gmail.googleapis.com/gmail/v1/users/me/messages/{emailId}/modify",
                    content);
                
                if (response.IsSuccessStatusCode)
                {
                    _logger.LogInformation("Email {EmailId} archivado exitosamente", emailId);
                    return true;
                }
                else
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    _logger.LogWarning("Error archivando email {EmailId}: {Error}", emailId, errorContent);
                    return false;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error archivando email {EmailId}", emailId);
                return false;
            }
        }

        #endregion

        #region Métodos Privados

        private EmailMessage ParseGmailMessage(JsonElement message)
        {
            var id = message.GetProperty("id").GetString() ?? Guid.NewGuid().ToString();
            var payload = message.GetProperty("payload");
            var headers = payload.GetProperty("headers");
            
            string subject = "Sin Asunto";
            string from = "Desconocido";
            string to = "Desconocido";
            string body = string.Empty;
            bool hasAttachments = false;
            string importance = "Normal";
            bool isRead = false;
            DateTime receivedDateTime = DateTime.Now;

            foreach (var header in headers.EnumerateArray())
            {
                var name = header.GetProperty("name").GetString();
                var value = header.GetProperty("value").GetString();
                
                switch (name?.ToLower())
                {
                    case "subject":
                        subject = value ?? "Sin Asunto";
                        break;
                    case "from":
                        from = value ?? "Desconocido";
                        break;
                    case "to":
                        to = value ?? "Desconocido";
                        break;
                    case "date":
                        if (DateTime.TryParse(value, out var date))
                            receivedDateTime = date;
                        break;
                    case "importance":
                        importance = value ?? "Normal";
                        break;
                }
            }

            // Obtener cuerpo del mensaje
            if (payload.TryGetProperty("body", out var bodyElement))
            {
                if (bodyElement.TryGetProperty("data", out var bodyData))
                {
                    var base64Body = bodyData.GetString();
                    if (!string.IsNullOrEmpty(base64Body))
                    {
                        var bytes = Convert.FromBase64String(base64Body.Replace("-", "+").Replace("_", "/"));
                        body = System.Text.Encoding.UTF8.GetString(bytes);
                    }
                }
            }

            // Verificar si hay partes (multipart)
            if (payload.TryGetProperty("parts", out var parts))
            {
                foreach (var part in parts.EnumerateArray())
                {
                    if (part.TryGetProperty("mimeType", out var mimeType) && 
                        mimeType.GetString() == "text/plain" || mimeType.GetString() == "text/html")
                    {
                        if (part.TryGetProperty("body", out var partBody) &&
                            partBody.TryGetProperty("data", out var partData))
                        {
                            var base64Body = partData.GetString();
                            if (!string.IsNullOrEmpty(base64Body))
                            {
                                var bytes = Convert.FromBase64String(base64Body.Replace("-", "+").Replace("_", "/"));
                                body = System.Text.Encoding.UTF8.GetString(bytes);
                            }
                        }
                    }
                    
                    if (part.TryGetProperty("filename", out var filename) && 
                        !string.IsNullOrEmpty(filename.GetString()))
                    {
                        hasAttachments = true;
                    }
                }
            }

            // Verificar si está leído
            if (message.TryGetProperty("labelIds", out var labelIds))
            {
                foreach (var labelId in labelIds.EnumerateArray())
                {
                    if (labelId.GetString() == "UNREAD")
                    {
                        isRead = false;
                        break;
                    }
                    isRead = true;
                }
            }

            return new EmailMessage
            {
                Id = id,
                Subject = subject,
                From = from,
                To = to,
                Body = body,
                ReceivedDateTime = receivedDateTime,
                HasAttachments = hasAttachments,
                Importance = importance,
                IsRead = isRead
            };
        }

        private string CreateRawEmailMessage(string to, string subject, string body)
        {
            var message = $"To: {to}\r\n" +
                         $"Subject: {subject}\r\n" +
                         $"Content-Type: text/html; charset=utf-8\r\n" +
                         $"\r\n" +
                         $"{body}";
            
            var bytes = System.Text.Encoding.UTF8.GetBytes(message);
            return Convert.ToBase64String(bytes)
                .Replace("+", "-")
                .Replace("/", "_")
                .Replace("=", "");
        }

        private List<EmailMessage> GetDemoEmails(int count = 10)
        {
            _logger.LogDebug("Usando emails de demostración (Gmail)");
            
            var emails = new List<EmailMessage>();
            var subjects = new[]
            {
                "Bienvenido al Asistente de Email IA",
                "Reunión: Proyecto Sync mañana 10:00",
                "URGENTE: Reporte trimestral requerido",
                "Actualización de software v2.5 disponible",
                "Encuesta de satisfacción del cliente",
                "Confirmación de pedido #ORD-2024-0456",
                "Recordatorio: Pago de factura pendiente",
                "Invitación: Evento de networking",
                "Informe mensual de ventas",
                "Solicitud de información adicional"
            };

            for (int i = 1; i <= count; i++)
            {
                emails.Add(new EmailMessage
                {
                    Id = $"gmail-demo-{i:000}",
                    Subject = $"{subjects[i % subjects.Length]}",
                    From = $"remitente{(i % 5) + 1}@gmail.com",
                    To = "usuario@gmail.com",
                    Body = $"Este es un email de demostración #{i} de Gmail. Puedes usar esto para probar las funciones de IA mientras configuras la autenticación.\n\nContenido de ejemplo para respuesta con IA.\n\nSaludos cordiales,\nEl equipo de soporte",
                    ReceivedDateTime = DateTime.Now.AddHours(-i * 3).AddMinutes(i * 10),
                    HasAttachments = i % 3 == 0,
                    Importance = i % 5 == 0 ? "High" : (i % 2 == 0 ? "Low" : "Normal"),
                    IsRead = i % 3 == 0
                });
            }

            return emails;
        }

        private EmailMessage GetDemoEmail()
        {
            return new EmailMessage
            {
                Id = "gmail-demo-single-001",
                Subject = "Email de demostración - Configuración IA (Gmail)",
                From = "soporte@emailai.com",
                To = "usuario@gmail.com",
                Body = @"Estimado usuario,

Este es un email de demostración mientras configuras la autenticación con Gmail.

Características disponibles:
1. Generación de respuestas con IA
2. Sugerencias inteligentes
3. Análisis de contexto
4. Gestión de bandeja de entrada

Para usar las funciones completas con tus emails reales, por favor configura la autenticación con tu cuenta de Gmail.

Atentamente,
El equipo de Email AI Assistant",
                ReceivedDateTime = DateTime.Now.AddHours(-2),
                HasAttachments = true,
                Importance = "High"
            };
        }

        #endregion
    }
}
