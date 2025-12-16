using System.Windows.Controls;
using SolidWorksAras.Addin.TaskPane.ViewModels;

namespace SolidWorksAras.Addin.TaskPane
{
    /// <summary>
    /// Search tab view for finding Parts and CAD Documents in Aras.
    /// </summary>
    public partial class SearchView : UserControl
    {
        /// <summary>
        /// Creates a new SearchView.
        /// </summary>
        public SearchView()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Initializes the view with its view model.
        /// </summary>
        public void Initialize(SearchViewModel viewModel)
        {
            DataContext = viewModel;
        }
    }
}
