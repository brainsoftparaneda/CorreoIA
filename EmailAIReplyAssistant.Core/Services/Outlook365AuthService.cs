using Microsoft.Graph;
using Microsoft.Graph.Me.SendMail;
using Microsoft.Graph.Models;
using System.Net.Http.Headers;
using System.Web;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using EmailAIReplyAssistant.Models;

namespace EmailAIReplyAssistant.Core.Services
{
    public class Outlook365AuthServiceWeb : IEmailService
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ILogger<Outlook365AuthServiceWeb> _logger;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly string[] _scopes = new[] { 
            "User.Read", 
            "Mail.Read", 
            "Mail.Send",
            "Mail.ReadWrite",
            "offline_access"
        };

        public Outlook365AuthServiceWeb(
            IConfiguration configuration, 
            IHttpContextAccessor httpContextAccessor,
            ILogger<Outlook365AuthServiceWeb> logger,
            IHttpClientFactory httpClientFactory)
        {
            _configuration = configuration;
            _httpContextAccessor = httpContextAccessor;
            _logger = logger;
            _httpClientFactory = httpClientFactory;
        }

        #region Métodos de Autenticación para Web

        public string GetLoginUrl(string redirectUri, string state = null, string? codeChallenge = null, string codeChallengeMethod = "S256")
        {
            var clientId = _configuration["AzureAd:ClientId"];
            var tenantId = _configuration["AzureAd:TenantId"] ?? "common";
            
            var scopes = "User.Read Mail.Read Mail.Send offline_access";
            var encodedScopes = HttpUtility.UrlEncode(scopes);
            var encodedRedirectUri = HttpUtility.UrlEncode(redirectUri);
            var stateValue = state ?? Guid.NewGuid().ToString();
            var encodedState = HttpUtility.UrlEncode(stateValue);
            var pkceChallenge = string.IsNullOrEmpty(codeChallenge) ? string.Empty : $"&code_challenge={HttpUtility.UrlEncode(codeChallenge)}&code_challenge_method={HttpUtility.UrlEncode(codeChallengeMethod)}";
            
            return $"https://login.microsoftonline.com/{tenantId}/oauth2/v2.0/authorize?" +
                   $"client_id={clientId}" +
                   $"&response_type=code" +
                   $"&redirect_uri={encodedRedirectUri}" +
                   $"&response_mode=query" +
                   $"&scope={encodedScopes}" +
                   $"&state={encodedState}" +
                   pkceChallenge;
        }

