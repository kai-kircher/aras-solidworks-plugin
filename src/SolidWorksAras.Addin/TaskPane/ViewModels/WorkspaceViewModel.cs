using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using SolidWorksAras.Core.Aras;
using SolidWorksAras.Core.Configuration;
using SolidWorksAras.Core.Workspace;

namespace SolidWorksAras.Addin.TaskPane.ViewModels
{
    /// <summary>
    /// View model for the Workspace tab.
    /// </summary>
    public partial class WorkspaceViewModel : ObservableObject
    {
        private readonly ISldWorks _swApp;
        private readonly ArasClient _arasClient;
        private readonly WorkspaceManager _workspaceManager;
        private readonly ConnectionProfile _connectionProfile;

        public WorkspaceViewModel(ISldWorks swApp, ArasClient arasClient, WorkspaceManager workspaceManager, ConnectionProfile connectionProfile)
        {
            _swApp = swApp;
            _arasClient = arasClient;
            _workspaceManager = workspaceManager;
            _connectionProfile = connectionProfile;

            WorkspaceItems = new ObservableCollection<WorkspaceItemViewModel>();
            WorkspacePath = workspaceManager.WorkspacePath;

            RefreshWorkspace();
        }

        [ObservableProperty]
        private string _workspacePath = string.Empty;

        [ObservableProperty]
        private ObservableCollection<WorkspaceItemViewModel> _workspaceItems;

        [ObservableProperty]
        private WorkspaceItemViewModel? _selectedItem;

        [ObservableProperty]
        private bool _hasSelectedItem;

        partial void OnSelectedItemChanged(WorkspaceItemViewModel? value)
        {
            HasSelectedItem = value != null;
        }

