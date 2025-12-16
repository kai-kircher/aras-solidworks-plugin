using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using SolidWorksAras.Core.Aras;
using SolidWorksAras.Core.Aras.Models;

namespace SolidWorksAras.Core.Workspace
{
    /// <summary>
    /// Manages the local workspace for Aras-linked files.
    /// </summary>
    public class WorkspaceManager
    {
        private const string MetadataFileName = ".aras-meta.json";
        private const string WorkspaceConfigFileName = ".aras-config.json";

        /// <summary>
        /// Gets the workspace root path.
        /// </summary>
        public string WorkspacePath { get; }

        public WorkspaceManager(string workspacePath)
        {
            WorkspacePath = workspacePath;
            EnsureWorkspaceExists();
        }

        /// <summary>
        /// Ensures the workspace directory exists.
        /// </summary>
        private void EnsureWorkspaceExists()
        {
            if (!Directory.Exists(WorkspacePath))
            {
                Directory.CreateDirectory(WorkspacePath);
            }
        }

        /// <summary>
        /// Gets all files in the workspace.
        /// </summary>
        public IEnumerable<WorkspaceFileInfo> GetWorkspaceFiles()
        {
            var files = new List<WorkspaceFileInfo>();

            if (!Directory.Exists(WorkspacePath))
            {
                return files;
            }

            // Scan all subdirectories for CAD files
            var cadExtensions = new[] { ".sldprt", ".sldasm", ".slddrw" };

            foreach (var dir in Directory.GetDirectories(WorkspacePath, "*", SearchOption.AllDirectories))
            {
                var metadataPath = Path.Combine(dir, MetadataFileName);
                WorkspaceMetadata? metadata = null;

                if (File.Exists(metadataPath))
                {
                    try
                    {
                        var json = File.ReadAllText(metadataPath);
                        metadata = JsonConvert.DeserializeObject<WorkspaceMetadata>(json);
                    }
                    catch
                    {
                        // Ignore corrupt metadata files
                    }
                }

                foreach (var file in Directory.GetFiles(dir))
                {
                    var ext = Path.GetExtension(file).ToLowerInvariant();
                    if (!cadExtensions.Contains(ext))
                        continue;

                    var fileName = Path.GetFileName(file);
                    var fileMetadata = metadata?.Files?.FirstOrDefault(f =>
                        string.Equals(f.FileName, fileName, StringComparison.OrdinalIgnoreCase));

                    files.Add(new WorkspaceFileInfo
                    {
                        FileName = fileName,
                        FilePath = file,
                        IsDirectory = false,
                        ArasId = fileMetadata?.CadDocumentId,
                        ArasItemNumber = fileMetadata?.ItemNumber,
                        ArasRevision = fileMetadata?.Revision,
                        ArasChecksum = fileMetadata?.Checksum,
                        ItemType = "CAD",
                        Status = DetermineFileStatus(file, fileMetadata)
                    });
                }
            }

            // Also check root workspace for files
            foreach (var file in Directory.GetFiles(WorkspacePath))
            {
                var ext = Path.GetExtension(file).ToLowerInvariant();
                if (!cadExtensions.Contains(ext))
                    continue;

                files.Add(new WorkspaceFileInfo
                {
                    FileName = Path.GetFileName(file),
                    FilePath = file,
                    IsDirectory = false,
                    Status = FileStatus.NotInAras
                });
            }

            return files.OrderBy(f => f.FileName);
        }