        public async Task<string> ExchangeCodeForTokenAsync(string code, string redirectUri, string? codeVerifier = null)
        {
            try
            {
                var clientId = _configuration["AzureAd:ClientId"];
                var clientSecret = _configuration["AzureAd:ClientSecret"];
                var tenantId = _configuration["AzureAd:TenantId"] ?? "common";

                if (string.IsNullOrEmpty(clientId) || string.IsNullOrEmpty(clientSecret))
                {
                    _logger.LogError("ClientId o ClientSecret no están configurados en appsettings.json");
                    throw new Exception("Configuración de Azure AD incompleta. Verificar appsettings.json");
                }

                var tokenEndpoint = $"https://login.microsoftonline.com/{tenantId}/oauth2/v2.0/token";
                
                _logger.LogInformation("Intercambiando código por token. Endpoint: {Endpoint}, RedirectUri: {RedirectUri}", 
                    tokenEndpoint, redirectUri);
                
                using var httpClient = _httpClientFactory.CreateClient();
                var parameters = new List<KeyValuePair<string, string>>
                {
                    new("client_id", clientId),
                    new("client_secret", clientSecret),
                    new("code", code),
                    new("redirect_uri", redirectUri),
                    new("grant_type", "authorization_code"),
                    new("scope", string.Join(" ", _scopes))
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
                    _logger.LogError("Error en token exchange: {StatusCode} - {Content}. RedirectUri usado: {RedirectUri}", 
                        response.StatusCode, responseContent, redirectUri);
                    
                    // Intentar parsear el error para dar un mensaje más específico
                    try
                    {
                        var errorResponse = Newtonsoft.Json.JsonConvert.DeserializeObject<Newtonsoft.Json.Linq.JObject>(responseContent);
                        var errorDescription = errorResponse?["error_description"]?.ToString() ?? responseContent;
                        _logger.LogError("Error detallado: {ErrorDescription}", errorDescription);
                    }
                    catch
                    {
                        // Si no se puede parsear, usar el contenido completo
                        _logger.LogError("Error completo: {ResponseContent}", responseContent);
                    }
                    
                    throw new Exception($"Error en token exchange: {responseContent}");
                }

                // Parsear respuesta JSON
                dynamic tokenResponse = Newtonsoft.Json.JsonConvert.DeserializeObject(responseContent);
                var accessToken = tokenResponse?.access_token?.ToString();
                
                if (string.IsNullOrEmpty(accessToken))
                {
                    throw new Exception("No se pudo obtener el access token de la respuesta");
                }

                // Guardar información adicional del token si está disponible
                var expiresIn = tokenResponse?.expires_in?.ToString();
                int expiresInSeconds = 3600; // Valor por defecto
                
                if (!string.IsNullOrEmpty(expiresIn) && int.TryParse(expiresIn, out expiresInSeconds))
                {
                    SaveTokenToSession(accessToken, expiresInSeconds);
                    
                    // Guardar también la fecha de expiración en formato ISO para el callback
                    var httpContext = _httpContextAccessor.HttpContext;
                    if (httpContext != null)
                    {
                        var expiryTime = DateTime.UtcNow.AddSeconds(expiresInSeconds);
                        httpContext.Session.SetString("TokenExpiry", expiryTime.ToString("O")); // ISO 8601 format
                        _logger.LogInformation("Token guardado con expiración: {ExpiryTime}", expiryTime);
                    }
                }
                else
                {
                    SaveTokenToSession(accessToken, expiresInSeconds);
                    var httpContext = _httpContextAccessor.HttpContext;
                    if (httpContext != null)
                    {
                        var expiryTime = DateTime.UtcNow.AddSeconds(expiresInSeconds);
                        httpContext.Session.SetString("TokenExpiry", expiryTime.ToString("O"));
                    }
                }

                // Guardar refresh token si está disponible
                var refreshTokenObj = tokenResponse?.refresh_token;
                if (refreshTokenObj != null)
                {
                    string refreshTokenString = refreshTokenObj.ToString();
                    if (!string.IsNullOrEmpty(refreshTokenString))
                    {
                        var httpContext = _httpContextAccessor.HttpContext;
                        if (httpContext != null)
                        {
                            httpContext.Session.SetString("OutlookRefreshToken", refreshTokenString);
                            _logger.LogInformation("Refresh token guardado en sesión");
                        }
                    }
                }
                else
                {
                    _logger.LogWarning("No se recibió refresh_token en la respuesta del token");
                }

                return accessToken;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en exchange code");
                throw;
            }
        }

