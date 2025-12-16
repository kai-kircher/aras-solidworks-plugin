using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SolidWorksAras.Core.Aras
{
    /// <summary>
    /// Handles OAuth 2.0 authentication with Aras Innovator via browser-based flow.
    /// </summary>
    public class ArasAuthenticator
    {
        private const string ClientId = "SolidWorksArasPlugin";
        private const string RedirectPath = "/callback";

        /// <summary>
        /// Authenticates with Aras using browser-based OAuth flow.
        /// </summary>
        /// <param name="serverUrl">The Aras server URL.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Authentication result.</returns>
        public async Task<AuthResult> AuthenticateAsync(string serverUrl, CancellationToken cancellationToken = default)
        {
            // Generate PKCE code verifier and challenge
            var codeVerifier = GenerateCodeVerifier();
            var codeChallenge = GenerateCodeChallenge(codeVerifier);

            // Find available port for callback
            var port = FindAvailablePort();
            var redirectUri = $"http://localhost:{port}{RedirectPath}";

            // Generate state for CSRF protection
            var state = GenerateState();

            // Build authorization URL
            var authUrl = BuildAuthorizationUrl(serverUrl, redirectUri, codeChallenge, state);

            // Start local HTTP listener for callback
            using var listener = new HttpListener();
            listener.Prefixes.Add($"http://localhost:{port}/");

            try
            {
                listener.Start();

                // Open browser for authentication
                OpenBrowser(authUrl);

                // Wait for callback
                var callbackResult = await WaitForCallbackAsync(listener, state, cancellationToken);

                if (!callbackResult.Success)
                {
                    return new AuthResult { Success = false, ErrorMessage = callbackResult.ErrorMessage };
                }

                // Exchange authorization code for tokens
                var tokenResult = await ExchangeCodeForTokenAsync(
                    serverUrl, callbackResult.AuthorizationCode!, codeVerifier, redirectUri);

                if (!tokenResult.Success)
                {
                    return tokenResult;
                }

                // Get user info
                await PopulateUserInfoAsync(serverUrl, tokenResult);

                return tokenResult;
            }
            finally
            {
                listener.Stop();
            }
        }

        private string BuildAuthorizationUrl(string serverUrl, string redirectUri, string codeChallenge, string state)
        {
            var authEndpoint = $"{serverUrl.TrimEnd('/')}/oauthserver/authorize";

            var queryParams = new Dictionary<string, string>
            {
                ["response_type"] = "code",
                ["client_id"] = ClientId,
                ["redirect_uri"] = redirectUri,
                ["scope"] = "Innovator",
                ["state"] = state,
                ["code_challenge"] = codeChallenge,
                ["code_challenge_method"] = "S256"
            };

            var queryString = string.Join("&",
                System.Linq.Enumerable.Select(queryParams, kvp =>
                    $"{Uri.EscapeDataString(kvp.Key)}={Uri.EscapeDataString(kvp.Value)}"));

            return $"{authEndpoint}?{queryString}";
        }

        private async Task<CallbackResult> WaitForCallbackAsync(HttpListener listener, string expectedState, CancellationToken cancellationToken)
        {
            // Set timeout for waiting
            using var timeoutCts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

            try
            {
                var context = await listener.GetContextAsync();

                var request = context.Request;
                var response = context.Response;

                // Parse query parameters
                var query = request.Url?.Query ?? "";
                var queryParams = System.Web.HttpUtility.ParseQueryString(query);

                var code = queryParams["code"];
                var state = queryParams["state"];
                var error = queryParams["error"];
                var errorDescription = queryParams["error_description"];

                // Send response to browser
                string responseHtml;
                if (!string.IsNullOrEmpty(error))
                {
                    responseHtml = GetErrorHtml(error, errorDescription ?? "Authentication failed.");
                    await SendResponseAsync(response, responseHtml, 400);

                    return new CallbackResult
                    {
                        Success = false,
                        ErrorMessage = errorDescription ?? error
                    };
                }

                if (state != expectedState)
                {
                    responseHtml = GetErrorHtml("Invalid State", "Security validation failed. Please try again.");
                    await SendResponseAsync(response, responseHtml, 400);

                    return new CallbackResult
                    {
                        Success = false,
                        ErrorMessage = "Invalid state parameter - possible CSRF attack."
                    };
                }

                if (string.IsNullOrEmpty(code))
                {
                    responseHtml = GetErrorHtml("No Code", "No authorization code received.");
                    await SendResponseAsync(response, responseHtml, 400);

                    return new CallbackResult
                    {
                        Success = false,
                        ErrorMessage = "No authorization code received."
                    };
                }

                responseHtml = GetSuccessHtml();
                await SendResponseAsync(response, responseHtml, 200);

                return new CallbackResult
                {
                    Success = true,
                    AuthorizationCode = code
                };
            }
            catch (OperationCanceledException)
            {
                return new CallbackResult
                {
                    Success = false,
                    ErrorMessage = "Authentication timed out."
                };
            }
        }

        private async Task<AuthResult> ExchangeCodeForTokenAsync(string serverUrl, string code, string codeVerifier, string redirectUri)
        {
            var tokenEndpoint = $"{serverUrl.TrimEnd('/')}/oauthserver/token";

            using var httpClient = new HttpClient();

            var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["client_id"] = ClientId,
                ["code"] = code,
                ["redirect_uri"] = redirectUri,
                ["code_verifier"] = codeVerifier
            });

            try
            {
                var response = await httpClient.PostAsync(tokenEndpoint, content);
                var responseBody = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    var errorObj = JsonConvert.DeserializeObject<JObject>(responseBody);
                    var errorMessage = errorObj?["error_description"]?.ToString() ??
                                      errorObj?["error"]?.ToString() ??
                                      "Token exchange failed.";

                    return new AuthResult { Success = false, ErrorMessage = errorMessage };
                }

                var tokenResponse = JsonConvert.DeserializeObject<JObject>(responseBody);

                var accessToken = tokenResponse?["access_token"]?.ToString();
                var expiresIn = tokenResponse?["expires_in"]?.Value<int>() ?? 3600;

                if (string.IsNullOrEmpty(accessToken))
                {
                    return new AuthResult { Success = false, ErrorMessage = "No access token in response." };
                }

                return new AuthResult
                {
                    Success = true,
                    AccessToken = accessToken,
                    TokenExpiry = DateTime.UtcNow.AddSeconds(expiresIn)
                };
            }
            catch (Exception ex)
            {
                return new AuthResult { Success = false, ErrorMessage = $"Token exchange failed: {ex.Message}" };
            }
        }

        private async Task PopulateUserInfoAsync(string serverUrl, AuthResult authResult)
        {
            if (!authResult.Success || string.IsNullOrEmpty(authResult.AccessToken))
                return;

            var userInfoEndpoint = $"{serverUrl.TrimEnd('/')}/server/odata/User?$filter=id eq @aras.current_user_id()&$select=id,login_name,first_name,last_name";

            using var httpClient = new HttpClient();
            httpClient.DefaultRequestHeaders.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", authResult.AccessToken);

            try
            {
                var response = await httpClient.GetStringAsync(userInfoEndpoint);
                var result = JsonConvert.DeserializeObject<JObject>(response);
                var user = result?["value"]?.FirstOrDefault();

                if (user != null)
                {
                    authResult.UserId = user["id"]?.ToString();
                    authResult.UserName = user["login_name"]?.ToString();

                    var firstName = user["first_name"]?.ToString() ?? "";
                    var lastName = user["last_name"]?.ToString() ?? "";
                    authResult.UserDisplayName = $"{firstName} {lastName}".Trim();

                    if (string.IsNullOrEmpty(authResult.UserDisplayName))
                    {
                        authResult.UserDisplayName = authResult.UserName;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to get user info: {ex.Message}");
                // Non-fatal - we still have a valid token
            }
        }

        private static void OpenBrowser(string url)
        {
            try
            {
                // Use the system default browser
                Process.Start(new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Failed to open browser: {ex.Message}", ex);
            }
        }

        private static int FindAvailablePort()
        {
            // Find an available port in the ephemeral range
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }

        private static string GenerateCodeVerifier()
        {
            var bytes = new byte[32];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(bytes);
            return Base64UrlEncode(bytes);
        }

        private static string GenerateCodeChallenge(string codeVerifier)
        {
            using var sha256 = SHA256.Create();
            var bytes = sha256.ComputeHash(Encoding.ASCII.GetBytes(codeVerifier));
            return Base64UrlEncode(bytes);
        }

        private static string GenerateState()
        {
            var bytes = new byte[16];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(bytes);
            return Base64UrlEncode(bytes);
        }

        private static string Base64UrlEncode(byte[] bytes)
        {
            return Convert.ToBase64String(bytes)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
        }

        private static async Task SendResponseAsync(HttpListenerResponse response, string html, int statusCode)
        {
            response.StatusCode = statusCode;
            response.ContentType = "text/html; charset=utf-8";

            var buffer = Encoding.UTF8.GetBytes(html);
            response.ContentLength64 = buffer.Length;

            await response.OutputStream.WriteAsync(buffer, 0, buffer.Length);
            response.OutputStream.Close();
        }

        private static string GetSuccessHtml()
        {
            return @"<!DOCTYPE html>
<html>
<head>
    <title>Authentication Successful</title>
    <style>
        body { font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif;
               display: flex; justify-content: center; align-items: center; height: 100vh; margin: 0;
               background: linear-gradient(135deg, #667eea 0%, #764ba2 100%); }
        .container { text-align: center; background: white; padding: 40px 60px; border-radius: 12px; box-shadow: 0 4px 20px rgba(0,0,0,0.2); }
        h1 { color: #28a745; margin-bottom: 10px; }
        p { color: #666; }
    </style>
</head>
<body>
    <div class='container'>
        <h1>&#10004; Authentication Successful</h1>
        <p>You can close this window and return to SolidWorks.</p>
    </div>
</body>
</html>";
        }

        private static string GetErrorHtml(string error, string description)
        {
            return $@"<!DOCTYPE html>
<html>
<head>
    <title>Authentication Failed</title>
    <style>
        body {{ font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif;
               display: flex; justify-content: center; align-items: center; height: 100vh; margin: 0;
               background: linear-gradient(135deg, #667eea 0%, #764ba2 100%); }}
        .container {{ text-align: center; background: white; padding: 40px 60px; border-radius: 12px; box-shadow: 0 4px 20px rgba(0,0,0,0.2); }}
        h1 {{ color: #dc3545; margin-bottom: 10px; }}
        p {{ color: #666; }}
    </style>
</head>
<body>
    <div class='container'>
        <h1>&#10008; Authentication Failed</h1>
        <p><strong>{System.Web.HttpUtility.HtmlEncode(error)}</strong></p>
        <p>{System.Web.HttpUtility.HtmlEncode(description)}</p>
        <p>Please close this window and try again.</p>
    </div>
</body>
</html>";
        }

        private class TcpListener : System.Net.Sockets.TcpListener
        {
            public TcpListener(IPAddress localaddr, int port) : base(localaddr, port) { }
        }
    }

    /// <summary>
    /// Result of an OAuth callback.
    /// </summary>
    internal class CallbackResult
    {
        public bool Success { get; set; }
        public string? AuthorizationCode { get; set; }
        public string? ErrorMessage { get; set; }
    }

    /// <summary>
    /// Result of authentication attempt.
    /// </summary>
    public class AuthResult
    {
        public bool Success { get; set; }
        public string? AccessToken { get; set; }
        public DateTime TokenExpiry { get; set; }
        public string? UserId { get; set; }
        public string? UserName { get; set; }
        public string? UserDisplayName { get; set; }
        public string? ErrorMessage { get; set; }
    }
}
