using System.Windows;
using ChanoPhotoBooth.Models;
using ChanoPhotoBooth.ViewModels;
using ChanoPhotoBooth.Views;

namespace ChanoPhotoBooth
{
    public partial class MainWindow : Window
    {
        private readonly PhotoBoothViewModel _viewModel;

        public MainWindow()
        {
            InitializeComponent();
            _viewModel = new PhotoBoothViewModel();
            DataContext = _viewModel;
            _viewModel.ScreenChanged += OnScreenChanged;
            
            // Set initial screen to Start
            OnScreenChanged(this, ScreenType.Start);
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            _viewModel.Initialize();
        }

        private void OnScreenChanged(object? sender, ScreenType screenType)
        {
            Dispatcher.Invoke(() =>
            {
                ScreenContainer.Content = screenType switch
                {
                    ScreenType.Start => new StartScreenView(_viewModel),
                    ScreenType.LivePreview => new LivePreviewScreenView(_viewModel),
                    ScreenType.PhotoSelection => new PhotoSelectionScreenView(_viewModel),
                    ScreenType.DesignSelection => new DesignSelectionScreenView(_viewModel),
                    ScreenType.FinalPreview => new FinalPreviewScreenView(_viewModel),
                    ScreenType.QRCode => new QRCodeScreenView(_viewModel),
                    _ => new StartScreenView(_viewModel)
                };
            });
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            _viewModel?.Cleanup();
        }
    }
}

