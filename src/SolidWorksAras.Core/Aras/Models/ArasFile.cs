using System;
using Newtonsoft.Json;

namespace SolidWorksAras.Core.Aras.Models
{
    /// <summary>
    /// Represents an Aras File item stored in the vault.
    /// </summary>
    public class ArasFile
    {
        [JsonProperty("id")]
        public string Id { get; set; } = string.Empty;

        [JsonProperty("filename")]
        public string FileName { get; set; } = string.Empty;

        [JsonProperty("file_size")]
        public long FileSize { get; set; }

        [JsonProperty("mimetype")]
        public string? MimeType { get; set; }

        [JsonProperty("checksum")]
        public string? Checksum { get; set; }

        [JsonProperty("created_on")]
        public DateTime? CreatedOn { get; set; }

        /// <summary>
        /// The vault location ID where this file is stored.
        /// </summary>
        [JsonProperty("located_id")]
        public string? VaultLocationId { get; set; }

        /// <summary>
        /// The vault URL for downloading this file.
        /// </summary>
        [JsonProperty("vault_url")]
        public string? VaultUrl { get; set; }
    }
}
