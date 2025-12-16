using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SolidWorksAras.Core.Aras.Models;
using SolidWorksAras.Core.Configuration;

namespace SolidWorksAras.Core.Aras
{
    /// <summary>
    /// Client for Aras Innovator REST API operations.
    /// </summary>
    public class ArasClient
    {
        private readonly ConnectionProfile _connectionProfile;
        private readonly HttpClient _httpClient;

        public ArasClient(ConnectionProfile connectionProfile)
        {
            _connectionProfile = connectionProfile;
            _httpClient = new HttpClient();
        }

        /// <summary>
        /// Ensures the HTTP client has the current authorization header.
        /// </summary>
        private void EnsureAuthorization()
        {
            if (!_connectionProfile.IsConnected)
            {
                throw new InvalidOperationException("Not connected to Aras.");
            }

            _httpClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", _connectionProfile.AccessToken);
        }

        #region Part Operations

        /// <summary>
        /// Searches for parts matching the given OData filter.
        /// </summary>
        public async Task<IEnumerable<Part>> SearchPartsAsync(string? filter = null)
        {
            EnsureAuthorization();

            var url = $"{_connectionProfile.ODataUrl}/Part?$select=id,item_number,name,state,generation,major_rev,minor_rev,is_current,locked_by_id,description,classification,make_buy,unit,weight,material";

            if (!string.IsNullOrEmpty(filter))
            {
                url += $"&$filter={Uri.EscapeDataString(filter)}";
            }

            url += "&$orderby=item_number&$top=100";

            var response = await _httpClient.GetStringAsync(url);
            var result = JsonConvert.DeserializeObject<ODataResponse<Part>>(response);

            return result?.Value ?? Enumerable.Empty<Part>();
        }

        /// <summary>
        /// Gets a single part by ID.
        /// </summary>
        public async Task<Part?> GetPartAsync(string partId)
        {
            EnsureAuthorization();

            var url = $"{_connectionProfile.ODataUrl}/Part('{partId}')";
            var response = await _httpClient.GetStringAsync(url);

            return JsonConvert.DeserializeObject<Part>(response);
        }

        /// <summary>
        /// Creates a new part in Aras.
        /// </summary>
        public async Task<Part> CreatePartAsync(Part part)
        {
            EnsureAuthorization();

            var url = $"{_connectionProfile.ODataUrl}/Part";
            var json = JsonConvert.SerializeObject(part, new JsonSerializerSettings
            {
                NullValueHandling = NullValueHandling.Ignore
            });

            var content = new StringContent(json, Encoding.UTF8, "application/json");
            var response = await _httpClient.PostAsync(url, content);

            response.EnsureSuccessStatusCode();

            var responseBody = await response.Content.ReadAsStringAsync();
            return JsonConvert.DeserializeObject<Part>(responseBody)!;
        }

        /// <summary>
        /// Updates an existing part in Aras.
        /// </summary>
        public async Task<Part> UpdatePartAsync(string partId, Part part)
        {
            EnsureAuthorization();

            var url = $"{_connectionProfile.ODataUrl}/Part('{partId}')";
            var json = JsonConvert.SerializeObject(part, new JsonSerializerSettings
            {
                NullValueHandling = NullValueHandling.Ignore
            });

            var request = new HttpRequestMessage(HttpMethod.Patch, url)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };

            var response = await _httpClient.SendAsync(request);
            response.EnsureSuccessStatusCode();

            var responseBody = await response.Content.ReadAsStringAsync();
            return JsonConvert.DeserializeObject<Part>(responseBody)!;
        }

        /// <summary>
        /// Gets the Part BOM (child parts with quantities).
        /// </summary>
        public async Task<IEnumerable<PartBom>> GetPartBomAsync(string partId)
        {
            EnsureAuthorization();

            var url = $"{_connectionProfile.ODataUrl}/Part('{partId}')/Part BOM?$expand=related_id($select=id,item_number,name,state,major_rev)";

            var response = await _httpClient.GetStringAsync(url);
            var result = JsonConvert.DeserializeObject<ODataResponse<PartBom>>(response);

            return result?.Value ?? Enumerable.Empty<PartBom>();
        }

        #endregion

        #region CAD Document Operations

