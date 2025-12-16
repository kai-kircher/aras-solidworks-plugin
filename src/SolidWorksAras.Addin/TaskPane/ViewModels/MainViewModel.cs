using System;
using CommunityToolkit.Mvvm.ComponentModel;
using SolidWorks.Interop.sldworks;
using SolidWorksAras.Core.Aras;
using SolidWorksAras.Core.Configuration;
using SolidWorksAras.Core.Workspace;

namespace SolidWorksAras.Addin.TaskPane.ViewModels
{
    /// <summary>
    /// Main view model that coordinates all tab view models.
    /// </summary>
    public partial class MainViewModel : ObservableObject
    {
        private readonly ISldWorks _swApp;
        private readonly PluginSettings _settings;
        private readonly ArasClient _arasClient;
        private readonly WorkspaceManager _workspaceManager;

        /// <summary>
        /// Creates a new MainViewModel.
        /// </summary>
        public MainViewModel(ISldWorks swApp, PluginSettings settings)
        {
            _swApp = swApp;
            _settings = settings;

            // Initialize shared services
            var connectionProfile = new ConnectionProfile();
            _arasClient = new ArasClient(connectionProfile);
            _workspaceManager = new WorkspaceManager(settings.WorkspacePath);

            // Initialize child view models
            ConnectionViewModel = new ConnectionViewModel(_settings, connectionProfile, _arasClient);
            SearchViewModel = new SearchViewModel(_arasClient, _workspaceManager, connectionProfile);
            WorkspaceViewModel = new WorkspaceViewModel(_swApp, _arasClient, _workspaceManager, connectionProfile);
            BomViewModel = new BomViewModel(_swApp, _arasClient, _workspaceManager, connectionProfile);

            // Wire up connection state changes
            ConnectionViewModel.ConnectionStateChanged += OnConnectionStateChanged;
        }

        /// <summary>
        /// View model for the Connection tab.
        /// </summary>
        public ConnectionViewModel ConnectionViewModel { get; }

        /// <summary>
        /// View model for the Search tab.
        /// </summary>
        public SearchViewModel SearchViewModel { get; }

        /// <summary>
        /// View model for the Workspace tab.
        /// </summary>
        public WorkspaceViewModel WorkspaceViewModel { get; }

        /// <summary>
        /// View model for the BOM tab.
        /// </summary>
        public BomViewModel BomViewModel { get; }

        /// <summary>
        /// Called when a document is loaded in SolidWorks.
        /// </summary>
        public void OnDocumentLoaded(string docPathName)
        {
            WorkspaceViewModel.RefreshWorkspace();
            BomViewModel.OnDocumentLoaded(docPathName);
        }

        /// <summary>
        /// Called when a document is closed in SolidWorks.
        /// </summary>
        public void OnDocumentClosed(string docPathName)
        {
            WorkspaceViewModel.RefreshWorkspace();
            BomViewModel.OnDocumentClosed(docPathName);
        }

        /// <summary>
        /// Called when the active document changes in SolidWorks.
        /// </summary>
        public void OnActiveDocumentChanged()
        {
            BomViewModel.OnActiveDocumentChanged(_swApp.ActiveDoc as ModelDoc2);
        }

        private void OnConnectionStateChanged(object? sender, bool isConnected)
        {
            // Notify other view models of connection state change
            SearchViewModel.OnConnectionStateChanged(isConnected);
            WorkspaceViewModel.OnConnectionStateChanged(isConnected);
            BomViewModel.OnConnectionStateChanged(isConnected);
        }
    }
}
