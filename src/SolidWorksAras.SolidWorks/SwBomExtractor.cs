using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace SolidWorksAras.SolidWorks
{
    /// <summary>
    /// Extracts Bill of Materials information from SolidWorks assemblies.
    /// </summary>
    public class SwBomExtractor
    {
        /// <summary>
        /// Extracts a flat BOM from an assembly.
        /// </summary>
        /// <param name="assemblyDoc">The assembly document.</param>
        /// <returns>List of BOM items with quantities.</returns>
        public List<SwBomItem> ExtractFlatBom(ModelDoc2 assemblyDoc)
        {
            var bomItems = new List<SwBomItem>();

            if (assemblyDoc == null)
                return bomItems;

            var docType = (swDocumentTypes_e)assemblyDoc.GetType();
            if (docType != swDocumentTypes_e.swDocASSEMBLY)
            {
                // For parts, return single item
                bomItems.Add(new SwBomItem
                {
                    ComponentName = Path.GetFileNameWithoutExtension(assemblyDoc.GetPathName()),
                    FilePath = assemblyDoc.GetPathName(),
                    Quantity = 1,
                    Level = 0,
                    DocumentType = SwDocumentType.Part
                });
                return bomItems;
            }

            var assy = (AssemblyDoc)assemblyDoc;

            // Add root assembly
            bomItems.Add(new SwBomItem
            {
                ComponentName = Path.GetFileNameWithoutExtension(assemblyDoc.GetPathName()),
                FilePath = assemblyDoc.GetPathName(),
                Quantity = 1,
                Level = 0,
                DocumentType = SwDocumentType.Assembly
            });

            // Get components and group by path
            var components = (object[])assy.GetComponents(false);
            if (components == null)
                return bomItems;

            var componentCounts = new Dictionary<string, SwBomItem>(StringComparer.OrdinalIgnoreCase);

            foreach (Component2 comp in components)
            {
                if (comp.IsSuppressed())
                    continue;

                var pathName = comp.GetPathName();
                if (string.IsNullOrEmpty(pathName))
                    continue;

                var key = pathName.ToLowerInvariant();

                if (componentCounts.TryGetValue(key, out var existing))
                {
                    existing.Quantity++;
                }
                else
                {
                    var modelDoc = comp.GetModelDoc2() as ModelDoc2;
                    var isAssembly = Path.GetExtension(pathName).Equals(".sldasm", StringComparison.OrdinalIgnoreCase);

                    componentCounts[key] = new SwBomItem
                    {
                        ComponentName = Path.GetFileNameWithoutExtension(pathName),
                        FilePath = pathName,
                        Quantity = 1,
                        Level = GetComponentLevel(comp),
                        DocumentType = isAssembly ? SwDocumentType.Assembly : SwDocumentType.Part,
                        Configuration = comp.ReferencedConfiguration,
                        CustomProperties = modelDoc != null ? GetCustomProperties(modelDoc) : new Dictionary<string, string>()
                    };
                }
            }

            // Add to list, sorted by level then name
            bomItems.AddRange(componentCounts.Values
                .OrderBy(b => b.Level)
                .ThenBy(b => b.ComponentName));

            return bomItems;
        }

        /// <summary>
        /// Extracts a hierarchical BOM (tree structure).
        /// </summary>
        /// <param name="assemblyDoc">The assembly document.</param>
        /// <returns>Root BOM item with nested children.</returns>
        public SwBomItem ExtractHierarchicalBom(ModelDoc2 assemblyDoc)
        {
            if (assemblyDoc == null)
                return new SwBomItem();

            var root = new SwBomItem
            {
                ComponentName = Path.GetFileNameWithoutExtension(assemblyDoc.GetPathName()),
                FilePath = assemblyDoc.GetPathName(),
                Quantity = 1,
                Level = 0,
                DocumentType = SwDocumentType.Assembly,
                CustomProperties = GetCustomProperties(assemblyDoc)
            };

            var docType = (swDocumentTypes_e)assemblyDoc.GetType();
            if (docType != swDocumentTypes_e.swDocASSEMBLY)
            {
                root.DocumentType = SwDocumentType.Part;
                return root;
            }

            var assy = (AssemblyDoc)assemblyDoc;

            // Get root-level components only
            var rootComponents = GetRootLevelComponents(assy);

            // Group by path and count
            var childGroups = new Dictionary<string, (SwBomItem item, List<Component2> comps)>(StringComparer.OrdinalIgnoreCase);

            foreach (var comp in rootComponents)
            {
                var pathName = comp.GetPathName();
                if (string.IsNullOrEmpty(pathName))
                    continue;

                var key = pathName.ToLowerInvariant();

                if (childGroups.TryGetValue(key, out var existing))
                {
                    existing.item.Quantity++;
                    existing.comps.Add(comp);
                }
                else
                {
                    var modelDoc = comp.GetModelDoc2() as ModelDoc2;
                    var isAssembly = Path.GetExtension(pathName).Equals(".sldasm", StringComparison.OrdinalIgnoreCase);

                    var item = new SwBomItem
                    {
                        ComponentName = Path.GetFileNameWithoutExtension(pathName),
                        FilePath = pathName,
                        Quantity = 1,
                        Level = 1,
                        DocumentType = isAssembly ? SwDocumentType.Assembly : SwDocumentType.Part,
                        Configuration = comp.ReferencedConfiguration,
                        CustomProperties = modelDoc != null ? GetCustomProperties(modelDoc) : new Dictionary<string, string>()
                    };

                    childGroups[key] = (item, new List<Component2> { comp });
                }
            }

            // Add children to root
            foreach (var (item, comps) in childGroups.Values.OrderBy(g => g.item.ComponentName))
            {
                // For sub-assemblies, recursively extract children
                if (item.DocumentType == SwDocumentType.Assembly)
                {
                    var subAssy = comps.First().GetModelDoc2() as ModelDoc2;
                    if (subAssy != null)
                    {
                        var subRoot = ExtractHierarchicalBom(subAssy);
                        item.Children.AddRange(subRoot.Children);
                    }
                }

                root.Children.Add(item);
            }

            return root;
        }

        private List<Component2> GetRootLevelComponents(AssemblyDoc assy)
        {
            var rootComponents = new List<Component2>();
            var components = (object[])assy.GetComponents(true); // true = top level only

            if (components != null)
            {
                foreach (Component2 comp in components)
                {
                    if (!comp.IsSuppressed())
                    {
                        rootComponents.Add(comp);
                    }
                }
            }

            return rootComponents;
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

        private Dictionary<string, string> GetCustomProperties(ModelDoc2 doc)
        {
            var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                var propMgr = doc.Extension.CustomPropertyManager[""];
                var names = (string[])propMgr.GetNames();

                if (names != null)
                {
                    foreach (var name in names)
                    {
                        string valOut = "";
                        string resolvedValOut = "";
                        bool wasResolved = false;
                        bool linkToProp = false;

                        propMgr.Get6(name, false, out valOut, out resolvedValOut, out wasResolved, out linkToProp);
                        props[name] = resolvedValOut ?? valOut;
                    }
                }
            }
            catch
            {
                // Ignore errors reading properties
            }

            return props;
        }
    }

    /// <summary>
    /// Represents a BOM item from SolidWorks.
    /// </summary>
    public class SwBomItem
    {
        /// <summary>
        /// Component name (filename without extension).
        /// </summary>
        public string ComponentName { get; set; } = string.Empty;

        /// <summary>
        /// Full file path.
        /// </summary>
        public string FilePath { get; set; } = string.Empty;

        /// <summary>
        /// Quantity in assembly.
        /// </summary>
        public int Quantity { get; set; } = 1;

        /// <summary>
        /// BOM tree level (0 = root).
        /// </summary>
        public int Level { get; set; }

        /// <summary>
        /// Document type (Part, Assembly, Drawing).
        /// </summary>
        public SwDocumentType DocumentType { get; set; }

        /// <summary>
        /// Configuration name (if using configurations).
        /// </summary>
        public string? Configuration { get; set; }

        /// <summary>
        /// Custom properties from the document.
        /// </summary>
        public Dictionary<string, string> CustomProperties { get; set; } = new Dictionary<string, string>();

        /// <summary>
        /// Child items (for hierarchical BOM).
        /// </summary>
        public List<SwBomItem> Children { get; set; } = new List<SwBomItem>();
    }

    /// <summary>
    /// SolidWorks document types.
    /// </summary>
    public enum SwDocumentType
    {
        Part,
        Assembly,
        Drawing
    }
}