        /// <summary>
        /// Downloads a file from Aras to the local workspace.
        /// </summary>
        public async Task<string> DownloadFileAsync(ArasClient arasClient, CadDocument cadDoc, string serverUrl)
        {
            if (string.IsNullOrEmpty(cadDoc.NativeFileId))
            {
                throw new InvalidOperationException("CAD document has no native file.");
            }

            // Create folder structure
            var serverFolder = SanitizeFolderName(new Uri(serverUrl).Host);
            var itemFolder = SanitizeFolderName(cadDoc.ItemNumber);
            var targetDir = Path.Combine(WorkspacePath, serverFolder, itemFolder);

            if (!Directory.Exists(targetDir))
            {
                Directory.CreateDirectory(targetDir);
            }

            // Download file
            var fileName = cadDoc.NativeFileName ?? $"{cadDoc.ItemNumber}.sldprt";
            var targetPath = Path.Combine(targetDir, fileName);

            using (var stream = await arasClient.DownloadFileAsync(cadDoc.NativeFileId))
            using (var fileStream = File.Create(targetPath))
            {
                await stream.CopyToAsync(fileStream);
            }

            // Save metadata
            SaveFileMetadata(targetDir, new FileMetadata
            {
                FileName = fileName,
                CadDocumentId = cadDoc.Id,
                ItemNumber = cadDoc.ItemNumber,
                Revision = cadDoc.MajorRev,
                Checksum = ComputeFileChecksum(targetPath),
                DownloadedOn = DateTime.UtcNow
            });

            return targetPath;
        }

        /// <summary>
        /// Uploads a file to Aras vault and updates the CAD document.
        /// </summary>
        public async Task UploadFileAsync(ArasClient arasClient, string localFilePath, string cadDocId)
        {
            var fileName = Path.GetFileName(localFilePath);

            // Upload file to vault
            var arasFile = await arasClient.UploadFileAsync(localFilePath, fileName);

            // Update CAD document with new file reference
            var cadDoc = new CadDocument
            {
                NativeFileId = arasFile.Id
            };

            await arasClient.UpdatePartAsync(cadDocId, new Part()); // This needs proper implementation

            // Update local metadata
            var dir = Path.GetDirectoryName(localFilePath)!;
            var metadataPath = Path.Combine(dir, MetadataFileName);

            if (File.Exists(metadataPath))
            {
                var json = File.ReadAllText(metadataPath);
                var metadata = JsonConvert.DeserializeObject<WorkspaceMetadata>(json) ?? new WorkspaceMetadata();

                var fileMeta = metadata.Files?.FirstOrDefault(f =>
                    string.Equals(f.FileName, fileName, StringComparison.OrdinalIgnoreCase));

                if (fileMeta != null)
                {
                    fileMeta.Checksum = ComputeFileChecksum(localFilePath);
                    fileMeta.UploadedOn = DateTime.UtcNow;

                    File.WriteAllText(metadataPath, JsonConvert.SerializeObject(metadata, Formatting.Indented));
                }
            }
        }

        /// <summary>
        /// Gets the Aras ID for a local file, if it exists.
        /// </summary>
        public string? GetArasIdForFile(string? localFilePath)
        {
            if (string.IsNullOrEmpty(localFilePath))
                return null;

            var dir = Path.GetDirectoryName(localFilePath);
            if (string.IsNullOrEmpty(dir))
                return null;

            var metadataPath = Path.Combine(dir, MetadataFileName);
            if (!File.Exists(metadataPath))
                return null;

            try
            {
                var json = File.ReadAllText(metadataPath);
                var metadata = JsonConvert.DeserializeObject<WorkspaceMetadata>(json);

                var fileName = Path.GetFileName(localFilePath);
                var fileMeta = metadata?.Files?.FirstOrDefault(f =>
                    string.Equals(f.FileName, fileName, StringComparison.OrdinalIgnoreCase));

                return fileMeta?.CadDocumentId;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Removes a file from the workspace.
        /// </summary>
        public void RemoveFile(string filePath)
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }

            // Clean up empty directories
            var dir = Path.GetDirectoryName(filePath);
            while (!string.IsNullOrEmpty(dir) && dir != WorkspacePath)
            {
                if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
                {
                    Directory.Delete(dir);
                    dir = Path.GetDirectoryName(dir);
                }
                else
                {
                    break;
                }
            }
        }

