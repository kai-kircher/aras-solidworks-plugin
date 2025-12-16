using System.Windows.Controls;
using SolidWorksAras.Addin.TaskPane.ViewModels;

namespace SolidWorksAras.Addin.TaskPane
{
    /// <summary>
    /// BOM tab view for managing Bill of Materials synchronization with Aras.
    /// </summary>
    public partial class BomView : UserControl
    {
        /// <summary>
        /// Creates a new BomView.
        /// </summary>
        public BomView()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Initializes the view with its view model.
        /// </summary>
        public void Initialize(BomViewModel viewModel)
        {
            DataContext = viewModel;
        }
    }
}
