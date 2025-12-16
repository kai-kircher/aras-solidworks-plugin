using System;
using System.IO;
using Newtonsoft.Json;

namespace SolidWorksAras.Core.Configuration
{
    /// <summary>
    /// Persisted plugin settings including last used server URL.
    /// </summary>
    public class PluginSettings
    {
        private static readonly string SettingsDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "ArasWorkspace");

        private static readonly string SettingsFilePath = Path.Combine(SettingsDirectory, ".plugin-settings.json");

        /// <summary>
        /// The last used Aras server URL.
        /// </summary>
        [JsonProperty("lastServerUrl")]
        public string LastServerUrl { get; set; } = string.Empty;

        /// <summary>
        /// List of recently used server URLs for quick selection.
        /// </summary>
        [JsonProperty("recentServerUrls")]
        public string[] RecentServerUrls { get; set; } = Array.Empty<string>();

        /// <summary>
        /// The workspace root directory path.
        /// </summary>
        [JsonProperty("workspacePath")]
        public string WorkspacePath { get; set; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "ArasWorkspace");

        /// <summary>
        /// The name of the Aras sequence to use for generating part numbers.
        /// </summary>
        [JsonProperty("partNumberSequence")]
        public string PartNumberSequence { get; set; } = "Part";

        /// <summary>
        /// The name of the Aras sequence to use for generating CAD doc numbers.
        /// </summary>
        [JsonProperty("cadDocNumberSequence")]
        public string CadDocNumberSequence { get; set; } = "CAD";

        /// <summary>
        /// Maximum number of recent URLs to keep.
        /// </summary>
        private const int MaxRecentUrls = 10;

        /// <summary>
        /// Loads settings from the default location.
        /// </summary>
        public static PluginSettings Load()
        {
            try
            {
                if (File.Exists(SettingsFilePath))
                {
                    var json = File.ReadAllText(SettingsFilePath);
                    return JsonConvert.DeserializeObject<PluginSettings>(json) ?? new PluginSettings();
                }
            }
            catch
            {
                // If loading fails, return default settings
            }

            return new PluginSettings();
        }

        /// <summary>
        /// Saves settings to the default location.
        /// </summary>
        public void Save()
        {
            try
            {
                if (!Directory.Exists(SettingsDirectory))
                {
                    Directory.CreateDirectory(SettingsDirectory);
                }

                var json = JsonConvert.SerializeObject(this, Formatting.Indented);
                File.WriteAllText(SettingsFilePath, json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to save settings: {ex.Message}");
            }
        }

        /// <summary>
        /// Adds a URL to the recent list and sets it as the last used URL.
        /// </summary>
        public void AddRecentUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return;

            LastServerUrl = url;

            // Remove existing occurrence and add to front
            var recent = new System.Collections.Generic.List<string>(RecentServerUrls);
            recent.RemoveAll(u => string.Equals(u, url, StringComparison.OrdinalIgnoreCase));
            recent.Insert(0, url);

            // Trim to max size
            if (recent.Count > MaxRecentUrls)
            {
                recent.RemoveRange(MaxRecentUrls, recent.Count - MaxRecentUrls);
            }

            RecentServerUrls = recent.ToArray();
        }
    }
}