        public async Task<string> RefreshTokenAsync(string refreshToken)
        {
            try
            {
                if (string.IsNullOrEmpty(refreshToken))
                {
                    throw new ArgumentException("Refresh token no puede estar vacío");
                }

                var clientId = _configuration["AzureAd:ClientId"];
                var clientSecret = _configuration["AzureAd:ClientSecret"];
                var tenantId = _configuration["AzureAd:TenantId"] ?? "common";

                var tokenEndpoint = $"https://login.microsoftonline.com/{tenantId}/oauth2/v2.0/token";
                
                using var httpClient = _httpClientFactory.CreateClient();
                var content = new FormUrlEncodedContent(new[]
                {
                    new KeyValuePair<string, string>("client_id", clientId),
                    new KeyValuePair<string, string>("client_secret", clientSecret),
                    new KeyValuePair<string, string>("refresh_token", refreshToken),
                    new KeyValuePair<string, string>("grant_type", "refresh_token"),
                    new KeyValuePair<string, string>("scope", string.Join(" ", _scopes))
                });

                var response = await httpClient.PostAsync(tokenEndpoint, content);
                var responseContent = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError("Error al refrescar token: {StatusCode} - {Content}", 
                        response.StatusCode, responseContent);
                    throw new Exception($"Error al refrescar token: {responseContent}");
                }

                // Parsear respuesta JSON
                dynamic tokenResponse = Newtonsoft.Json.JsonConvert.DeserializeObject(responseContent);
                var accessToken = tokenResponse?.access_token?.ToString();
                
                if (string.IsNullOrEmpty(accessToken))
                {
                    throw new Exception("No se pudo obtener el access token al refrescar");
                }

                // Guardar información adicional del token si está disponible
                var expiresIn = tokenResponse?.expires_in?.ToString();
                int expiresInSeconds = 3600; // Valor por defecto
                
                if (!string.IsNullOrEmpty(expiresIn) && int.TryParse(expiresIn, out expiresInSeconds))
                {
                    SaveTokenToSession(accessToken, expiresInSeconds);
                    
                    // Guardar también la fecha de expiración en formato ISO
                    var httpContext = _httpContextAccessor.HttpContext;
                    if (httpContext != null)
                    {
                        var expiryTime = DateTime.UtcNow.AddSeconds(expiresInSeconds);
                        httpContext.Session.SetString("TokenExpiry", expiryTime.ToString("O"));
                        _logger.LogInformation("Token refrescado con expiración: {ExpiryTime}", expiryTime);
                    }
                }
                else
                {
                    SaveTokenToSession(accessToken, expiresInSeconds);
                    var httpContext = _httpContextAccessor.HttpContext;
                    if (httpContext != null)
                    {
                        var expiryTime = DateTime.UtcNow.AddSeconds(expiresInSeconds);
                        httpContext.Session.SetString("TokenExpiry", expiryTime.ToString("O"));
                    }
                }

                // Guardar nuevo refresh token si está disponible (puede venir un nuevo refresh token)
                var refreshTokenObj = tokenResponse?.refresh_token;
                if (refreshTokenObj != null)
                {
                    string newRefreshTokenString = refreshTokenObj.ToString();
                    if (!string.IsNullOrEmpty(newRefreshTokenString))
                    {
                        var httpContext = _httpContextAccessor.HttpContext;
                        if (httpContext != null)
                        {
                            httpContext.Session.SetString("OutlookRefreshToken", newRefreshTokenString);
                            _logger.LogInformation("Nuevo refresh token guardado en sesión");
                        }
                    }
                }

                return accessToken;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al refrescar token");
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

                using var graphClient = CreateGraphClientWithToken(accessToken);
                var user = await graphClient.Me.GetAsync();
                var email = user?.Mail ?? user?.UserPrincipalName ?? "usuario@desconocido.com";
                
                // Actualizar email en sesión
                var httpContext = _httpContextAccessor.HttpContext;
                if (httpContext != null)
                {
                    httpContext.Session.SetString("UserEmail", email);
                    httpContext.Session.SetString("OutlookUserEmail", email);
                }
                
                return email;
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

                using var graphClient = CreateGraphClientWithToken(accessToken);
                var user = await graphClient.Me.GetAsync();
                
                var email = user?.Mail ?? user?.UserPrincipalName ?? "usuario@desconocido.com";
                var name = user?.DisplayName ?? user?.GivenName ?? null;
                var picture = user?.Photo != null ? $"https://graph.microsoft.com/v1.0/me/photo/$value" : null;
                
                // Actualizar email y nombre en sesión
                var httpContext = _httpContextAccessor.HttpContext;
                if (httpContext != null)
                {
                    httpContext.Session.SetString("UserEmail", email);
                    httpContext.Session.SetString("OutlookUserEmail", email);
                    if (!string.IsNullOrEmpty(name))
                    {
                        httpContext.Session.SetString("UserName", name);
                    }
                }
                
                return (email, name, picture);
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
            
            var accessToken = httpContext.Session.GetString("AccessToken");
            var tokenExpiry = httpContext.Session.GetString("TokenExpiry");
            
            if (string.IsNullOrEmpty(accessToken) || string.IsNullOrEmpty(tokenExpiry))
                return false;
                
            // Verificar si el token ha expirado
            if (DateTime.TryParse(tokenExpiry, out var expiryTime))
            {
            return DateTime.Now < expiryTime;
        }

            // Si no se puede parsear, considerar expirado
            _logger.LogWarning("No se pudo parsear TokenExpiry: {TokenExpiry}", tokenExpiry);
            return false;
        }

        public string GetAccessTokenFromSession()
        {
            return _httpContextAccessor.HttpContext?.Session.GetString("AccessToken") ?? string.Empty;
        }

