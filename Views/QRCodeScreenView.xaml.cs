using System.Windows.Controls;
using ChanoPhotoBooth.ViewModels;

namespace ChanoPhotoBooth.Views
{
    public partial class QRCodeScreenView : UserControl
    {
        public QRCodeScreenView(PhotoBoothViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}

