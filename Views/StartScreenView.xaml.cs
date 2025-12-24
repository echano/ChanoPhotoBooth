using System.Windows.Controls;
using ChanoPhotoBooth.ViewModels;

namespace ChanoPhotoBooth.Views
{
    public partial class StartScreenView : UserControl
    {
        public StartScreenView(PhotoBoothViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}

