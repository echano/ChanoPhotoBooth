using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using ChanoPhotoBooth.ViewModels;

namespace ChanoPhotoBooth.Views
{
    public partial class FinalPreviewScreenView : UserControl
    {
        private readonly PhotoBoothViewModel _viewModel;

        public FinalPreviewScreenView(PhotoBoothViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
            Loaded += FinalPreviewScreenView_Loaded;
        }

        private void FinalPreviewScreenView_Loaded(object sender, RoutedEventArgs e)
        {
            UpdatePreview();
        }

        private void UpdatePreview()
        {
            var session = _viewModel.CurrentSession;
            if (session?.FinalComposedImagePath != null && File.Exists(session.FinalComposedImagePath))
            {
                try
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.UriSource = new System.Uri(session.FinalComposedImagePath, System.UriKind.Absolute);
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.EndInit();
                    PreviewImage.Source = bitmap;
                }
                catch
                {
                    PreviewImage.Source = null;
                }
            }
        }
    }
}

