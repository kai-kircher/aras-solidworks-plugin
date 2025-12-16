using Newtonsoft.Json;

namespace SolidWorksAras.Core.Aras.Models
{
    /// <summary>
    /// Represents an Aras CAD Document item.
    /// CAD Documents are containers for CAD files and are related to Parts through Part CAD relationships.
    /// </summary>
    public class CadDocument : ArasItem
    {
        [JsonProperty("description")]
        public string Description { get; set; } = string.Empty;

        [JsonProperty("classification")]
        public string? Classification { get; set; }

        /// <summary>
        /// The type of CAD file (e.g., "SolidWorks Part", "SolidWorks Assembly").
        /// </summary>
        [JsonProperty("cad_type")]
        public string? CadType { get; set; }

        /// <summary>
        /// The native file ID in the Aras vault.
        /// </summary>
        [JsonProperty("native_file")]
        public string? NativeFileId { get; set; }

        /// <summary>
        /// The filename of the native CAD file.
        /// </summary>
        [JsonProperty("native_file_name")]
        public string? NativeFileName { get; set; }
    }

    /// <summary>
    /// CAD types supported by this plugin.
    /// </summary>
    public static class CadTypes
    {
        public const string SolidWorksPart = "SolidWorks Part";
        public const string SolidWorksAssembly = "SolidWorks Assembly";
        public const string SolidWorksDrawing = "SolidWorks Drawing";
    }
}
