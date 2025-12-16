using Newtonsoft.Json;

namespace SolidWorksAras.Core.Aras.Models
{
    /// <summary>
    /// Represents a Part CAD relationship linking a Part to its CAD Document.
    /// </summary>
    public class PartCadRelationship
    {
        [JsonProperty("id")]
        public string Id { get; set; } = string.Empty;

        [JsonProperty("source_id")]
        public string PartId { get; set; } = string.Empty;

        [JsonProperty("related_id")]
        public string CadDocumentId { get; set; } = string.Empty;

        [JsonProperty("is_primary")]
        public bool IsPrimary { get; set; } = true;

        // Navigation properties (populated separately)
        public Part? Part { get; set; }
        public CadDocument? CadDocument { get; set; }
    }

    /// <summary>
    /// Represents a Part BOM relationship (Part to Part with quantity).
    /// This is the engineering BOM structure.
    /// </summary>
    public class PartBom
    {
        [JsonProperty("id")]
        public string Id { get; set; } = string.Empty;

        [JsonProperty("source_id")]
        public string ParentPartId { get; set; } = string.Empty;

        [JsonProperty("related_id")]
        public string ChildPartId { get; set; } = string.Empty;

        [JsonProperty("quantity")]
        public decimal Quantity { get; set; } = 1;

        [JsonProperty("ref_des")]
        public string? ReferenceDesignator { get; set; }

        [JsonProperty("find_num")]
        public string? FindNumber { get; set; }

        [JsonProperty("notes")]
        public string? Notes { get; set; }

        // Navigation properties
        public Part? ParentPart { get; set; }
        public Part? ChildPart { get; set; }
    }

    /// <summary>
    /// Represents a CAD Structure relationship (CAD Doc to CAD Doc).
    /// This defines the tree structure between CAD files without quantity.
    /// </summary>
    public class CadStructure
    {
        [JsonProperty("id")]
        public string Id { get; set; } = string.Empty;

        [JsonProperty("source_id")]
        public string ParentCadId { get; set; } = string.Empty;

        [JsonProperty("related_id")]
        public string ChildCadId { get; set; } = string.Empty;

        /// <summary>
        /// The component reference path in the assembly.
        /// </summary>
        [JsonProperty("component_path")]
        public string? ComponentPath { get; set; }

        /// <summary>
        /// The instance number when multiple instances of the same child exist.
        /// </summary>
        [JsonProperty("instance_num")]
        public int InstanceNumber { get; set; } = 1;

        // Navigation properties
        public CadDocument? ParentCad { get; set; }
        public CadDocument? ChildCad { get; set; }
    }
}
