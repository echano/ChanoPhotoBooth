using System.Windows.Controls;
using System.Windows.Media.Imaging;
using ChanoPhotoBooth.ViewModels;

namespace ChanoPhotoBooth.Views
{
    public partial class LivePreviewScreenView : UserControl
    {
        private readonly PhotoBoothViewModel _viewModel;

        public LivePreviewScreenView(PhotoBoothViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
            _viewModel = viewModel;
            
            // Subscribe to camera live view events
            Loaded += LivePreviewScreenView_Loaded;
            Unloaded += LivePreviewScreenView_Unloaded;
        }

        private void LivePreviewScreenView_Loaded(object sender, System.Windows.RoutedEventArgs e)
        {
            // Subscribe to camera service live view frames
            _viewModel.CameraService.LiveViewFrameReceived += CameraService_LiveViewFrameReceived;
        }

        private void LivePreviewScreenView_Unloaded(object sender, System.Windows.RoutedEventArgs e)
        {
            // Unsubscribe from camera service events
            _viewModel.CameraService.LiveViewFrameReceived -= CameraService_LiveViewFrameReceived;
        }

        private void CameraService_LiveViewFrameReceived(object? sender, BitmapImage frame)
        {
            // Update the live view image on the UI thread
            Dispatcher.Invoke(() =>
            {
                LiveViewImage.Source = frame;
            });
        }
    }
}

