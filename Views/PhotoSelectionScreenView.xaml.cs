using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ChanoPhotoBooth.ViewModels;

namespace ChanoPhotoBooth.Views
{
    public partial class PhotoSelectionScreenView : UserControl
    {
        private readonly PhotoBoothViewModel _viewModel;

        public PhotoSelectionScreenView(PhotoBoothViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
            Loaded += PhotoSelectionScreenView_Loaded;
            
            // Subscribe to property changes to update display
            _viewModel.PropertyChanged += ViewModel_PropertyChanged;
        }

        private void ViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(_viewModel.SelectedIndices) ||
                e.PropertyName == nameof(_viewModel.SelectedSlotIndex) ||
                e.PropertyName == nameof(_viewModel.CapturedPhotos) ||
                e.PropertyName == nameof(_viewModel.PreviewImagePath) ||
                e.PropertyName == nameof(_viewModel.SelectedDesign))
            {
                UpdateSlotDisplay();
                UpdatePhotoDisplay();
            }
        }

        private void PhotoSelectionScreenView_Loaded(object sender, RoutedEventArgs e)
        {
            UpdatePhotoDisplay();
            UpdateSlotDisplay();
        }

        private void UpdatePhotoDisplay()
        {
            var photos = _viewModel.CapturedPhotos;
            
            LoadImage(Photo1, photos.Count > 0 ? photos[0] : null);
            LoadImage(Photo2, photos.Count > 1 ? photos[1] : null);
            LoadImage(Photo3, photos.Count > 2 ? photos[2] : null);
            LoadImage(Photo4, photos.Count > 3 ? photos[3] : null);
            LoadImage(Photo5, photos.Count > 4 ? photos[4] : null);
            LoadImage(Photo6, photos.Count > 5 ? photos[5] : null);
        }

        private void UpdateSlotDisplay()
        {
            // Update preview image if available
            var previewPath = _viewModel.PreviewImagePath;
            LoadImage(PreviewImage, previewPath);
        }

        private void UpdateSlotBorders()
        {
            // No longer needed - slots are part of preview image
        }

        private void LoadImage(Image image, string? imagePath)
        {
            if (string.IsNullOrEmpty(imagePath))
            {
                image.Source = null;
                return;
            }

            // Check if the file exists (either the actual file or a placeholder)
            string actualPath = imagePath;
            if (!System.IO.File.Exists(actualPath))
            {
                // Check if there's a placeholder file
                string placeholderPath = imagePath + ".placeholder";
                if (System.IO.File.Exists(placeholderPath))
                {
                    // File doesn't exist but placeholder does - show a placeholder image
                    image.Source = null; // Could show a "photo not available" placeholder image here
                    return;
                }
                else
                {
                    // Neither file nor placeholder exists
                    image.Source = null;
                    return;
                }
            }

            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new System.Uri(actualPath, System.UriKind.Absolute);
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                image.Source = bitmap;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error loading image {imagePath}: {ex.Message}");
                image.Source = null;
            }
        }

        private void Photo_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement element && element.Tag is string tag && int.TryParse(tag, out int photoIndex))
            {
                _viewModel.SelectPhoto(photoIndex);
                UpdateSlotDisplay();
            }
        }

        private void PreviewImage_MouseDown(object sender, MouseButtonEventArgs e)
        {
            // Calculate which slot was clicked based on mouse position
            // This is approximate - in a real implementation, you'd need to calculate
            // based on the actual slot positions in the design template
            if (sender is Image image)
            {
                var position = e.GetPosition(image);
                var normalizedX = position.X / image.ActualWidth;
                var normalizedY = position.Y / image.ActualHeight;
                
                // Approximate slot positions (assuming 4 slots arranged vertically)
                // Slot 0: top, Slot 1: second, Slot 2: third, Slot 3: bottom
                int slotIndex = -1;
                if (normalizedY < 0.25)
                    slotIndex = 0;
                else if (normalizedY < 0.5)
                    slotIndex = 1;
                else if (normalizedY < 0.75)
                    slotIndex = 2;
                else
                    slotIndex = 3;
                
                _viewModel.SelectSlotForReplacement(slotIndex);
                UpdateSlotDisplay();
            }
        }
    }
}