        /// <summary>
        /// Searches for CAD documents matching the given OData filter.
        /// </summary>
        public async Task<IEnumerable<CadDocument>> SearchCadDocumentsAsync(string? filter = null)
        {
            EnsureAuthorization();

            var url = $"{_connectionProfile.ODataUrl}/CAD?$select=id,item_number,name,state,generation,major_rev,minor_rev,is_current,locked_by_id,description,classification,cad_type,native_file";

            if (!string.IsNullOrEmpty(filter))
            {
                url += $"&$filter={Uri.EscapeDataString(filter)}";
            }

            url += "&$orderby=item_number&$top=100";

            var response = await _httpClient.GetStringAsync(url);
            var result = JsonConvert.DeserializeObject<ODataResponse<CadDocument>>(response);

            return result?.Value ?? Enumerable.Empty<CadDocument>();
        }

        /// <summary>
        /// Gets a single CAD document by ID.
        /// </summary>
        public async Task<CadDocument?> GetCadDocumentAsync(string cadId)
        {
            EnsureAuthorization();

            var url = $"{_connectionProfile.ODataUrl}/CAD('{cadId}')";
            var response = await _httpClient.GetStringAsync(url);

            return JsonConvert.DeserializeObject<CadDocument>(response);
        }

        /// <summary>
        /// Gets the CAD document associated with a part.
        /// </summary>
        public async Task<CadDocument?> GetPartCadDocumentAsync(string partId)
        {
            EnsureAuthorization();

            var url = $"{_connectionProfile.ODataUrl}/Part('{partId}')/Part CAD?$expand=related_id&$top=1";
            var response = await _httpClient.GetStringAsync(url);
            var result = JsonConvert.DeserializeObject<ODataResponse<JObject>>(response);

            var relationship = result?.Value?.FirstOrDefault();
            if (relationship == null) return null;

            var cadObj = relationship["related_id"];
            if (cadObj == null) return null;

            return cadObj.ToObject<CadDocument>();
        }

        /// <summary>
        /// Creates a new CAD document in Aras.
        /// </summary>
        public async Task<CadDocument> CreateCadDocumentAsync(CadDocument cadDoc)
        {
            EnsureAuthorization();

            var url = $"{_connectionProfile.ODataUrl}/CAD";
            var json = JsonConvert.SerializeObject(cadDoc, new JsonSerializerSettings
            {
                NullValueHandling = NullValueHandling.Ignore
            });

            var content = new StringContent(json, Encoding.UTF8, "application/json");
            var response = await _httpClient.PostAsync(url, content);

            response.EnsureSuccessStatusCode();

            var responseBody = await response.Content.ReadAsStringAsync();
            return JsonConvert.DeserializeObject<CadDocument>(responseBody)!;
        }

        #endregion

        #region Relationship Operations

        /// <summary>
        /// Creates a Part CAD relationship.
        /// </summary>
        public async Task<PartCadRelationship> CreatePartCadRelationshipAsync(string partId, string cadDocId)
        {
            EnsureAuthorization();

            var url = $"{_connectionProfile.ODataUrl}/Part('{partId}')/Part CAD";
            var relationship = new
            {
                related_id = cadDocId,
                is_primary = true
            };

            var json = JsonConvert.SerializeObject(relationship);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync(url, content);
            response.EnsureSuccessStatusCode();

            var responseBody = await response.Content.ReadAsStringAsync();
            return JsonConvert.DeserializeObject<PartCadRelationship>(responseBody)!;
        }

        /// <summary>
        /// Creates a Part BOM relationship (parent-child with quantity).
        /// </summary>
        public async Task<PartBom> CreatePartBomAsync(string parentPartId, string childPartId, decimal quantity)
        {
            EnsureAuthorization();

            var url = $"{_connectionProfile.ODataUrl}/Part('{parentPartId}')/Part BOM";
            var relationship = new
            {
                related_id = childPartId,
                quantity = quantity
            };

            var json = JsonConvert.SerializeObject(relationship);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync(url, content);
            response.EnsureSuccessStatusCode();

            var responseBody = await response.Content.ReadAsStringAsync();
            return JsonConvert.DeserializeObject<PartBom>(responseBody)!;
        }