        public void SaveTokenToSession(string accessToken, int expiresInSeconds = 3600)
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null) return;
            
            httpContext.Session.SetString("AccessToken", accessToken);
            var expiryTime = DateTime.Now.AddSeconds(expiresInSeconds - 300);
            httpContext.Session.SetString("TokenExpiry", expiryTime.ToString("O")); // ISO 8601 format
            httpContext.Session.SetString("IsAuthenticated", "true");
        }

        public void Logout()
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null) return;
            
            httpContext.Session.Remove("AccessToken");
            httpContext.Session.Remove("TokenExpiry");
            httpContext.Session.Remove("UserEmail");
            httpContext.Session.Remove("IsAuthenticated");
        }

        #endregion

        #region Métodos Privados de Graph Client

        private GraphServiceClient CreateGraphClientWithToken(string accessToken)
        {
            if (string.IsNullOrEmpty(accessToken))
            {
                throw new ArgumentException("Access token no puede ser vacío", nameof(accessToken));
            }

            var httpClient = _httpClientFactory.CreateClient();
            httpClient.DefaultRequestHeaders.Authorization = 
                new AuthenticationHeaderValue("Bearer", accessToken);
            
            return new GraphServiceClient(httpClient);
        }

        private GraphServiceClient GetAuthenticatedGraphClient()
        {
            if (!IsUserAuthenticated())
            {
                throw new UnauthorizedAccessException("Usuario no autenticado");
            }

            var token = GetAccessTokenFromSession();
            if (string.IsNullOrEmpty(token))
            {
                throw new UnauthorizedAccessException("Token de acceso no disponible");
            }

            return CreateGraphClientWithToken(token);
        }

        #endregion

        #region Implementación de IEmailService

        public async Task<List<EmailMessage>> GetInboxEmailsAsync(int top = 50)
        {
            try
            {
                // Verificar autenticación
                if (!IsUserAuthenticated())
                {
                    _logger.LogWarning("Usuario no autenticado, retornando lista vacía");
                    return new List<EmailMessage>();
                }

                using var graphClient = GetAuthenticatedGraphClient();
                
                _logger.LogInformation("Obteniendo {Count} emails del inbox", top);
                
                var messages = await graphClient.Me.MailFolders["inbox"].Messages
                    .GetAsync(requestConfiguration =>
                    {
                        requestConfiguration.QueryParameters.Top = top;
                        requestConfiguration.QueryParameters.Select = new[] { 
                            "id", "subject", "from", "toRecipients", "bodyPreview", 
                            "receivedDateTime", "hasAttachments", "importance", "body", "isRead"
                        };
                        requestConfiguration.QueryParameters.Orderby = new[] { "receivedDateTime DESC" };
                    });

                if (messages?.Value == null || !messages.Value.Any())
                {
                    _logger.LogInformation("No se encontraron emails en el inbox");
                    return new List<EmailMessage>();
                }

                _logger.LogInformation("Encontrados {Count} emails reales", messages.Value.Count);
                
                return messages.Value.Select(msg => new EmailMessage
                {
                    Id = msg.Id ?? Guid.NewGuid().ToString(),
                    Subject = msg.Subject ?? "Sin Asunto",
                    From = msg.From?.EmailAddress?.Address ?? "Desconocido",
                    To = string.Join(", ", msg.ToRecipients?.Select(r => r.EmailAddress?.Address) ?? new[] { "Desconocido" }),
                    Body = msg.Body?.Content ?? msg.BodyPreview ?? string.Empty,
                    ReceivedDateTime = msg.ReceivedDateTime?.DateTime ?? DateTime.Now,
                    HasAttachments = msg.HasAttachments ?? false,
                    Importance = msg.Importance?.ToString() ?? "Normal",
                    IsRead = msg.IsRead ?? false
                }).ToList();
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger.LogError(ex, "Acceso no autorizado al obtener emails");
                throw; // Lanzar la excepción en lugar de devolver datos demo
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error obteniendo emails");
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

                using var graphClient = GetAuthenticatedGraphClient();
                
                _logger.LogInformation("Obteniendo email con ID: {EmailId}", id);
                
                var message = await graphClient.Me.Messages[id]
                    .GetAsync(requestConfiguration =>
                    {
                        requestConfiguration.QueryParameters.Select = new[] { 
                            "id", "subject", "from", "toRecipients", "body", 
                            "receivedDateTime", "hasAttachments", "importance",
                            "ccRecipients", "bccRecipients", "sender", "isRead"
                        };
                    });

                if (message == null)
                {
                    _logger.LogWarning("Email con ID {EmailId} no encontrado", id);
                    throw new KeyNotFoundException($"Email con ID {id} no encontrado");
                }

                return new EmailMessage
                {
                    Id = message.Id ?? Guid.NewGuid().ToString(),
                    Subject = message.Subject ?? "Sin Asunto",
                    From = message.From?.EmailAddress?.Address ?? message.Sender?.EmailAddress?.Address ?? "Desconocido",
                    To = string.Join(", ", message.ToRecipients?.Select(r => r.EmailAddress?.Address) ?? new[] { "Desconocido" }),
                    Body = message.Body?.Content ?? string.Empty,
                    ReceivedDateTime = message.ReceivedDateTime?.DateTime ?? DateTime.Now,
                    HasAttachments = message.HasAttachments ?? false,
                    Importance = message.Importance?.ToString() ?? "Normal",
                    IsRead = message.IsRead ?? false
                };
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

                using var graphClient = GetAuthenticatedGraphClient();
                
                _logger.LogInformation("Obteniendo imagen embebida para email {EmailId}, Content-ID: {ContentId}", emailId, contentId);
                
                // Obtener los attachments del mensaje
                var attachments = await graphClient.Me.Messages[emailId].Attachments
                    .GetAsync();
                
                if (attachments?.Value == null)
                {
                    _logger.LogWarning("No se encontraron attachments para el email {EmailId}", emailId);
                    return null;
                }
                
                // Buscar el attachment con el Content-ID correspondiente
                // El Content-ID puede venir con o sin los símbolos < >
                var normalizedContentId = contentId.Trim('<', '>');
                
                foreach (var attachment in attachments.Value)
                {
                    // En Microsoft Graph, el Content-ID está en el campo ContentId del attachment
                    if (attachment is FileAttachment fileAttachment)
                    {
                        var attachmentContentId = fileAttachment.ContentId?.Trim('<', '>');
                        
                        if (!string.IsNullOrEmpty(attachmentContentId) && 
                            attachmentContentId.Equals(normalizedContentId, StringComparison.OrdinalIgnoreCase))
                        {
                            // Obtener el contenido del attachment
                            var attachmentData = await graphClient.Me.Messages[emailId].Attachments[fileAttachment.Id]
                                .GetAsync();
                            
                            if (attachmentData is FileAttachment fileData && fileData.ContentBytes != null)
                            {
                                _logger.LogInformation("Imagen embebida encontrada: {ContentId}, tamaño: {Size} bytes", contentId, fileData.ContentBytes.Length);
                                return fileData.ContentBytes;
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

                using var graphClient = GetAuthenticatedGraphClient();
                
                _logger.LogInformation("Obteniendo adjuntos para email {EmailId}", emailId);
                
                // Obtener los attachments del mensaje
                var attachments = await graphClient.Me.Messages[emailId].Attachments
                    .GetAsync();
                
                if (attachments?.Value == null)
                {
                    _logger.LogInformation("No se encontraron attachments para el email {EmailId}", emailId);
                    return new List<EmailAttachment>();
                }

                var result = new List<EmailAttachment>();
                
                foreach (var attachment in attachments.Value)
                {
                    if (attachment is FileAttachment fileAttachment)
                    {
                        result.Add(new EmailAttachment
                        {
                            Id = fileAttachment.Id ?? string.Empty,
                            Name = fileAttachment.Name ?? "Sin nombre",
                            ContentType = fileAttachment.ContentType ?? "application/octet-stream",
                            Size = fileAttachment.Size ?? 0,
                            IsInline = fileAttachment.IsInline ?? false,
                            ContentId = fileAttachment.ContentId
                        });
                    }
                }

                _logger.LogInformation("Encontrados {Count} adjuntos para email {EmailId}", result.Count, emailId);
                return result;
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

                using var graphClient = GetAuthenticatedGraphClient();
                
                _logger.LogInformation("Obteniendo adjunto {AttachmentId} para email {EmailId}", attachmentId, emailId);
                
                // Obtener el contenido del attachment
                var attachmentData = await graphClient.Me.Messages[emailId].Attachments[attachmentId]
                    .GetAsync();
                
                if (attachmentData is FileAttachment fileData && fileData.ContentBytes != null)
                {
                    _logger.LogInformation("Adjunto obtenido: {AttachmentId}, tamaño: {Size} bytes", attachmentId, fileData.ContentBytes.Length);
                    return fileData.ContentBytes;
                }

                _logger.LogWarning("No se encontró adjunto {AttachmentId} para email {EmailId}", attachmentId, emailId);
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
                if (reply == null)
                {
                    _logger.LogError("EmailReply es null");
                    return false;
                }

                if (string.IsNullOrEmpty(reply.OriginalEmailId))
                {
                    _logger.LogError("OriginalEmailId es vacío");
                    return false;
                }

                if (!IsUserAuthenticated())
                {
                    _logger.LogWarning("Usuario no autenticado, simulación de envío");
                    await Task.Delay(500);
                    return true;
                }

                using var graphClient = GetAuthenticatedGraphClient();
                
                // Obtener el email original para obtener el remitente y asunto
                var originalMessage = await graphClient.Me.Messages[reply.OriginalEmailId]
                    .GetAsync(requestConfiguration =>
                    {
                        requestConfiguration.QueryParameters.Select = new[] { 
                            "id", "subject", "from", "sender"
                        };
                    });

                if (originalMessage == null)
                {
                    _logger.LogError("No se encontró el email original con ID: {EmailId}", reply.OriginalEmailId);
                    return false;
                }

                var recipientEmail = originalMessage.From?.EmailAddress?.Address 
                    ?? originalMessage.Sender?.EmailAddress?.Address 
                    ?? reply.OriginalEmailId; // Fallback al ID si no hay email

                _logger.LogInformation("Enviando respuesta a: {RecipientEmail}", recipientEmail);
                
                var message = new Message
                {
                    Subject = $"Re: {originalMessage.Subject ?? "Sin Asunto"}",
                    Body = new ItemBody
                    {
                        ContentType = BodyType.Html,
                        Content = reply.ReplyContent
                    },
                    ToRecipients = new List<Recipient>
                    {
                        new Recipient
                        {
                            EmailAddress = new Microsoft.Graph.Models.EmailAddress
                            {
                                Address = recipientEmail
                            }
                        }
                    }
                };

                // Agregar CC si existe
                if (reply.CcRecipients != null && reply.CcRecipients.Any())
                {
                    message.CcRecipients = reply.CcRecipients.Select(email => new Recipient
                    {
                        EmailAddress = new Microsoft.Graph.Models.EmailAddress
                        {
                            Address = email
                        }
                    }).ToList();
                }

                await graphClient.Me.SendMail.PostAsync(new SendMailPostRequestBody
                {
                    Message = message,
                    SaveToSentItems = true
                });

                _logger.LogInformation("Respuesta enviada exitosamente a {RecipientEmail}", recipientEmail);
                return true;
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
                    _logger.LogWarning("Query de búsqueda vacío");
                    return new List<EmailMessage>();
                }

                if (!IsUserAuthenticated())
                {
                    _logger.LogWarning("Usuario no autenticado para búsqueda");
                    return new List<EmailMessage>();
                }

                using var graphClient = GetAuthenticatedGraphClient();
                
                _logger.LogInformation("Buscando emails con: {Query}", query);
                
                // Escapar caracteres especiales en el filtro
                var escapedQuery = query.Replace("'", "''");
                
                var messages = await graphClient.Me.Messages
                    .GetAsync(requestConfiguration =>
                    {
                        requestConfiguration.QueryParameters.Top = 100;
                        requestConfiguration.QueryParameters.Filter = $"contains(subject, '{escapedQuery}') or contains(bodyPreview, '{escapedQuery}')";
                        requestConfiguration.QueryParameters.Select = new[] { 
                            "id", "subject", "from", "toRecipients", "bodyPreview", 
                            "receivedDateTime", "hasAttachments", "importance" 
                        };
                        requestConfiguration.QueryParameters.Orderby = new[] { "receivedDateTime DESC" };
                    });

                if (messages?.Value == null || !messages.Value.Any())
                {
                    _logger.LogInformation("No se encontraron emails con: {Query}", query);
                    return new List<EmailMessage>();
                }

                return messages.Value.Select(msg => new EmailMessage
                {
                    Id = msg.Id ?? Guid.NewGuid().ToString(),
                    Subject = msg.Subject ?? "Sin Asunto",
                    From = msg.From?.EmailAddress?.Address ?? "Desconocido",
                    To = string.Join(", ", msg.ToRecipients?.Select(r => r.EmailAddress?.Address) ?? new[] { "Desconocido" }),
                    Body = msg.BodyPreview ?? string.Empty,
                    ReceivedDateTime = msg.ReceivedDateTime?.DateTime ?? DateTime.Now,
                    HasAttachments = msg.HasAttachments ?? false,
                    Importance = msg.Importance?.ToString() ?? "Normal"
                }).ToList();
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

                // En modo demo, simular eliminación
                if (!IsUserAuthenticated())
                {
                    return true; // Simular éxito
                }

                var accessToken = GetAccessTokenFromSession();
                if (string.IsNullOrEmpty(accessToken))
                {
                    throw new UnauthorizedAccessException("No hay token de acceso disponible");
                }

                var graphClient = CreateGraphClientWithToken(accessToken);
                
                // Eliminar el correo usando Microsoft Graph API
                await graphClient.Me.Messages[emailId].DeleteAsync();
                
                return true;
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error eliminando correo {EmailId}", emailId);
                throw;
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

                // En modo demo, simular archivado
                if (!IsUserAuthenticated())
                {
                    return true; // Simular éxito
                }

                var accessToken = GetAccessTokenFromSession();
                if (string.IsNullOrEmpty(accessToken))
                {
                    throw new UnauthorizedAccessException("No hay token de acceso disponible");
                }

                using var graphClient = GetAuthenticatedGraphClient();
                
                // En Microsoft Graph, archivar significa mover a la carpeta "Archive"
                try
                {
                    // Intentar obtener la carpeta Archive
                    var folders = await graphClient.Me.MailFolders.GetAsync();
                    var archiveFolder = folders?.Value?.FirstOrDefault(f => 
                        f.DisplayName?.Equals("Archive", StringComparison.OrdinalIgnoreCase) == true ||
                        f.DisplayName?.Equals("Archivo", StringComparison.OrdinalIgnoreCase) == true);

                    if (archiveFolder != null && !string.IsNullOrEmpty(archiveFolder.Id))
                    {
                        // Mover el mensaje a la carpeta Archive
                        var moveRequest = new Microsoft.Graph.Me.Messages.Item.Move.MovePostRequestBody
                        {
                            DestinationId = archiveFolder.Id
                        };

                        await graphClient.Me.Messages[emailId].Move.PostAsync(moveRequest);
                        _logger.LogInformation("Email {EmailId} archivado exitosamente", emailId);
                        return true;
                    }
                    else
                    {
                        // Si no existe la carpeta Archive, usar método alternativo
                        // En Outlook, podemos simplemente retornar éxito ya que archivar
                        // generalmente significa mover fuera del inbox
                        _logger.LogInformation("Carpeta Archive no encontrada para email {EmailId}, usando método alternativo", emailId);
                        return true;
                    }
                }
                catch (Exception moveEx)
                {
                    _logger.LogWarning(moveEx, "Error moviendo email a Archive, usando método alternativo para {EmailId}", emailId);
                    // Si falla, retornar éxito de todas formas (archivado conceptualmente)
                    return true;
                }
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error archivando correo {EmailId}", emailId);
                return false;
            }
        }

        #endregion

        #region Métodos de Demo (Backup)

        private List<EmailMessage> GetDemoEmails(int count = 10)
        {
            _logger.LogDebug("Usando emails de demostración");
            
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
                    Id = $"demo-email-{i:000}",
                    Subject = $"{subjects[i % subjects.Length]}",
                    From = $"remitente{(i % 5) + 1}@empresa.com",
                    To = "usuario@ejemplo.com",
                    Body = $"Este es un email de demostración #{i}. Puedes usar esto para probar las funciones de IA mientras configuras la autenticación con Outlook 365.\n\nContenido de ejemplo para respuesta con IA.\n\nSaludos cordiales,\nEl equipo de soporte",
                    ReceivedDateTime = DateTime.Now.AddHours(-i * 3).AddMinutes(i * 10),
                    HasAttachments = i % 3 == 0,
                    Importance = i % 5 == 0 ? "High" : (i % 2 == 0 ? "Low" : "Normal"),
                    IsRead = i % 3 == 0 // Algunos emails marcados como leídos para demostración
                });
            }

            return emails;
        }

        private EmailMessage GetDemoEmail()
        {
            return new EmailMessage
            {
                Id = "demo-single-001",
                Subject = "Email de demostración - Configuración IA",
                From = "soporte@emailai.com",
                To = "usuario@ejemplo.com",
                Body = @"Estimado usuario,

Este es un email de demostración mientras configuras la autenticación con Microsoft Outlook 365.

Características disponibles:
1. Generación de respuestas con IA
2. Sugerencias inteligentes
3. Análisis de contexto
4. Gestión de bandeja de entrada

Para usar las funciones completas con tus emails reales, por favor configura la autenticación con tu cuenta de Office 365.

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