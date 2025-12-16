using System.Windows.Controls;
using SolidWorksAras.Addin.TaskPane.ViewModels;

namespace SolidWorksAras.Addin.TaskPane
{
    /// <summary>
    /// Connection tab view for managing Aras server connections.
    /// </summary>
    public partial class ConnectionView : UserControl
    {
        /// <summary>
        /// Creates a new ConnectionView.
        /// </summary>
        public ConnectionView()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Initializes the view with its view model.
        /// </summary>
        public void Initialize(ConnectionViewModel viewModel)
        {
            DataContext = viewModel;
        }
    }
}
