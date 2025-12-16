using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using SolidWorksAras.Core.Aras;
using SolidWorksAras.Core.Aras.Models;
using SolidWorksAras.Core.Workspace;

namespace SolidWorksAras.Core.Sync
{
    /// <summary>
    /// Maps and synchronizes BOMs between SolidWorks and Aras.
    /// </summary>
    public class BomMapper
    {
        private readonly ArasClient _arasClient;

        public BomMapper(ArasClient arasClient)
        {
            _arasClient = arasClient;
        }

        /// <summary>
        /// Extracts the BOM from a SolidWorks assembly.
        /// </summary>
        public Task<List<BomMapping>> ExtractSwBomAsync(ModelDoc2 doc)
        {
            var mappings = new List<BomMapping>();

            if (doc == null)
                return Task.FromResult(mappings);

            var docType = (swDocumentTypes_e)doc.GetType();
            if (docType != swDocumentTypes_e.swDocASSEMBLY)
            {
                // For parts, just return the single item
                mappings.Add(new BomMapping
                {
                    ComponentName = Path.GetFileNameWithoutExtension(doc.GetPathName()),
                    ComponentPath = doc.GetPathName(),
                    SwQuantity = 1,
                    OverrideQuantity = 1,
                    Level = 0,
                    IsAssembly = false
                });
                return Task.FromResult(mappings);
            }

            var assy = (AssemblyDoc)doc;

            // Add root assembly
            mappings.Add(new BomMapping
            {
                ComponentName = Path.GetFileNameWithoutExtension(doc.GetPathName()),
                ComponentPath = doc.GetPathName(),
                SwQuantity = 1,
                OverrideQuantity = 1,
                Level = 0,
                IsAssembly = true
            });

            // Get all components
            var components = (object[])assy.GetComponents(false);
            if (components == null)
                return Task.FromResult(mappings);

            // Group by referenced document to count quantities
            var componentGroups = new Dictionary<string, ComponentInfo>(StringComparer.OrdinalIgnoreCase);

            foreach (Component2 comp in components)
            {
                if (comp.IsSuppressed())
                    continue;

                var pathName = comp.GetPathName();
                if (string.IsNullOrEmpty(pathName))
                    continue;

                // Determine level based on parent count
                var level = GetComponentLevel(comp);

                var key = pathName.ToLowerInvariant();
                if (componentGroups.TryGetValue(key, out var existing))
                {
                    existing.Count++;
                }
                else
                {
                    componentGroups[key] = new ComponentInfo
                    {
                        PathName = pathName,
                        ComponentName = Path.GetFileNameWithoutExtension(pathName),
                        Count = 1,
                        Level = level,
                        IsAssembly = IsAssembly(pathName)
                    };
                }
            }

            // Convert to BomMappings
            foreach (var group in componentGroups.Values.OrderBy(g => g.Level).ThenBy(g => g.ComponentName))
            {
                mappings.Add(new BomMapping
                {
                    ComponentName = group.ComponentName,
                    ComponentPath = group.PathName,
                    SwQuantity = group.Count,
                    OverrideQuantity = group.Count,
                    Level = group.Level,
                    IsAssembly = group.IsAssembly
                });
            }

            return Task.FromResult(mappings);
        }

        /// <summary>
        /// Compares local BOM with Aras BOM.
        /// </summary>
        public async Task CompareBomsAsync(List<BomMapping> localBom, IEnumerable<PartBom> arasBom)
        {
            var arasBomDict = arasBom.ToDictionary(
                b => b.ChildPart?.ItemNumber ?? b.ChildPartId,
                b => b,
                StringComparer.OrdinalIgnoreCase);

            foreach (var local in localBom)
            {
                if (string.IsNullOrEmpty(local.ArasPartNumber))
                    continue;

                if (arasBomDict.TryGetValue(local.ArasPartNumber, out var arasBomItem))
                {
                    // Compare quantities
                    local.ArasQuantity = (int)arasBomItem.Quantity;
                    local.HasArasDifference = local.OverrideQuantity != local.ArasQuantity;
                }
                else
                {
                    // Item exists locally but not in Aras BOM
                    local.HasArasDifference = true;
                    local.ArasQuantity = 0;
                }
            }

            // Check for items in Aras but not local
            foreach (var arasBomItem in arasBom)
            {
                var partNumber = arasBomItem.ChildPart?.ItemNumber ?? arasBomItem.ChildPartId;
                if (!localBom.Any(l => string.Equals(l.ArasPartNumber, partNumber, StringComparison.OrdinalIgnoreCase)))
                {
                    // Add as missing from local
                    localBom.Add(new BomMapping
                    {
                        ComponentName = $"[Missing] {partNumber}",
                        ArasPartId = arasBomItem.ChildPartId,
                        ArasPartNumber = partNumber,
                        ArasQuantity = (int)arasBomItem.Quantity,
                        SwQuantity = 0,
                        OverrideQuantity = 0,
                        HasArasDifference = true,
                        MissingFromLocal = true
                    });
                }
            }
        }

