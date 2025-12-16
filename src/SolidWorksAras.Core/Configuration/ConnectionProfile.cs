using System;

namespace SolidWorksAras.Core.Configuration
{
    /// <summary>
    /// Represents the current connection state to an Aras server.
    /// </summary>
    public class ConnectionProfile
    {
        /// <summary>
        /// The base URL of the Aras server (e.g., "https://aras.company.com/InnovatorServer").
        /// </summary>
        public string ServerUrl { get; set; } = string.Empty;

        /// <summary>
        /// The database name on the Aras server.
        /// </summary>
        public string Database { get; set; } = string.Empty;

        /// <summary>
        /// The current user's ID.
        /// </summary>
        public string UserId { get; set; } = string.Empty;

        /// <summary>
        /// The current user's login name.
        /// </summary>
        public string UserName { get; set; } = string.Empty;

        /// <summary>
        /// The current user's display name.
        /// </summary>
        public string UserDisplayName { get; set; } = string.Empty;

        /// <summary>
        /// The OAuth access token for API calls.
        /// This is not persisted - session only.
        /// </summary>
        public string AccessToken { get; set; } = string.Empty;

        /// <summary>
        /// When the access token expires.
        /// </summary>
        public DateTime TokenExpiry { get; set; }

        /// <summary>
        /// Returns true if connected with a valid token.
        /// </summary>
        public bool IsConnected => !string.IsNullOrEmpty(AccessToken) && TokenExpiry > DateTime.UtcNow;

        /// <summary>
        /// Clears the connection state (logout).
        /// </summary>
        public void Clear()
        {
            AccessToken = string.Empty;
            UserId = string.Empty;
            UserName = string.Empty;
            UserDisplayName = string.Empty;
            TokenExpiry = DateTime.MinValue;
        }

        /// <summary>
        /// Gets the OData service URL.
        /// </summary>
        public string ODataUrl => $"{ServerUrl.TrimEnd('/')}/server/odata";

        /// <summary>
        /// Gets the vault service URL.
        /// </summary>
        public string VaultUrl => $"{ServerUrl.TrimEnd('/')}/vault";

        /// <summary>
        /// Gets the OAuth token endpoint URL.
        /// </summary>
        public string TokenEndpoint => $"{ServerUrl.TrimEnd('/')}/oauthserver/token";

        /// <summary>
        /// Gets the OAuth authorization endpoint URL.
        /// </summary>
        public string AuthorizeEndpoint => $"{ServerUrl.TrimEnd('/')}/oauthserver/authorize";
    }
}
