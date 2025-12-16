using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SolidWorks.Interop.sldworks;
using SolidWorksAras.Core.Aras;
using SolidWorksAras.Core.Configuration;
using SolidWorksAras.Core.Sync;
using SolidWorksAras.Core.Workspace;

namespace SolidWorksAras.Addin.TaskPane.ViewModels
{
    /// <summary>
    /// View model for the BOM tab.
    /// </summary>
    public partial class BomViewModel : ObservableObject
    {
        private readonly ISldWorks _swApp;
        private readonly ArasClient _arasClient;
        private readonly WorkspaceManager _workspaceManager;
        private readonly ConnectionProfile _connectionProfile;
        private readonly BomMapper _bomMapper;
        private ModelDoc2? _activeDocument;

        public BomViewModel(ISldWorks swApp, ArasClient arasClient, WorkspaceManager workspaceManager, ConnectionProfile connectionProfile)
        {
            _swApp = swApp;
            _arasClient = arasClient;
            _workspaceManager = workspaceManager;
            _connectionProfile = connectionProfile;
            _bomMapper = new BomMapper(arasClient);

            BomItems = new ObservableCollection<BomItemViewModel>();
        }

        [ObservableProperty]
        private string _activeDocumentName = "(No document open)";

        [ObservableProperty]
        private ObservableCollection<BomItemViewModel> _bomItems;

        [ObservableProperty]
        private bool _isLoading;

        [ObservableProperty]
        private int _totalComponents;

        [ObservableProperty]
        private int _includedComponents;

        [ObservableProperty]
        private int _newComponents;

        [ObservableProperty]
        private int _modifiedComponents;

