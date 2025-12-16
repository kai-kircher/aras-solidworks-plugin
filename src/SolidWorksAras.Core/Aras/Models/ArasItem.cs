using System;
using Newtonsoft.Json;

namespace SolidWorksAras.Core.Aras.Models
{
    /// <summary>
    /// Base class for all Aras items.
    /// </summary>
    public abstract class ArasItem
    {
        [JsonProperty("id")]
        public string Id { get; set; } = string.Empty;

        [JsonProperty("item_number")]
        public string ItemNumber { get; set; } = string.Empty;

        [JsonProperty("name")]
        public string Name { get; set; } = string.Empty;

        [JsonProperty("state")]
        public string State { get; set; } = string.Empty;

        [JsonProperty("generation")]
        public int Generation { get; set; }

        [JsonProperty("major_rev")]
        public string MajorRev { get; set; } = string.Empty;

        [JsonProperty("minor_rev")]
        public string MinorRev { get; set; } = string.Empty;

        [JsonProperty("is_current")]
        public bool IsCurrent { get; set; }

        [JsonProperty("locked_by_id")]
        public string? LockedById { get; set; }

        [JsonProperty("created_on")]
        public DateTime? CreatedOn { get; set; }

        [JsonProperty("created_by_id")]
        public string? CreatedById { get; set; }

        [JsonProperty("modified_on")]
        public DateTime? ModifiedOn { get; set; }

        [JsonProperty("modified_by_id")]
        public string? ModifiedById { get; set; }

        /// <summary>
        /// Returns true if the item is locked by any user.
        /// </summary>
        public bool IsLocked => !string.IsNullOrEmpty(LockedById);
    }
}
