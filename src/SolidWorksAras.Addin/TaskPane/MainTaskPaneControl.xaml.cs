using System.Windows.Controls;
using SolidWorks.Interop.sldworks;
using SolidWorksAras.Addin.TaskPane.ViewModels;
using SolidWorksAras.Core.Configuration;

namespace SolidWorksAras.Addin.TaskPane
{
    /// <summary>
    /// Main Task Pane control containing all tabs for Aras integration.
    /// </summary>
    public partial class MainTaskPaneControl : UserControl
    {
        private readonly MainViewModel _viewModel;

        /// <summary>
        /// Creates a new MainTaskPaneControl.
        /// </summary>
        /// <param name="swApp">The SolidWorks application instance.</param>
        /// <param name="settings">The plugin settings.</param>
        public MainTaskPaneControl(ISldWorks swApp, PluginSettings settings)
        {
            InitializeComponent();

            // Create the main view model
            _viewModel = new MainViewModel(swApp, settings);
            DataContext = _viewModel;

            // Initialize child views with the view model
            ConnectionView.Initialize(_viewModel.ConnectionViewModel);
            SearchView.Initialize(_viewModel.SearchViewModel);
            WorkspaceView.Initialize(_viewModel.WorkspaceViewModel);
            BomView.Initialize(_viewModel.BomViewModel);
        }

        /// <summary>
        /// Called when a document is loaded in SolidWorks.
        /// </summary>
        public void OnDocumentLoaded(string docPathName)
        {
            _viewModel.OnDocumentLoaded(docPathName);
        }

        /// <summary>
        /// Called when a document is closed in SolidWorks.
        /// </summary>
        public void OnDocumentClosed(string docPathName)
        {
            _viewModel.OnDocumentClosed(docPathName);
        }

        /// <summary>
        /// Called when the active document changes in SolidWorks.
        /// </summary>
        public void OnActiveDocumentChanged()
        {
            _viewModel.OnActiveDocumentChanged();
        }
    }
}
