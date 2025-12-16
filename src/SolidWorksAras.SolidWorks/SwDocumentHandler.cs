using System;
using System.IO;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace SolidWorksAras.SolidWorks
{
    /// <summary>
    /// Handles SolidWorks document events and operations.
    /// </summary>
    public class SwDocumentHandler
    {
        private readonly ISldWorks _swApp;

        public SwDocumentHandler(ISldWorks swApp)
        {
            _swApp = swApp;
        }

        /// <summary>
        /// Opens a SolidWorks document.
        /// </summary>
        /// <param name="filePath">Path to the file to open.</param>
        /// <returns>The opened document, or null if failed.</returns>
        public ModelDoc2? OpenDocument(string filePath)
        {
            if (!File.Exists(filePath))
                return null;

            var docType = GetDocumentType(filePath);
            if (docType == swDocumentTypes_e.swDocNONE)
                return null;

            int errors = 0;
            int warnings = 0;

            var doc = _swApp.OpenDoc6(
                filePath,
                (int)docType,
                (int)swOpenDocOptions_e.swOpenDocOptions_Silent,
                "",
                ref errors,
                ref warnings);

            return doc as ModelDoc2;
        }

        /// <summary>
        /// Gets the active document.
        /// </summary>
        public ModelDoc2? GetActiveDocument()
        {
            return _swApp.ActiveDoc as ModelDoc2;
        }

        /// <summary>
        /// Gets a custom property value from a document.
        /// </summary>
        public string? GetCustomProperty(ModelDoc2 doc, string propertyName)
        {
            var extension = doc.Extension;
            var propMgr = extension.CustomPropertyManager[""];

            string valOut = "";
            string resolvedValOut = "";
            bool wasResolved = false;
            bool linkToProp = false;

            var result = propMgr.Get6(propertyName, false, out valOut, out resolvedValOut, out wasResolved, out linkToProp);

            return result == (int)swCustomInfoGetResult_e.swCustomInfoGetResult_ResolvedValue
                ? resolvedValOut
                : valOut;
        }

        /// <summary>
        /// Sets a custom property value on a document.
        /// </summary>
        public void SetCustomProperty(ModelDoc2 doc, string propertyName, string value)
        {
            var extension = doc.Extension;
            var propMgr = extension.CustomPropertyManager[""];

            // Try to add the property first
            propMgr.Add3(propertyName, (int)swCustomInfoType_e.swCustomInfoText, value, 0);

            // If it already exists, update it
            propMgr.Set2(propertyName, value);
        }

        /// <summary>
        /// Gets all custom properties from a document.
        /// </summary>
        public System.Collections.Generic.Dictionary<string, string> GetAllCustomProperties(ModelDoc2 doc)
        {
            var properties = new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            var extension = doc.Extension;
            var propMgr = extension.CustomPropertyManager[""];

            var names = (string[])propMgr.GetNames();
            if (names == null) return properties;

            foreach (var name in names)
            {
                var value = GetCustomProperty(doc, name);
                if (value != null)
                {
                    properties[name] = value;
                }
            }

            return properties;
        }

        /// <summary>
        /// Saves the document.
        /// </summary>
        public bool SaveDocument(ModelDoc2 doc)
        {
            int errors = 0;
            int warnings = 0;
            return doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref errors, ref warnings);
        }

        /// <summary>
        /// Gets the document type based on file extension.
        /// </summary>
        public static swDocumentTypes_e GetDocumentType(string filePath)
        {
            var ext = Path.GetExtension(filePath).ToLowerInvariant();
            return ext switch
            {
                ".sldprt" => swDocumentTypes_e.swDocPART,
                ".sldasm" => swDocumentTypes_e.swDocASSEMBLY,
                ".slddrw" => swDocumentTypes_e.swDocDRAWING,
                _ => swDocumentTypes_e.swDocNONE
            };
        }

        /// <summary>
        /// Checks if a file is a SolidWorks file.
        /// </summary>
        public static bool IsSolidWorksFile(string filePath)
        {
            return GetDocumentType(filePath) != swDocumentTypes_e.swDocNONE;
        }
    }
}
