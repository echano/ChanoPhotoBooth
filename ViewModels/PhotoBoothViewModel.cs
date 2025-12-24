using ChanoPhotoBooth.Models;
using ChanoPhotoBooth.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace ChanoPhotoBooth.ViewModels
{
    public class PhotoBoothViewModel : ViewModelBase
    {
        private readonly CameraService _cameraService;
        private readonly AwsS3Service _s3Service;
        private readonly QRCodeService _qrService;
        private readonly ImageCompositionService _compositionService;
        private readonly PrintService _printService;
        private readonly DesignService _designService;

        private PhotoSession _currentSession = new();
        private ScreenType _currentScreen = ScreenType.Start;
        private int _currentPhotoIndex = 0;
        private int _countdown = 3;
        private DispatcherTimer? _countdownTimer;
        private string _selectedFormat = "4x6";
        private ObservableCollection<Design> _availableDesigns = new();
        private Design? _selectedDesign;
        private int _selectedSlotIndex = -1; // For replacing photos

        public event EventHandler<ScreenType>? ScreenChanged;

        public PhotoBoothViewModel()
        {
            var config = AppConfig.Load();
            _cameraService = new CameraService();
            _s3Service = new AwsS3Service(
                config.AwsAccessKey,
                config.AwsSecretKey,
                config.AwsBucketName,
                config.AwsRegion
            );
            _qrService = new QRCodeService();
            _compositionService = new ImageCompositionService();
            _printService = new PrintService();
            _designService = new DesignService(config.DesignsFolder);

            StartCommand = new RelayCommand(_ => StartSession());
            ConfirmSelectionCommand = new RelayCommand(_ => ConfirmSelection(), _ => CanConfirmSelection());
            ConfirmDesignCommand = new RelayCommand(_ => ConfirmDesign(), _ => SelectedDesign != null);
            PrintAndGenerateQRCommand = new RelayCommand(_ => PrintAndGenerateQR());
            FinishCommand = new RelayCommand(_ => ReturnToStart());
        }

        public ICommand StartCommand { get; }
        public ICommand ConfirmSelectionCommand { get; }
        public ICommand ConfirmDesignCommand { get; }
        public ICommand PrintAndGenerateQRCommand { get; }
        public ICommand FinishCommand { get; }

        public CameraService CameraService => _cameraService;

        public ScreenType CurrentScreen
        {
            get => _currentScreen;
            set
            {
                _currentScreen = value;
                OnPropertyChanged();
                ScreenChanged?.Invoke(this, value);
            }
        }

        public int CurrentPhotoIndex
        {
            get => _currentPhotoIndex;
            set
            {
                _currentPhotoIndex = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(PhotoProgressText));
            }
        }

        public string PhotoProgressText => $"Photo {CurrentPhotoIndex + 1} of 6";

        public int Countdown
        {
            get => _countdown;
            set
            {
                _countdown = value;
                OnPropertyChanged();
            }
        }

        public ObservableCollection<string> CapturedPhotos => new(_currentSession.CapturedPhotos);
        public ObservableCollection<int> SelectedIndices => new(_currentSession.SelectedPhotoIndices);

        public string SelectedFormat
        {
            get => _selectedFormat;
            set
            {
                _selectedFormat = value;
                OnPropertyChanged();
                LoadDesignsForFormat();
            }
        }

        public ObservableCollection<Design> AvailableDesigns
        {
            get => _availableDesigns;
            set
            {
                _availableDesigns = value;
                OnPropertyChanged();
            }
        }

        public Design? SelectedDesign
        {
            get => _selectedDesign;
            set
            {
                _selectedDesign = value;
                OnPropertyChanged();
                UpdatePreview();
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public int SelectedSlotIndex
        {
            get => _selectedSlotIndex;
            set
            {
                _selectedSlotIndex = value;
                OnPropertyChanged();
            }
        }

        public string? QRCodeUrl { get; set; }
        public System.Windows.Media.Imaging.BitmapImage? QRCodeImage { get; set; }

        public PhotoSession CurrentSession => _currentSession;

        private bool _isInitialized = false;
        private Task? _initializationTask = null;
        private readonly object _initLock = new object();

        public async void Initialize()
        {
            lock (_initLock)
            {
                if (_initializationTask != null)
                    return; // Already initializing
                
                _initializationTask = InitializeAsync();
            }
            
            try
            {
                await _initializationTask;
            }
            catch
            {
                // Error already logged in InitializeAsync
            }
        }

        private async Task InitializeAsync()
        {
            try
            {
                Logger.Log("[ViewModel] Starting camera initialization...");
                await _cameraService.InitializeAsync();
                _isInitialized = true;
                Logger.Log("[ViewModel] Camera initialization completed successfully");
                LoadDesignsForFormat();
            }
            catch (Exception ex)
            {
                Logger.Log($"[ViewModel] ERROR: Camera initialization failed: {ex.Message}");
                System.Windows.MessageBox.Show(
                    $"Failed to initialize camera: {ex.Message}\n\nPlease ensure the camera is connected and try again.",
                    "Camera Initialization Error",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error);
                throw;
            }
        }

        private async Task EnsureInitializedAsync()
        {
            if (_isInitialized)
                return;

            Task? initTask;
            lock (_initLock)
            {
                if (_initializationTask == null)
                {
                    // Initialize hasn't been called yet, start it now
                    _initializationTask = InitializeAsync();
                }
                initTask = _initializationTask;
            }

            // Wait for initialization to complete (with timeout)
            var timeoutTask = Task.Delay(TimeSpan.FromSeconds(30));
            var completedTask = await Task.WhenAny(initTask, timeoutTask);
            
            if (completedTask == timeoutTask)
            {
                throw new TimeoutException("Camera initialization timed out");
            }
            
            // If initialization failed, the exception will be thrown here
            await initTask;
            
            if (!_isInitialized)
            {
                throw new InvalidOperationException("Camera initialization failed");
            }
        }

        private void LoadDesignsForFormat()
        {
            var designs = _designService.LoadDesigns(SelectedFormat);
            AvailableDesigns = new ObservableCollection<Design>(designs);

            if (SelectedDesign == null && AvailableDesigns.Count > 0)
            {
                SelectedDesign = AvailableDesigns[0];
            }

            // Trigger preview update when designs are loaded
            if (CurrentScreen == ScreenType.PhotoSelection)
            {
                UpdatePreview();
            }
        }

        private async void StartSession()
        {
            try
            {
                // Ensure camera is initialized before starting
                await EnsureInitializedAsync();
                
                _currentSession = new PhotoSession();
                CurrentPhotoIndex = 0;
                SelectedSlotIndex = -1;
                CurrentScreen = ScreenType.LivePreview;
                StartPhotoCaptureSequence();
            }
            catch (Exception ex)
            {
                Logger.Log($"[ViewModel] ERROR: Failed to start session: {ex.Message}");
                System.Windows.MessageBox.Show(
                    $"Failed to start photo session: {ex.Message}",
                    "Error",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error);
            }
        }

        private async void StartPhotoCaptureSequence()
        {
            try
            {
                await _cameraService.StartLiveViewAsync();
                StartCountdown();
            }
            catch (Exception ex)
            {
                Logger.Log($"[ViewModel] ERROR: Failed to start live view: {ex.Message}");
                System.Windows.MessageBox.Show(
                    $"Failed to start camera live view: {ex.Message}",
                    "Camera Error",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error);
            }
        }

        private void StartCountdown()
        {
            Countdown = 3;
            _countdownTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            _countdownTimer.Tick += async (s, e) =>
            {
                Countdown--;
                if (Countdown <= 0)
                {
                    _countdownTimer.Stop();
                    await CapturePhoto();
                }
            };
            _countdownTimer.Start();
        }

        private async Task CapturePhoto()
        {
            try
            {
                var sessionFolder = _currentSession.GetSessionFolder();
                Directory.CreateDirectory(sessionFolder);
                var photoPath = Path.Combine(sessionFolder, $"photo_{CurrentPhotoIndex + 1}.jpg");
                
                System.Diagnostics.Debug.WriteLine($"[ViewModel] Starting capture of photo {CurrentPhotoIndex + 1} to: {photoPath}");
                
                // Use ConfigureAwait(false) to avoid deadlocks and ensure we can continue
                string savedPath;
                try
                {
                    // Don't use ConfigureAwait(false) - we need to stay on UI thread for EDSDK event processing
                    savedPath = await _cameraService.CapturePhotoAsync(photoPath);
                    System.Diagnostics.Debug.WriteLine($"[ViewModel] Photo captured successfully: {savedPath}");
                    
                    // Verify file actually exists
                    if (!File.Exists(savedPath))
                    {
                        Logger.Log($"[ViewModel] WARNING: Photo path returned but file doesn't exist: {savedPath}");
                        // Continue anyway - we'll handle missing photos later
                    }
                }
                catch (TimeoutException ex)
                {
                    Logger.Log($"[ViewModel] TimeoutException during capture: {ex.Message}");
                    // Create a placeholder path so we can continue
                    savedPath = photoPath;
                }
                catch (Exception ex)
                {
                    Logger.Log($"[ViewModel] Exception during capture: {ex.Message}");
                    // Create a placeholder path so we can continue
                    savedPath = photoPath;
                }
                
                // Ensure we're on UI thread for property updates
                await Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    _currentSession.CapturedPhotos.Add(savedPath);
                    OnPropertyChanged(nameof(CapturedPhotos));

                    CurrentPhotoIndex++;
                    System.Diagnostics.Debug.WriteLine($"[ViewModel] Photo index incremented to: {CurrentPhotoIndex}");
                    
                    if (CurrentPhotoIndex < 6)
                    {
                        // Continue to next photo
                        System.Diagnostics.Debug.WriteLine($"[ViewModel] Starting countdown for next photo...");
                        StartCountdown();
                    }
                    else
                    {
                        // All photos captured, move to selection screen
                        System.Diagnostics.Debug.WriteLine($"[ViewModel] All photos captured, moving to selection screen");
                        _cameraService.StopLiveView();
                        CurrentScreen = ScreenType.PhotoSelection;
                    }
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ViewModel] ERROR capturing photo: {ex.GetType().Name}: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"[ViewModel] Stack trace: {ex.StackTrace}");
                
                // Show error to user on UI thread
                if (Application.Current != null)
                {
                    await Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        System.Windows.MessageBox.Show(
                            $"Error capturing photo: {ex.Message}\n\nThe application will continue to the next photo.",
                            "Photo Capture Error",
                            System.Windows.MessageBoxButton.OK,
                            System.Windows.MessageBoxImage.Warning);
                        
                        // Try to continue with next photo anyway
                        CurrentPhotoIndex++;
                        
                        if (CurrentPhotoIndex < 6)
                        {
                            StartCountdown();
                        }
                        else
                        {
                            _cameraService.StopLiveView();
                            CurrentScreen = ScreenType.PhotoSelection;
                        }
                    });
                }
                else
                {
                    // Fallback if Application.Current is null (shouldn't happen)
                    System.Diagnostics.Debug.WriteLine("[ViewModel] Application.Current is null, cannot show error dialog");
                    CurrentPhotoIndex++;
                    if (CurrentPhotoIndex < 6)
                    {
                        StartCountdown();
                    }
                }
            }
        }

        public void SelectPhoto(int photoIndex)
        {
            if (SelectedSlotIndex >= 0)
            {
                // If a slot is selected for replacement
                if (SelectedSlotIndex < _currentSession.SelectedPhotoIndices.Count)
                {
                    // Replace existing slot
                    _currentSession.SelectedPhotoIndices[SelectedSlotIndex] = photoIndex;
                }
                else
                {
                    // Slot index is out of range, add to fill up to that index
                    while (_currentSession.SelectedPhotoIndices.Count <= SelectedSlotIndex)
                    {
                        _currentSession.SelectedPhotoIndices.Add(-1); // Add placeholder
                    }
                    _currentSession.SelectedPhotoIndices[SelectedSlotIndex] = photoIndex;
                }
                SelectedSlotIndex = -1; // Clear selection
            }
            else if (_currentSession.SelectedPhotoIndices.Count < 4)
            {
                // Add to next empty slot
                _currentSession.SelectedPhotoIndices.Add(photoIndex);
            }
            OnPropertyChanged(nameof(SelectedIndices));
            CommandManager.InvalidateRequerySuggested();
            UpdatePreview();
        }

        public void SelectSlotForReplacement(int slotIndex)
        {
            if (SelectedSlotIndex == slotIndex)
            {
                // If clicking the same slot, clear it
                if (slotIndex < _currentSession.SelectedPhotoIndices.Count)
                {
                    _currentSession.SelectedPhotoIndices.RemoveAt(slotIndex);
                    OnPropertyChanged(nameof(SelectedIndices));
                    CommandManager.InvalidateRequerySuggested();
                    UpdatePreview();
                }
                SelectedSlotIndex = -1;
            }
            else
            {
                SelectedSlotIndex = slotIndex;
            }
        }

        private void UpdatePreview()
        {
            // Generate preview if we have a default design
            var previewDesign = SelectedDesign ?? _availableDesigns.FirstOrDefault();
            if (previewDesign != null)
            {
                try
                {
                    var previewPath = _compositionService.CreatePreviewImage(_currentSession, previewDesign);
                    if (!string.IsNullOrEmpty(previewPath))
                    {
                        OnPropertyChanged(nameof(PreviewImagePath));
                    }
                }
                catch
                {
                    // Preview generation failed, continue anyway
                }
            }
        }

        public string? PreviewImagePath
        {
            get
            {
                var previewPath = Path.Combine(_currentSession.GetSessionFolder(), "preview.jpg");
                return File.Exists(previewPath) ? previewPath : null;
            }
        }

        private bool CanConfirmSelection()
        {
            return _currentSession.SelectedPhotoIndices.Count == 4;
        }

        private void ConfirmSelection()
        {
            // Generate initial preview before going to design selection
            var previewDesign = SelectedDesign ?? _availableDesigns.FirstOrDefault();
            if (previewDesign != null)
            {
                try
                {
                    var previewPath = _compositionService.CreatePreviewImage(_currentSession, previewDesign);
                    if (!string.IsNullOrEmpty(previewPath))
                    {
                        OnPropertyChanged(nameof(PreviewImagePath));
                    }
                }
                catch
                {
                    // Continue even if preview fails
                }
            }
            CurrentScreen = ScreenType.DesignSelection;
        }

        private async void ConfirmDesign()
        {
            if (SelectedDesign == null) return;
            
            _currentSession.SelectedDesign = SelectedDesign;
            
            // Generate preview image
            try
            {
                var previewPath = _compositionService.ComposeFinalImage(_currentSession, SelectedDesign);
                _currentSession.FinalComposedImagePath = previewPath;
                OnPropertyChanged(nameof(CurrentSession));
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Error generating preview: {ex.Message}", "Error", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
                return;
            }
            
            CurrentScreen = ScreenType.FinalPreview;
        }

        private async void PrintAndGenerateQR()
        {
            if (_currentSession.SelectedDesign == null) return;

            try
            {
                // Compose final image (or reuse if already composed)
                string finalImagePath;
                if (string.IsNullOrEmpty(_currentSession.FinalComposedImagePath) || !File.Exists(_currentSession.FinalComposedImagePath))
                {
                    finalImagePath = _compositionService.ComposeFinalImage(_currentSession, _currentSession.SelectedDesign);
                    _currentSession.FinalComposedImagePath = finalImagePath;
                }
                else
                {
                    finalImagePath = _currentSession.FinalComposedImagePath;
                }

                // Print
                _printService.PrintImage(finalImagePath, "DNP QW410", _currentSession.SelectedDesign.Format);

                // Upload and get pre-signed URL
                var preSignedUrl = await _s3Service.UploadImageAndGetPreSignedUrlAsync(
                    finalImagePath,
                    _currentSession.SessionId
                );

                _currentSession.PreSignedUrl = preSignedUrl;
                QRCodeUrl = preSignedUrl;

                // Generate QR code
                QRCodeImage = _qrService.GenerateQRCode(preSignedUrl, 25);

                CurrentScreen = ScreenType.QRCode;
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Error: {ex.Message}", "Error", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }

        private void ReturnToStart()
        {
            CurrentScreen = ScreenType.Start;
        }

        public void Cleanup()
        {
            // Stop countdown timer if running
            _countdownTimer?.Stop();
            _countdownTimer = null;

            // Stop camera live view if active
            _cameraService?.StopLiveView();

            // Dispose camera service
            _cameraService?.Dispose();
        }
    }
}

