using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ChanoPhotoBooth.Models;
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
            if (sender is not Image image)
                return;

            var position = e.GetPosition(image);
            var slotIndex = GetSlotIndexFromClick(position, image.RenderSize);

            if (slotIndex >= 0)
            {
                _viewModel.SelectSlotForReplacement(slotIndex);
                UpdateSlotDisplay();
            }
        }

        private int GetSlotIndexFromClick(Point clickPosition, Size renderSize)
        {
            var design = _viewModel.SelectedDesign;
            if (design?.Slots == null || design.Slots.Count == 0)
            {
                return -1;
            }

            var designWidth = design.OutputWidth;
            var designHeight = design.OutputHeight;

            if (designWidth <= 0 || designHeight <= 0 || renderSize.Width <= 0 || renderSize.Height <= 0)
            {
                return -1;
            }

            // Maintain aspect ratio the same way the Image control does
            double scale = Math.Min(renderSize.Width / designWidth, renderSize.Height / designHeight);
            double displayWidth = designWidth * scale;
            double displayHeight = designHeight * scale;

            // Centered letterboxing offsets
            double offsetX = (renderSize.Width - displayWidth) / 2;
            double offsetY = (renderSize.Height - displayHeight) / 2;

            // Translate click to design coordinates
            double designX = (clickPosition.X - offsetX) / scale;
            double designY = (clickPosition.Y - offsetY) / scale;

            if (designX < 0 || designY < 0 || designX > designWidth || designY > designHeight)
            {
                return -1;
            }

            for (int i = 0; i < design.Slots.Count; i++)
            {
                var slot = design.Slots[i];
                if (designX >= slot.X && designX <= slot.X + slot.Width &&
                    designY >= slot.Y && designY <= slot.Y + slot.Height)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}

