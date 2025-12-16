using System;
using System.Threading.Tasks;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SolidWorksAras.Core.Aras;
using SolidWorksAras.Core.Configuration;

namespace SolidWorksAras.Addin.TaskPane.ViewModels
{
    /// <summary>
    /// View model for the Connection tab.
    /// </summary>
    public partial class ConnectionViewModel : ObservableObject
    {
        private readonly PluginSettings _settings;
        private readonly ConnectionProfile _connectionProfile;
        private readonly ArasClient _arasClient;
        private readonly ArasAuthenticator _authenticator;

        /// <summary>
        /// Event raised when connection state changes.
        /// </summary>
        public event EventHandler<bool>? ConnectionStateChanged;

        public ConnectionViewModel(PluginSettings settings, ConnectionProfile connectionProfile, ArasClient arasClient)
        {
            _settings = settings;
            _connectionProfile = connectionProfile;
            _arasClient = arasClient;
            _authenticator = new ArasAuthenticator();

            // Load last used URL
            ServerUrl = settings.LastServerUrl;
            RecentUrls = settings.RecentServerUrls;
        }

        [ObservableProperty]
        private string _serverUrl = string.Empty;

        [ObservableProperty]
        private string[] _recentUrls = Array.Empty<string>();

        [ObservableProperty]
        private bool _isConnected;

        [ObservableProperty]
        private bool _isConnecting;

        [ObservableProperty]
        private string _connectionStatus = "Not connected";

        [ObservableProperty]
        private string _userDisplayText = string.Empty;

        [ObservableProperty]
        private string _statusMessage = string.Empty;

        [ObservableProperty]
        private Brush _statusMessageColor = Brushes.Black;

        [ObservableProperty]
        private bool _hasStatusMessage;

        [ObservableProperty]
        private bool _showDatabaseSelection;

        [ObservableProperty]
        private string[] _availableDatabases = Array.Empty<string>();

        [ObservableProperty]
        private string? _selectedDatabase;

        public string ConnectButtonText => IsConnected ? "Disconnect" : "Connect via Browser";

        [RelayCommand]
        private async Task ConnectAsync()
        {
            if (IsConnected)
            {
                Disconnect();
                return;
            }

            if (string.IsNullOrWhiteSpace(ServerUrl))
            {
                ShowError("Please enter a server URL.");
                return;
            }

            try
            {
                IsConnecting = true;
                ConnectionStatus = "Connecting...";
                ClearStatusMessage();

                // Normalize URL
                var normalizedUrl = NormalizeUrl(ServerUrl);
                _connectionProfile.ServerUrl = normalizedUrl;

                // Start browser authentication
                var authResult = await _authenticator.AuthenticateAsync(normalizedUrl);

                if (authResult.Success)
                {
                    // Store tokens in connection profile
                    _connectionProfile.AccessToken = authResult.AccessToken!;
                    _connectionProfile.TokenExpiry = authResult.TokenExpiry;
                    _connectionProfile.UserId = authResult.UserId!;
                    _connectionProfile.UserName = authResult.UserName!;
                    _connectionProfile.UserDisplayName = authResult.UserDisplayName ?? authResult.UserName!;

                    // Update UI
                    IsConnected = true;
                    ConnectionStatus = "Connected";
                    UserDisplayText = $"Logged in as {_connectionProfile.UserDisplayName}";

                    // Save URL to recent list
                    _settings.AddRecentUrl(normalizedUrl);
                    _settings.Save();
                    RecentUrls = _settings.RecentServerUrls;

                    // Notify other view models
                    ConnectionStateChanged?.Invoke(this, true);
                    OnPropertyChanged(nameof(ConnectButtonText));
                }
                else
                {
                    ShowError(authResult.ErrorMessage ?? "Authentication failed.");
                    ConnectionStatus = "Not connected";
                }
            }
            catch (Exception ex)
            {
                ShowError($"Connection failed: {ex.Message}");
                ConnectionStatus = "Not connected";
            }
            finally
            {
                IsConnecting = false;
            }
        }

        private void Disconnect()
        {
            _connectionProfile.Clear();
            IsConnected = false;
            ConnectionStatus = "Not connected";
            UserDisplayText = string.Empty;
            ClearStatusMessage();

            ConnectionStateChanged?.Invoke(this, false);
            OnPropertyChanged(nameof(ConnectButtonText));
        }

        private string NormalizeUrl(string url)
        {
            url = url.Trim();

            // Add https if no protocol specified
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                url = "https://" + url;
            }

            // Remove trailing slash
            return url.TrimEnd('/');
        }

        private void ShowError(string message)
        {
            StatusMessage = message;
            StatusMessageColor = Brushes.Red;
            HasStatusMessage = true;
        }

        private void ShowSuccess(string message)
        {
            StatusMessage = message;
            StatusMessageColor = Brushes.Green;
            HasStatusMessage = true;
        }

        private void ClearStatusMessage()
        {
            StatusMessage = string.Empty;
            HasStatusMessage = false;
        }
    }
}