        /// <summary>
        /// Pushes the BOM to Aras, creating/updating Parts, CAD Docs, and relationships.
        /// </summary>
        public async Task PushToArasAsync(List<BomMapping> bomMappings, ModelDoc2? rootDoc, WorkspaceManager workspaceManager)
        {
            if (rootDoc == null)
                throw new ArgumentNullException(nameof(rootDoc));

            // First pass: Create/update all Part and CAD Document items
            foreach (var mapping in bomMappings.Where(m => !m.ExcludeFromBom))
            {
                await EnsurePartAndCadDocExistAsync(mapping, workspaceManager);
            }

            // Second pass: Create Part BOM relationships
            var rootMapping = bomMappings.FirstOrDefault(m => m.Level == 0);
            if (rootMapping?.ArasPartId != null)
            {
                foreach (var childMapping in bomMappings.Where(m => m.Level == 1 && !m.ExcludeFromBom))
                {
                    if (childMapping.ArasPartId != null)
                    {
                        await _arasClient.CreatePartBomAsync(
                            rootMapping.ArasPartId,
                            childMapping.ArasPartId,
                            childMapping.OverrideQuantity);
                    }
                }
            }

            // Third pass: Create CAD Structure relationships
            if (rootMapping?.ArasCadDocId != null)
            {
                foreach (var childMapping in bomMappings.Where(m => m.Level == 1 && !m.ExcludeFromBom))
                {
                    if (childMapping.ArasCadDocId != null)
                    {
                        await _arasClient.CreateCadStructureAsync(
                            rootMapping.ArasCadDocId,
                            childMapping.ArasCadDocId);
                    }
                }
            }
        }

        private async Task EnsurePartAndCadDocExistAsync(BomMapping mapping, WorkspaceManager workspaceManager)
        {
            // Create Part if needed
            if (string.IsNullOrEmpty(mapping.ArasPartId))
            {
                var partNumber = mapping.ArasPartNumber;
                if (string.IsNullOrEmpty(partNumber))
                {
                    // Generate part number from sequence
                    partNumber = await _arasClient.GetNextSequenceValueAsync("Part");
                }

                var part = new Part
                {
                    ItemNumber = partNumber,
                    Name = mapping.ComponentName,
                    IsAssembly = mapping.IsAssembly
                };

                var createdPart = await _arasClient.CreatePartAsync(part);
                mapping.ArasPartId = createdPart.Id;
                mapping.ArasPartNumber = createdPart.ItemNumber;
            }

            // Create CAD Document if needed
            if (string.IsNullOrEmpty(mapping.ArasCadDocId))
            {
                var cadNumber = await _arasClient.GetNextSequenceValueAsync("CAD");

                var cadDoc = new CadDocument
                {
                    ItemNumber = cadNumber,
                    Name = mapping.ComponentName,
                    CadType = mapping.IsAssembly ? CadTypes.SolidWorksAssembly : CadTypes.SolidWorksPart
                };

                var createdCadDoc = await _arasClient.CreateCadDocumentAsync(cadDoc);
                mapping.ArasCadDocId = createdCadDoc.Id;

                // Create Part CAD relationship
                if (!string.IsNullOrEmpty(mapping.ArasPartId))
                {
                    await _arasClient.CreatePartCadRelationshipAsync(mapping.ArasPartId, mapping.ArasCadDocId);
                }

                // Upload file if it exists
                if (!string.IsNullOrEmpty(mapping.ComponentPath) && File.Exists(mapping.ComponentPath))
                {
                    await workspaceManager.UploadFileAsync(_arasClient, mapping.ComponentPath, mapping.ArasCadDocId);
                }
            }
        }

        private int GetComponentLevel(Component2 comp)
        {
            int level = 1;
            var parent = comp.GetParent();

            while (parent != null)
            {
                level++;
                parent = ((Component2)parent).GetParent();
            }

            return level;
        }

        private bool IsAssembly(string path)
        {
            return Path.GetExtension(path).Equals(".sldasm", StringComparison.OrdinalIgnoreCase);
        }

        private class ComponentInfo
        {
            public string PathName { get; set; } = string.Empty;
            public string ComponentName { get; set; } = string.Empty;
            public int Count { get; set; }
            public int Level { get; set; }
            public bool IsAssembly { get; set; }
        }
    }

    /// <summary>
    /// Represents a BOM mapping between a SolidWorks component and an Aras Part.
    /// </summary>
    public class BomMapping
    {
        /// <summary>
        /// The SolidWorks component name (file name without extension).
        /// </summary>
        public string ComponentName { get; set; } = string.Empty;

        /// <summary>
        /// The full path to the SolidWorks file.
        /// </summary>
        public string? ComponentPath { get; set; }

        /// <summary>
        /// The Aras Part ID if mapped.
        /// </summary>
        public string? ArasPartId { get; set; }

        /// <summary>
        /// The Aras Part Number if mapped.
        /// </summary>
        public string? ArasPartNumber { get; set; }

        /// <summary>
        /// The Aras CAD Document ID if mapped.
        /// </summary>
        public string? ArasCadDocId { get; set; }

        /// <summary>
        /// Quantity in SolidWorks assembly.
        /// </summary>
        public int SwQuantity { get; set; } = 1;

        /// <summary>
        /// User-specified override quantity (e.g., for spares).
        /// </summary>
        public int OverrideQuantity { get; set; } = 1;

        /// <summary>
        /// Quantity in Aras BOM (if different from local).
        /// </summary>
        public int ArasQuantity { get; set; }

        /// <summary>
        /// Whether to exclude this component from Aras BOM push.
        /// </summary>
        public bool ExcludeFromBom { get; set; }

        /// <summary>
        /// Whether this is a helper component (non-physical).
        /// </summary>
        public bool IsHelper { get; set; }

        /// <summary>
        /// Whether this is an assembly (vs. a part).
        /// </summary>
        public bool IsAssembly { get; set; }

        /// <summary>
        /// BOM tree level (0 = root, 1 = direct child, etc.).
        /// </summary>
        public int Level { get; set; }

        /// <summary>
        /// Whether there's a difference between local and Aras BOM.
        /// </summary>
        public bool HasArasDifference { get; set; }

        /// <summary>
        /// Whether this item exists in Aras but not in local assembly.
        /// </summary>
        public bool MissingFromLocal { get; set; }
    }
}
