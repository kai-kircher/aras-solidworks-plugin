using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace SolidWorksAras.Core.Configuration
{
    /// <summary>
    /// Configuration for mapping SolidWorks properties to Aras item properties.
    /// </summary>
    public class PropertyMappingConfig
    {
        private static readonly string ConfigDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "ArasWorkspace");

        private static readonly string ConfigFilePath = Path.Combine(ConfigDirectory, ".property-mapping.json");

        /// <summary>
        /// Property mappings for Part items.
        /// </summary>
        [JsonProperty("partMappings")]
        public List<PropertyMapping> PartMappings { get; set; } = new List<PropertyMapping>();

        /// <summary>
        /// Property mappings for CAD Document items.
        /// </summary>
        [JsonProperty("cadDocMappings")]
        public List<PropertyMapping> CadDocMappings { get; set; } = new List<PropertyMapping>();

        /// <summary>
        /// Custom user-defined mappings.
        /// </summary>
        [JsonProperty("customMappings")]
        public List<PropertyMapping> CustomMappings { get; set; } = new List<PropertyMapping>();

        /// <summary>
        /// Loads the property mapping configuration, creating a default if none exists.
        /// </summary>
        public static PropertyMappingConfig Load()
        {
            try
            {
                if (File.Exists(ConfigFilePath))
                {
                    var json = File.ReadAllText(ConfigFilePath);
                    return JsonConvert.DeserializeObject<PropertyMappingConfig>(json) ?? CreateDefault();
                }
            }
            catch
            {
                // If loading fails, return default
            }

            var config = CreateDefault();
            config.Save();
            return config;
        }

        /// <summary>
        /// Saves the configuration to file.
        /// </summary>
        public void Save()
        {
            try
            {
                if (!Directory.Exists(ConfigDirectory))
                {
                    Directory.CreateDirectory(ConfigDirectory);
                }

                var json = JsonConvert.SerializeObject(this, Formatting.Indented);
                File.WriteAllText(ConfigFilePath, json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to save property mapping config: {ex.Message}");
            }
        }

        /// <summary>
        /// Creates the default property mapping configuration.
        /// </summary>
        private static PropertyMappingConfig CreateDefault()
        {
            return new PropertyMappingConfig
            {
                PartMappings = new List<PropertyMapping>
                {
                    new PropertyMapping
                    {
                        SwProperty = "PartNo",
                        ArasProperty = "item_number",
                        Direction = MappingDirection.Bidirectional
                    },
                    new PropertyMapping
                    {
                        SwProperty = "Description",
                        ArasProperty = "name",
                        Direction = MappingDirection.Bidirectional
                    },
                    new PropertyMapping
                    {
                        SwProperty = "Material",
                        ArasProperty = "material",
                        Direction = MappingDirection.SwToAras
                    },
                    new PropertyMapping
                    {
                        SwProperty = "Revision",
                        ArasProperty = "major_rev",
                        Direction = MappingDirection.ArasToSw
                    },
                    new PropertyMapping
                    {
                        SwProperty = "Weight",
                        ArasProperty = "weight",
                        Direction = MappingDirection.SwToAras,
                        Transform = "extractNumber"
                    }
                },
                CadDocMappings = new List<PropertyMapping>
                {
                    new PropertyMapping
                    {
                        SwProperty = "Title",
                        ArasProperty = "name",
                        Direction = MappingDirection.Bidirectional
                    }
                },
                CustomMappings = new List<PropertyMapping>()
            };
        }
    }

    /// <summary>
    /// Represents a single property mapping between SolidWorks and Aras.
    /// </summary>
    public class PropertyMapping
    {
        /// <summary>
        /// The SolidWorks custom property name.
        /// </summary>
        [JsonProperty("swProperty")]
        public string SwProperty { get; set; } = string.Empty;

        /// <summary>
        /// The Aras item property name.
        /// </summary>
        [JsonProperty("arasProperty")]
        public string ArasProperty { get; set; } = string.Empty;

        /// <summary>
        /// The direction of synchronization.
        /// </summary>
        [JsonProperty("direction")]
        public MappingDirection Direction { get; set; } = MappingDirection.Bidirectional;

        /// <summary>
        /// Optional transform to apply during mapping (e.g., "extractNumber", "userIdToName").
        /// </summary>
        [JsonProperty("transform")]
        public string? Transform { get; set; }
    }

    /// <summary>
    /// Direction of property synchronization.
    /// </summary>
    [JsonConverter(typeof(Newtonsoft.Json.Converters.StringEnumConverter))]
    public enum MappingDirection
    {
        /// <summary>
        /// Sync from SolidWorks to Aras only.
        /// </summary>
        SwToAras,

        /// <summary>
        /// Sync from Aras to SolidWorks only.
        /// </summary>
        ArasToSw,

        /// <summary>
        /// Sync in both directions.
        /// </summary>
        Bidirectional
    }
}