        [RelayCommand]
        private void OpenFile()
        {
            if (SelectedItem?.FilePath == null) return;

            try
            {
                int errors = 0;
                int warnings = 0;
                _swApp.OpenDoc6(
                    SelectedItem.FilePath,
                    (int)GetDocType(SelectedItem.FilePath),
                    (int)swOpenDocOptions_e.swOpenDocOptions_Silent,
                    "",
                    ref errors,
                    ref warnings);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Failed to open file: {ex.Message}", "Error",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }

        [RelayCommand]
        private async Task CheckOutAsync()
        {
            if (SelectedItem?.ArasId == null || !_connectionProfile.IsConnected) return;

            try
            {
                await _arasClient.LockItemAsync(SelectedItem.ItemType, SelectedItem.ArasId);
                SelectedItem.IsCheckedOutByMe = true;
                SelectedItem.RefreshStatus();

                // Download latest version
                await GetLatestAsync();
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Check out failed: {ex.Message}", "Error",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }

        [RelayCommand]
        private async Task CheckInAsync()
        {
            if (SelectedItem?.ArasId == null || !_connectionProfile.IsConnected) return;

            try
            {
                // Upload file to vault
                if (SelectedItem.FilePath != null && File.Exists(SelectedItem.FilePath))
                {
                    await _workspaceManager.UploadFileAsync(_arasClient, SelectedItem.FilePath, SelectedItem.ArasId);
                }

                // Unlock item
                await _arasClient.UnlockItemAsync(SelectedItem.ItemType, SelectedItem.ArasId);
                SelectedItem.IsCheckedOutByMe = false;
                SelectedItem.RefreshStatus();
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Check in failed: {ex.Message}", "Error",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }

        [RelayCommand]
        private async Task UndoCheckOutAsync()
        {
            if (SelectedItem?.ArasId == null || !_connectionProfile.IsConnected) return;

            var result = System.Windows.MessageBox.Show(
                "Discard local changes and unlock the item?",
                "Undo Check Out",
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Question);

            if (result != System.Windows.MessageBoxResult.Yes) return;

            try
            {
                await _arasClient.UnlockItemAsync(SelectedItem.ItemType, SelectedItem.ArasId);
                SelectedItem.IsCheckedOutByMe = false;

                // Revert to server version
                await GetLatestAsync();
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Undo check out failed: {ex.Message}", "Error",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }

        [RelayCommand]
        private async Task GetLatestAsync()
        {
            if (SelectedItem?.ArasId == null || !_connectionProfile.IsConnected) return;

            try
            {
                var cadDoc = await _arasClient.GetCadDocumentAsync(SelectedItem.ArasId);
                if (cadDoc != null)
                {
                    await _workspaceManager.DownloadFileAsync(_arasClient, cadDoc, _connectionProfile.ServerUrl);
                    SelectedItem.RefreshStatus();
                }
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Download failed: {ex.Message}", "Error",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }

        [RelayCommand]
        private void Compare()
        {
            // Future: implement file comparison
            System.Windows.MessageBox.Show("File comparison not yet implemented.", "Compare",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
        }

        [RelayCommand]
        private void CreateInAras()
        {
            if (SelectedItem?.FilePath == null) return;

            // Open create dialog
            // For now, show a message
            System.Windows.MessageBox.Show("Create in Aras dialog will be shown here.", "Create in Aras",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
        }

        [RelayCommand]
        private void RemoveFromWorkspace()
        {
            if (SelectedItem?.FilePath == null) return;

            var result = System.Windows.MessageBox.Show(
                "Remove this file from the local workspace?\nThe file will be deleted from your computer.",
                "Remove from Workspace",
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Question);

            if (result == System.Windows.MessageBoxResult.Yes)
            {
                try
                {
                    _workspaceManager.RemoveFile(SelectedItem.FilePath);
                    WorkspaceItems.Remove(SelectedItem);
                    SelectedItem = null;
                }
                catch (Exception ex)
                {
                    System.Windows.MessageBox.Show($"Failed to remove file: {ex.Message}", "Error",
                        System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
                }
            }
        }

        [RelayCommand]
        private void Refresh()
        {
            RefreshWorkspace();
        }

        /// <summary>
        /// Refreshes the workspace file list.
        /// </summary>
        public void RefreshWorkspace()
        {
            WorkspaceItems.Clear();

            var files = _workspaceManager.GetWorkspaceFiles();
            foreach (var fileInfo in files)
            {
                var item = new WorkspaceItemViewModel(fileInfo, _connectionProfile);
                WorkspaceItems.Add(item);
            }
        }

        /// <summary>
        /// Called when connection state changes.
        /// </summary>
        public void OnConnectionStateChanged(bool isConnected)
        {
            // Refresh status of all items when connection changes
            foreach (var item in WorkspaceItems)
            {
                item.RefreshStatus();
            }
        }

        private swDocumentTypes_e GetDocType(string filePath)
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
    }

    /// <summary>
    /// View model for a single workspace item.
    /// </summary>
    public partial class WorkspaceItemViewModel : ObservableObject
    {
        private readonly WorkspaceFileInfo _fileInfo;
        private readonly ConnectionProfile _connectionProfile;

        public WorkspaceItemViewModel(WorkspaceFileInfo fileInfo, ConnectionProfile connectionProfile)
        {
            _fileInfo = fileInfo;
            _connectionProfile = connectionProfile;
            RefreshStatus();
        }

        public string DisplayName => _fileInfo.FileName;
        public string? FilePath => _fileInfo.FilePath;
        public string? ArasId => _fileInfo.ArasId;
        public string? ArasItemNumber => _fileInfo.ArasItemNumber;
        public string? ArasRevision => _fileInfo.ArasRevision;
        public string ItemType => _fileInfo.ItemType;
        public bool HasArasLink => !string.IsNullOrEmpty(_fileInfo.ArasId);

        public string Icon => _fileInfo.IsDirectory ? "\uD83D\uDCC1" : "\uD83D\uDCC4"; // Folder or document icon

        public ObservableCollection<WorkspaceItemViewModel> Children { get; } = new();

        [ObservableProperty]
        private bool _isCheckedOutByMe;

        [ObservableProperty]
        private bool _isLockedByOther;

        [ObservableProperty]
        private string _statusText = "Unknown";

        [ObservableProperty]
        private Brush _statusColor = Brushes.Gray;

        public void RefreshStatus()
        {
            var status = _fileInfo.Status;

            StatusText = status switch
            {
                FileStatus.UpToDate => "Up to date",
                FileStatus.Modified => "Modified",
                FileStatus.CheckedOut => "Checked out",
                FileStatus.LockedByOther => "Locked",
                FileStatus.OutOfDate => "Out of date",
                FileStatus.NotInAras => "Not in Aras",
                FileStatus.Conflict => "Conflict",
                _ => "Unknown"
            };

            StatusColor = status switch
            {
                FileStatus.UpToDate => Brushes.Green,
                FileStatus.Modified => Brushes.Orange,
                FileStatus.CheckedOut => Brushes.Blue,
                FileStatus.LockedByOther => Brushes.Red,
                FileStatus.OutOfDate => Brushes.Purple,
                FileStatus.NotInAras => Brushes.Gray,
                FileStatus.Conflict => Brushes.Red,
                _ => Brushes.Gray
            };

            IsCheckedOutByMe = status == FileStatus.CheckedOut;
            IsLockedByOther = status == FileStatus.LockedByOther;
        }
    }
}