        /// <summary>
        /// Creates a CAD Structure relationship.
        /// </summary>
        public async Task<CadStructure> CreateCadStructureAsync(string parentCadId, string childCadId)
        {
            EnsureAuthorization();

            var url = $"{_connectionProfile.ODataUrl}/CAD('{parentCadId}')/CAD Structure";
            var relationship = new
            {
                related_id = childCadId
            };

            var json = JsonConvert.SerializeObject(relationship);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync(url, content);
            response.EnsureSuccessStatusCode();

            var responseBody = await response.Content.ReadAsStringAsync();
            return JsonConvert.DeserializeObject<CadStructure>(responseBody)!;
        }

        #endregion

        #region Lock/Unlock Operations

        /// <summary>
        /// Locks an item for editing.
        /// </summary>
        public async Task LockItemAsync(string itemType, string itemId)
        {
            EnsureAuthorization();

            var url = $"{_connectionProfile.ODataUrl}/{itemType}('{itemId}')/lock";
            var response = await _httpClient.PostAsync(url, null);
            response.EnsureSuccessStatusCode();
        }

        /// <summary>
        /// Unlocks an item.
        /// </summary>
        public async Task UnlockItemAsync(string itemType, string itemId)
        {
            EnsureAuthorization();

            var url = $"{_connectionProfile.ODataUrl}/{itemType}('{itemId}')/unlock";
            var response = await _httpClient.PostAsync(url, null);
            response.EnsureSuccessStatusCode();
        }

        #endregion

        #region File Operations

        /// <summary>
        /// Downloads a file from the Aras vault.
        /// </summary>
        public async Task<Stream> DownloadFileAsync(string fileId)
        {
            EnsureAuthorization();

            // Get file info first
            var fileInfoUrl = $"{_connectionProfile.ODataUrl}/File('{fileId}')";
            var fileInfoResponse = await _httpClient.GetStringAsync(fileInfoUrl);
            var fileInfo = JsonConvert.DeserializeObject<ArasFile>(fileInfoResponse);

            // Download from vault
            var vaultUrl = $"{_connectionProfile.VaultUrl}/vault/{fileId}";

            var request = new HttpRequestMessage(HttpMethod.Get, vaultUrl);
            var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();

            return await response.Content.ReadAsStreamAsync();
        }

        /// <summary>
        /// Uploads a file to the Aras vault.
        /// </summary>
        public async Task<ArasFile> UploadFileAsync(string filePath, string fileName)
        {
            EnsureAuthorization();

            var fileId = Guid.NewGuid().ToString("N").ToUpperInvariant();
            var vaultUrl = $"{_connectionProfile.VaultUrl}/vault/{fileId}";

            using var fileStream = File.OpenRead(filePath);
            using var content = new StreamContent(fileStream);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");

            var response = await _httpClient.PutAsync(vaultUrl, content);
            response.EnsureSuccessStatusCode();

            // Create File item in Aras
            var fileItem = new
            {
                id = fileId,
                filename = fileName,
                file_size = new FileInfo(filePath).Length
            };

            var createUrl = $"{_connectionProfile.ODataUrl}/File";
            var json = JsonConvert.SerializeObject(fileItem);
            var createContent = new StringContent(json, Encoding.UTF8, "application/json");

            var createResponse = await _httpClient.PostAsync(createUrl, createContent);
            createResponse.EnsureSuccessStatusCode();

            var responseBody = await createResponse.Content.ReadAsStringAsync();
            return JsonConvert.DeserializeObject<ArasFile>(responseBody)!;
        }

        #endregion

        #region Sequence Operations

        /// <summary>
        /// Gets the next value from an Aras sequence.
        /// </summary>
        public async Task<string> GetNextSequenceValueAsync(string sequenceName)
        {
            EnsureAuthorization();

            var url = $"{_connectionProfile.ODataUrl}/Method/GetNextSequence";
            var payload = new { sequence_name = sequenceName };

            var json = JsonConvert.SerializeObject(payload);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync(url, content);
            response.EnsureSuccessStatusCode();

            var responseBody = await response.Content.ReadAsStringAsync();
            var result = JsonConvert.DeserializeObject<JObject>(responseBody);

            return result?["value"]?.ToString() ?? throw new InvalidOperationException("No sequence value returned.");
        }

        #endregion
    }

    /// <summary>
    /// Wrapper for OData response format.
    /// </summary>
    internal class ODataResponse<T>
    {
        [JsonProperty("value")]
        public List<T>? Value { get; set; }

        [JsonProperty("@odata.count")]
        public int? Count { get; set; }

        [JsonProperty("@odata.nextLink")]
        public string? NextLink { get; set; }
    }
}
