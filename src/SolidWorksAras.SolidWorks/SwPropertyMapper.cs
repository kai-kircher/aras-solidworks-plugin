using System;
using System.Collections.Generic;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorksAras.Core.Aras.Models;
using SolidWorksAras.Core.Configuration;

namespace SolidWorksAras.SolidWorks
{
    /// <summary>
    /// Maps properties between SolidWorks documents and Aras items.
    /// </summary>
    public class SwPropertyMapper
    {
        private readonly PropertyMappingConfig _config;
        private readonly SwDocumentHandler _docHandler;

        public SwPropertyMapper(PropertyMappingConfig config, SwDocumentHandler docHandler)
        {
            _config = config;
            _docHandler = docHandler;
        }

        /// <summary>
        /// Maps SolidWorks properties to an Aras Part.
        /// </summary>
        public void MapSwPropertiesToPart(ModelDoc2 doc, Part part)
        {
            foreach (var mapping in _config.PartMappings)
            {
                if (mapping.Direction == MappingDirection.ArasToSw)
                    continue;

                var swValue = _docHandler.GetCustomProperty(doc, mapping.SwProperty);
                if (string.IsNullOrEmpty(swValue))
                    continue;

                var transformedValue = ApplyTransform(swValue, mapping.Transform);
                SetPartProperty(part, mapping.ArasProperty, transformedValue);
            }
        }

        /// <summary>
        /// Maps Aras Part properties to SolidWorks document.
        /// </summary>
        public void MapPartPropertiesToSw(Part part, ModelDoc2 doc)
        {
            foreach (var mapping in _config.PartMappings)
            {
                if (mapping.Direction == MappingDirection.SwToAras)
                    continue;

                var arasValue = GetPartProperty(part, mapping.ArasProperty);
                if (string.IsNullOrEmpty(arasValue))
                    continue;

                var transformedValue = ApplyReverseTransform(arasValue, mapping.Transform);
                _docHandler.SetCustomProperty(doc, mapping.SwProperty, transformedValue);
            }
        }

        /// <summary>
        /// Maps SolidWorks properties to an Aras CAD Document.
        /// </summary>
        public void MapSwPropertiesToCadDoc(ModelDoc2 doc, CadDocument cadDoc)
        {
            foreach (var mapping in _config.CadDocMappings)
            {
                if (mapping.Direction == MappingDirection.ArasToSw)
                    continue;

                var swValue = _docHandler.GetCustomProperty(doc, mapping.SwProperty);
                if (string.IsNullOrEmpty(swValue))
                    continue;

                var transformedValue = ApplyTransform(swValue, mapping.Transform);
                SetCadDocProperty(cadDoc, mapping.ArasProperty, transformedValue);
            }
        }

        /// <summary>
        /// Maps Aras CAD Document properties to SolidWorks document.
        /// </summary>
        public void MapCadDocPropertiesToSw(CadDocument cadDoc, ModelDoc2 doc)
        {
            foreach (var mapping in _config.CadDocMappings)
            {
                if (mapping.Direction == MappingDirection.SwToAras)
                    continue;

                var arasValue = GetCadDocProperty(cadDoc, mapping.ArasProperty);
                if (string.IsNullOrEmpty(arasValue))
                    continue;

                var transformedValue = ApplyReverseTransform(arasValue, mapping.Transform);
                _docHandler.SetCustomProperty(doc, mapping.SwProperty, transformedValue);
            }
        }

        private string ApplyTransform(string value, string? transform)
        {
            if (string.IsNullOrEmpty(transform))
                return value;

            return transform.ToLowerInvariant() switch
            {
                "extractnumber" => ExtractNumber(value),
                "uppercase" => value.ToUpperInvariant(),
                "lowercase" => value.ToLowerInvariant(),
                "trim" => value.Trim(),
                _ => value
            };
        }

        private string ApplyReverseTransform(string value, string? transform)
        {
            // Most transforms are not reversible
            return transform?.ToLowerInvariant() switch
            {
                "uppercase" => value, // Keep as-is
                "lowercase" => value, // Keep as-is
                "trim" => value,
                _ => value
            };
        }

        private string ExtractNumber(string value)
        {
            // Extract numeric value from string (e.g., "1.5 kg" -> "1.5")
            var numericChars = value
                .Where(c => char.IsDigit(c) || c == '.' || c == '-')
                .ToArray();

            return new string(numericChars);
        }

        private void SetPartProperty(Part part, string propertyName, string value)
        {
            switch (propertyName.ToLowerInvariant())
            {
                case "item_number":
                    part.ItemNumber = value;
                    break;
                case "name":
                    part.Name = value;
                    break;
                case "description":
                    part.Description = value;
                    break;
                case "material":
                    part.Material = value;
                    break;
                case "weight":
                    if (decimal.TryParse(value, out var weight))
                        part.Weight = weight;
                    break;
                case "classification":
                    part.Classification = value;
                    break;
            }
        }

        private string? GetPartProperty(Part part, string propertyName)
        {
            return propertyName.ToLowerInvariant() switch
            {
                "item_number" => part.ItemNumber,
                "name" => part.Name,
                "description" => part.Description,
                "material" => part.Material,
                "weight" => part.Weight?.ToString(),
                "major_rev" => part.MajorRev,
                "minor_rev" => part.MinorRev,
                "state" => part.State,
                "classification" => part.Classification,
                _ => null
            };
        }

        private void SetCadDocProperty(CadDocument cadDoc, string propertyName, string value)
        {
            switch (propertyName.ToLowerInvariant())
            {
                case "item_number":
                    cadDoc.ItemNumber = value;
                    break;
                case "name":
                    cadDoc.Name = value;
                    break;
                case "description":
                    cadDoc.Description = value;
                    break;
                case "classification":
                    cadDoc.Classification = value;
                    break;
            }
        }

        private string? GetCadDocProperty(CadDocument cadDoc, string propertyName)
        {
            return propertyName.ToLowerInvariant() switch
            {
                "item_number" => cadDoc.ItemNumber,
                "name" => cadDoc.Name,
                "description" => cadDoc.Description,
                "major_rev" => cadDoc.MajorRev,
                "minor_rev" => cadDoc.MinorRev,
                "state" => cadDoc.State,
                "classification" => cadDoc.Classification,
                _ => null
            };
        }
    }
}
