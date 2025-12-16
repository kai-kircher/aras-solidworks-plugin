using Newtonsoft.Json;

namespace SolidWorksAras.Core.Aras.Models
{
    /// <summary>
    /// Represents an Aras Part item.
    /// Parts are the core engineering items that represent physical components.
    /// </summary>
    public class Part : ArasItem
    {
        [JsonProperty("description")]
        public string Description { get; set; } = string.Empty;

        [JsonProperty("classification")]
        public string? Classification { get; set; }

        [JsonProperty("make_buy")]
        public string? MakeBuy { get; set; }

        [JsonProperty("unit")]
        public string? Unit { get; set; }

        [JsonProperty("weight")]
        public decimal? Weight { get; set; }

        [JsonProperty("weight_unit")]
        public string? WeightUnit { get; set; }

        [JsonProperty("material")]
        public string? Material { get; set; }

        [JsonProperty("cost")]
        public decimal? Cost { get; set; }

        [JsonProperty("cost_basis")]
        public string? CostBasis { get; set; }

        /// <summary>
        /// Indicates if this is an assembly (has child parts) or a simple part.
        /// </summary>
        [JsonProperty("is_assembly")]
        public bool IsAssembly { get; set; }
    }
}
