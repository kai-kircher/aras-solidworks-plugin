using System.Windows.Controls;
using SolidWorksAras.Addin.TaskPane.ViewModels;

namespace SolidWorksAras.Addin.TaskPane
{
    /// <summary>
    /// Workspace tab view for managing local files and their Aras status.
    /// </summary>
    public partial class WorkspaceView : UserControl
    {
        /// <summary>
        /// Creates a new WorkspaceView.
        /// </summary>
        public WorkspaceView()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Initializes the view with its view model.
        /// </summary>
        public void Initialize(WorkspaceViewModel viewModel)
        {
            DataContext = viewModel;
        }
    }
}