        /// <summary>
        /// Saves metadata for a file in its directory.
        /// </summary>
        private void SaveFileMetadata(string directory, FileMetadata fileMeta)
        {
            var metadataPath = Path.Combine(directory, MetadataFileName);
            WorkspaceMetadata metadata;

            if (File.Exists(metadataPath))
            {
                var json = File.ReadAllText(metadataPath);
                metadata = JsonConvert.DeserializeObject<WorkspaceMetadata>(json) ?? new WorkspaceMetadata();
            }
            else
            {
                metadata = new WorkspaceMetadata();
            }

            metadata.Files ??= new List<FileMetadata>();

            // Update or add file metadata
            var existing = metadata.Files.FirstOrDefault(f =>
                string.Equals(f.FileName, fileMeta.FileName, StringComparison.OrdinalIgnoreCase));

            if (existing != null)
            {
                metadata.Files.Remove(existing);
            }

            metadata.Files.Add(fileMeta);

            File.WriteAllText(metadataPath, JsonConvert.SerializeObject(metadata, Formatting.Indented));
        }

        private FileStatus DetermineFileStatus(string filePath, FileMetadata? metadata)
        {
            if (metadata == null)
            {
                return FileStatus.NotInAras;
            }

            // Check if file has been modified locally
            var currentChecksum = ComputeFileChecksum(filePath);
            if (currentChecksum != metadata.Checksum)
            {
                return FileStatus.Modified;
            }

            // TODO: Check lock status with Aras
            // For now, just return UpToDate
            return FileStatus.UpToDate;
        }

        private static string ComputeFileChecksum(string filePath)
        {
            using var md5 = System.Security.Cryptography.MD5.Create();
            using var stream = File.OpenRead(filePath);
            var hash = md5.ComputeHash(stream);
            return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        }

        private static string SanitizeFolderName(string name)
        {
            var invalid = Path.GetInvalidFileNameChars();
            return new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        }
    }

    /// <summary>
    /// Metadata stored for each workspace directory.
    /// </summary>
    public class WorkspaceMetadata
    {
        [JsonProperty("files")]
        public List<FileMetadata>? Files { get; set; }
    }

    /// <summary>
    /// Metadata for a single file in the workspace.
    /// </summary>
    public class FileMetadata
    {
        [JsonProperty("fileName")]
        public string FileName { get; set; } = string.Empty;

        [JsonProperty("cadDocumentId")]
        public string? CadDocumentId { get; set; }

        [JsonProperty("partId")]
        public string? PartId { get; set; }

        [JsonProperty("itemNumber")]
        public string? ItemNumber { get; set; }

        [JsonProperty("revision")]
        public string? Revision { get; set; }

        [JsonProperty("checksum")]
        public string? Checksum { get; set; }

        [JsonProperty("downloadedOn")]
        public DateTime? DownloadedOn { get; set; }

        [JsonProperty("uploadedOn")]
        public DateTime? UploadedOn { get; set; }

        [JsonProperty("lockedByUserId")]
        public string? LockedByUserId { get; set; }
    }

    /// <summary>
    /// Information about a file in the workspace.
    /// </summary>
    public class WorkspaceFileInfo
    {
        public string FileName { get; set; } = string.Empty;
        public string? FilePath { get; set; }
        public bool IsDirectory { get; set; }
        public string? ArasId { get; set; }
        public string? ArasItemNumber { get; set; }
        public string? ArasRevision { get; set; }
        public string? ArasChecksum { get; set; }
        public string ItemType { get; set; } = "CAD";
        public FileStatus Status { get; set; }
    }

    /// <summary>
    /// Status of a file relative to Aras.
    /// </summary>
    public enum FileStatus
    {
        /// <summary>File is not tracked in Aras.</summary>
        NotInAras,

        /// <summary>File matches Aras version.</summary>
        UpToDate,

        /// <summary>File has local modifications.</summary>
        Modified,

        /// <summary>Aras has a newer version.</summary>
        OutOfDate,

        /// <summary>Both local and Aras have changes.</summary>
        Conflict,

        /// <summary>File is checked out by current user.</summary>
        CheckedOut,

        /// <summary>File is locked by another user.</summary>
        LockedByOther
    }
}
