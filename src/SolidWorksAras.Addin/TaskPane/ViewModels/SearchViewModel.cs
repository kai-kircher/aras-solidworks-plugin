using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SolidWorksAras.Core.Aras;
using SolidWorksAras.Core.Aras.Models;
using SolidWorksAras.Core.Configuration;
using SolidWorksAras.Core.Workspace;

namespace SolidWorksAras.Addin.TaskPane.ViewModels
{
    /// <summary>
    /// View model for the Search tab.
    /// </summary>
    public partial class SearchViewModel : ObservableObject
    {
        private readonly ArasClient _arasClient;
        private readonly WorkspaceManager _workspaceManager;
        private readonly ConnectionProfile _connectionProfile;

        public SearchViewModel(ArasClient arasClient, WorkspaceManager workspaceManager, ConnectionProfile connectionProfile)
        {
            _arasClient = arasClient;
            _workspaceManager = workspaceManager;
            _connectionProfile = connectionProfile;

            SearchResults = new ObservableCollection<ArasItem>();
            AvailableStates = new[] { "(All)", "Preliminary", "In Review", "Released", "Obsolete" };
            AvailableClassifications = new[] { "(All)", "Component", "Assembly", "Raw Material" };
            SelectedState = "(All)";
            SelectedClassification = "(All)";
            CurrentVersionsOnly = true;
        }

        [ObservableProperty]
        private string _searchText = string.Empty;

        [ObservableProperty]
        private bool _searchParts = true;

        [ObservableProperty]
        private bool _searchCadDocs;

        [ObservableProperty]
        private string[] _availableStates = Array.Empty<string>();

        [ObservableProperty]
        private string _selectedState = "(All)";

        [ObservableProperty]
        private string[] _availableClassifications = Array.Empty<string>();

        [ObservableProperty]
        private string _selectedClassification = "(All)";

        [ObservableProperty]
        private bool _currentVersionsOnly = true;

        [ObservableProperty]
        private ObservableCollection<ArasItem> _searchResults;

        [ObservableProperty]
        private ArasItem? _selectedResult;

        [ObservableProperty]
        private bool _isSearching;

        [ObservableProperty]
        private bool _showNoResults;

        [ObservableProperty]
        private bool _isNotConnected = true;

        [RelayCommand]
        private async Task SearchAsync()
        {
            if (!_connectionProfile.IsConnected)
            {
                return;
            }

            try
            {
                IsSearching = true;
                ShowNoResults = false;
                SearchResults.Clear();

                // Build OData filter
                var filter = BuildSearchFilter();

                if (SearchParts)
                {
                    var parts = await _arasClient.SearchPartsAsync(filter);
                    foreach (var part in parts)
                    {
                        SearchResults.Add(part);
                    }
                }
                else
                {
                    var cadDocs = await _arasClient.SearchCadDocumentsAsync(filter);
                    foreach (var cadDoc in cadDocs)
                    {
                        SearchResults.Add(cadDoc);
                    }
                }

                ShowNoResults = SearchResults.Count == 0;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Search failed: {ex.Message}");
            }
            finally
            {
                IsSearching = false;
            }
        }

        [RelayCommand]
        private async Task OpenSelectedAsync()
        {
            if (SelectedResult == null) return;

            try
            {
                // Get the CAD document associated with this item
                CadDocument? cadDoc = null;

                if (SelectedResult is Part part)
                {
                    cadDoc = await _arasClient.GetPartCadDocumentAsync(part.Id);
                }
                else if (SelectedResult is CadDocument cd)
                {
                    cadDoc = cd;
                }

                if (cadDoc?.NativeFileId == null)
                {
                    System.Windows.MessageBox.Show("No CAD file associated with this item.", "Cannot Open",
                        System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                    return;
                }

                // Download and open the file
                var localPath = await _workspaceManager.DownloadFileAsync(
                    _arasClient, cadDoc, _connectionProfile.ServerUrl);

                // Open in SolidWorks (handled by workspace view model or directly)
                OnFileReadyToOpen?.Invoke(this, localPath);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Failed to open file: {ex.Message}", "Error",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }

        [RelayCommand]
        private async Task DownloadSelectedAsync()
        {
            if (SelectedResult == null) return;

            try
            {
                CadDocument? cadDoc = null;

                if (SelectedResult is Part part)
                {
                    cadDoc = await _arasClient.GetPartCadDocumentAsync(part.Id);
                }
                else if (SelectedResult is CadDocument cd)
                {
                    cadDoc = cd;
                }

                if (cadDoc?.NativeFileId == null)
                {
                    System.Windows.MessageBox.Show("No CAD file associated with this item.", "Cannot Download",
                        System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                    return;
                }

                await _workspaceManager.DownloadFileAsync(_arasClient, cadDoc, _connectionProfile.ServerUrl);

                System.Windows.MessageBox.Show("File downloaded to workspace.", "Download Complete",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Failed to download file: {ex.Message}", "Error",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }

        [RelayCommand]
        private void ViewDetails()
        {
            if (SelectedResult == null) return;

            // Open details dialog or panel
            // For now, just show basic info
            var info = $"Item Number: {SelectedResult.ItemNumber}\n" +
                      $"Name: {SelectedResult.Name}\n" +
                      $"State: {SelectedResult.State}\n" +
                      $"Revision: {SelectedResult.MajorRev}";

            System.Windows.MessageBox.Show(info, "Item Details",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
        }

        /// <summary>
        /// Event raised when a file is ready to open in SolidWorks.
        /// </summary>
        public event EventHandler<string>? OnFileReadyToOpen;

        /// <summary>
        /// Called when connection state changes.
        /// </summary>
        public void OnConnectionStateChanged(bool isConnected)
        {
            IsNotConnected = !isConnected;
            if (!isConnected)
            {
                SearchResults.Clear();
                ShowNoResults = false;
            }
        }

        private string BuildSearchFilter()
        {
            var filters = new System.Collections.Generic.List<string>();

            // Text search
            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                filters.Add($"(contains(item_number, '{SearchText}') or contains(name, '{SearchText}'))");
            }

            // State filter
            if (SelectedState != "(All)")
            {
                filters.Add($"state eq '{SelectedState}'");
            }

            // Classification filter
            if (SelectedClassification != "(All)")
            {
                filters.Add($"classification eq '{SelectedClassification}'");
            }

            // Current versions only
            if (CurrentVersionsOnly)
            {
                filters.Add("is_current eq true");
            }

            return string.Join(" and ", filters);
        }
    }
}