        [RelayCommand]
        private async Task LoadBomAsync()
        {
            if (_activeDocument == null) return;

            try
            {
                IsLoading = true;
                BomItems.Clear();

                // Extract BOM from SolidWorks assembly
                var swBom = await _bomMapper.ExtractSwBomAsync(_activeDocument);

                // Build view models
                foreach (var item in swBom)
                {
                    var vm = new BomItemViewModel(item);
                    vm.PropertyChanged += (s, e) => UpdateSummary();
                    BomItems.Add(vm);
                }

                UpdateSummary();
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Failed to load BOM: {ex.Message}", "Error",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task CompareWithArasAsync()
        {
            if (!_connectionProfile.IsConnected)
            {
                System.Windows.MessageBox.Show("Please connect to Aras first.", "Not Connected",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                return;
            }

            try
            {
                IsLoading = true;

                // Get the root assembly's Aras ID
                var rootArasId = _workspaceManager.GetArasIdForFile(_activeDocument?.GetPathName());
                if (string.IsNullOrEmpty(rootArasId))
                {
                    System.Windows.MessageBox.Show("This assembly is not linked to an Aras Part.", "Not Linked",
                        System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                    return;
                }

                // Fetch Aras BOM
                var arasBom = await _arasClient.GetPartBomAsync(rootArasId);

                // Compare and update UI
                await _bomMapper.CompareBomsAsync(BomItems.Select(b => b.BomMapping).ToList(), arasBom);

                foreach (var item in BomItems)
                {
                    item.RefreshStatus();
                }

                UpdateSummary();
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Comparison failed: {ex.Message}", "Error",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task PushToArasAsync()
        {
            if (!_connectionProfile.IsConnected)
            {
                System.Windows.MessageBox.Show("Please connect to Aras first.", "Not Connected",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                return;
            }

            var includedItems = BomItems.Where(b => b.IncludeInBom).ToList();
            if (includedItems.Count == 0)
            {
                System.Windows.MessageBox.Show("No items selected for push.", "Nothing to Push",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
                return;
            }

            var result = System.Windows.MessageBox.Show(
                $"Push {includedItems.Count} items to Aras?\n\n" +
                $"This will create/update Parts, CAD Documents, and relationships.",
                "Confirm Push",
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Question);

            if (result != System.Windows.MessageBoxResult.Yes) return;

            try
            {
                IsLoading = true;

                var mappings = includedItems.Select(i => i.BomMapping).ToList();
                await _bomMapper.PushToArasAsync(mappings, _activeDocument, _workspaceManager);

                System.Windows.MessageBox.Show("BOM successfully pushed to Aras.", "Success",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);

                // Refresh to show updated status
                await LoadBomAsync();
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Push failed: {ex.Message}", "Error",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task PullFromArasAsync()
        {
            if (!_connectionProfile.IsConnected)
            {
                System.Windows.MessageBox.Show("Please connect to Aras first.", "Not Connected",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                return;
            }

            System.Windows.MessageBox.Show(
                "Pull from Aras shows differences between Aras BOM and local assembly.\n" +
                "You will need to manually update the SolidWorks assembly to match.",
                "Pull from Aras",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Information);

            await CompareWithArasAsync();
        }

        [RelayCommand]
        private void MapComponent(BomItemViewModel item)
        {
            if (item == null) return;

            // Open mapping dialog
            // For now, show a simple input dialog
            System.Windows.MessageBox.Show(
                $"Map component dialog for: {item.ComponentName}\n\n" +
                "This will open a dialog to search/select an existing Aras Part or create a new one.",
                "Map Component",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Information);
        }

        /// <summary>
        /// Called when a document is loaded.
        /// </summary>
        public void OnDocumentLoaded(string docPathName)
        {
            // Check if it's the active document
        }

        /// <summary>
        /// Called when a document is closed.
        /// </summary>
        public void OnDocumentClosed(string docPathName)
        {
            if (_activeDocument?.GetPathName() == docPathName)
            {
                _activeDocument = null;
                ActiveDocumentName = "(No document open)";
                BomItems.Clear();
                UpdateSummary();
            }
        }

        /// <summary>
        /// Called when the active document changes.
        /// </summary>
        public void OnActiveDocumentChanged(ModelDoc2? doc)
        {
            _activeDocument = doc;

            if (doc != null)
            {
                ActiveDocumentName = System.IO.Path.GetFileName(doc.GetPathName());
            }
            else
            {
                ActiveDocumentName = "(No document open)";
            }

            // Clear BOM when document changes
            BomItems.Clear();
            UpdateSummary();
        }

        /// <summary>
        /// Called when connection state changes.
        /// </summary>
        public void OnConnectionStateChanged(bool isConnected)
        {
            // Could refresh Aras mapping status
        }

        private void UpdateSummary()
        {
            TotalComponents = BomItems.Count;
            IncludedComponents = BomItems.Count(b => b.IncludeInBom);
            NewComponents = BomItems.Count(b => b.IsNew);
            ModifiedComponents = BomItems.Count(b => b.IsModified);
        }
    }

    /// <summary>
    /// View model for a single BOM item.
    /// </summary>
    public partial class BomItemViewModel : ObservableObject
    {
        public BomItemViewModel(BomMapping mapping)
        {
            BomMapping = mapping;
            RefreshStatus();
        }

        public BomMapping BomMapping { get; }

        public string ComponentName => BomMapping.ComponentName;
        public string? ArasPartNumber => BomMapping.ArasPartNumber;
        public int SwQuantity => BomMapping.SwQuantity;
        public int Level => BomMapping.Level;

        public int IndentWidth => Level * 16;
        public string TreeIndicator => Level > 0 ? new string(' ', (Level - 1) * 2) + "├─" : "";

        public bool HasArasMapping => !string.IsNullOrEmpty(BomMapping.ArasPartId);
        public bool IsNew => !HasArasMapping && IncludeInBom;
        public bool NeedsMapping => !HasArasMapping && IncludeInBom;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsNew))]
        [NotifyPropertyChangedFor(nameof(NeedsMapping))]
        private bool _includeInBom;

        partial void OnIncludeInBomChanged(bool value)
        {
            BomMapping.ExcludeFromBom = !value;
        }

        [ObservableProperty]
        private int _overrideQuantity;

        partial void OnOverrideQuantityChanged(int value)
        {
            BomMapping.OverrideQuantity = value;
        }

        [ObservableProperty]
        private bool _isModified;

        [ObservableProperty]
        private string _statusTooltip = string.Empty;

        [ObservableProperty]
        private Brush _statusColor = Brushes.Gray;

        public void RefreshStatus()
        {
            IncludeInBom = !BomMapping.ExcludeFromBom;
            OverrideQuantity = BomMapping.OverrideQuantity > 0 ? BomMapping.OverrideQuantity : BomMapping.SwQuantity;

            // Determine status
            if (BomMapping.HasArasDifference)
            {
                StatusColor = Brushes.Orange;
                StatusTooltip = "Differs from Aras";
                IsModified = true;
            }
            else if (!HasArasMapping)
            {
                StatusColor = Brushes.Blue;
                StatusTooltip = "New - not in Aras";
            }
            else
            {
                StatusColor = Brushes.Green;
                StatusTooltip = "Matches Aras";
                IsModified = false;
            }
        }
    }
}
