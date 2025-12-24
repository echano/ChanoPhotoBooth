using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using EDSDKLib;

namespace ChanoPhotoBooth.Services
{
    /// <summary>
    /// Camera service for Canon EOS Rebel T7 DSLR integration
    /// Uses Canon EOS Digital SDK (EDSDK)
    /// </summary>
    public class CameraService : IDisposable
    {
        private bool _isInitialized = false;
        private bool _isLiveViewActive = false;
        private bool _disposed = false;
        private DispatcherTimer? _liveViewTimer;
        
        // Canon SDK references
        private IntPtr _camera = IntPtr.Zero;
        private IntPtr _cameraList = IntPtr.Zero;
        private GCHandle _handle;
        
        // Event handlers
        private EDSDK.EdsObjectEventHandler? _objectEventHandler;
        private EDSDK.EdsPropertyEventHandler? _propertyEventHandler;
        private EDSDK.EdsStateEventHandler? _stateEventHandler;
        
        // Keep delegates alive to prevent garbage collection (critical for callbacks)
        private void KeepDelegatesAlive()
        {
            GC.KeepAlive(_objectEventHandler);
            GC.KeepAlive(_propertyEventHandler);
            GC.KeepAlive(_stateEventHandler);
        }

        private async Task<uint> SendCameraCommandWithRetryAsync(Func<uint> command, string description, int maxAttempts = 3, int delayMs = 200)
        {
            uint err = EDSDK.EDS_ERR_DEVICE_BUSY;

            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                err = command();

                if (err == EDSDK.EDS_ERR_OK)
                {
                    return err;
                }

                if (err != EDSDK.EDS_ERR_DEVICE_BUSY)
                {
                    Logger.Log($"[Capture] {description} command failed (attempt {attempt}/{maxAttempts}): {err}");
                    return err;
                }

                if (attempt < maxAttempts)
                {
                    Logger.Log($"[Capture] {description} command busy (err: {err}) - retrying after {delayMs}ms (attempt {attempt}/{maxAttempts})...");
                    await Task.Delay(delayMs);
                }
                else
                {
                    Logger.Log($"[Capture] {description} command still busy after {maxAttempts} attempts (err: {err})");
                }
            }

            return err;
        }

        // Photo download synchronization
        private readonly SemaphoreSlim _downloadSemaphore = new SemaphoreSlim(0, 1);
        private IntPtr _pendingDownloadItem = IntPtr.Zero;
        private string? _pendingDownloadPath;

        public event EventHandler<BitmapImage>? LiveViewFrameReceived;

        /// <summary>
        /// Initialize connection to Canon camera
        /// </summary>
        public async Task<bool> InitializeAsync()
        {
            return await Task.Run(() =>
            {
                try
                {
                    // Initialize SDK
                    uint err = EDSDK.EdsInitializeSDK();
                    if (err != EDSDK.EDS_ERR_OK)
                    {
                        System.Diagnostics.Debug.WriteLine($"Failed to initialize EDSDK: {err}");
                        return false;
                    }

                    // Get camera list
                    err = EDSDK.EdsGetCameraList(out _cameraList);
                    if (err != EDSDK.EDS_ERR_OK)
                    {
                        System.Diagnostics.Debug.WriteLine($"Failed to get camera list: {err}");
                        EDSDK.EdsTerminateSDK();
                        return false;
                    }

                    // Get number of cameras
                    int count = 0;
                    err = EDSDK.EdsGetChildCount(_cameraList, out count);
                    if (err != EDSDK.EDS_ERR_OK || count == 0)
                    {
                        System.Diagnostics.Debug.WriteLine($"No cameras found: {err}");
                        EDSDK.EdsRelease(_cameraList);
                        EDSDK.EdsTerminateSDK();
                        return false;
                    }

                    // Get first camera
                    err = EDSDK.EdsGetChildAtIndex(_cameraList, 0, out _camera);
                    if (err != EDSDK.EDS_ERR_OK)
                    {
                        System.Diagnostics.Debug.WriteLine($"Failed to get camera: {err}");
                        EDSDK.EdsRelease(_cameraList);
                        EDSDK.EdsTerminateSDK();
                        return false;
                    }

                    // Set up event handlers
                    _handle = GCHandle.Alloc(this);
                    IntPtr context = GCHandle.ToIntPtr(_handle);
                    
                    _objectEventHandler = new EDSDK.EdsObjectEventHandler(HandleObjectEvent);
                    _propertyEventHandler = new EDSDK.EdsPropertyEventHandler(HandlePropertyEvent);
                    _stateEventHandler = new EDSDK.EdsStateEventHandler(HandleStateEvent);

                    Logger.Log("[Init] Registering object event handler...");
                    err = EDSDK.EdsSetObjectEventHandler(_camera, EDSDK.ObjectEvent_All, _objectEventHandler, context);
                    if (err != EDSDK.EDS_ERR_OK)
                    {
                        Logger.Log($"[Init] ERROR: Failed to set object event handler: {err}");
                        System.Diagnostics.Debug.WriteLine($"Failed to set object event handler: {err}");
                    }
                    else
                    {
                        Logger.Log("[Init] Object event handler registered successfully");
                    }

                    err = EDSDK.EdsSetPropertyEventHandler(_camera, EDSDK.PropertyEvent_All, _propertyEventHandler, context);
                    if (err != EDSDK.EDS_ERR_OK)
                    {
                        System.Diagnostics.Debug.WriteLine($"Failed to set property event handler: {err}");
                    }

                    err = EDSDK.EdsSetCameraStateEventHandler(_camera, EDSDK.StateEvent_All, _stateEventHandler, context);
                    if (err != EDSDK.EDS_ERR_OK)
                    {
                        System.Diagnostics.Debug.WriteLine($"Failed to set state event handler: {err}");
                    }

                    // Open session
                    err = EDSDK.EdsOpenSession(_camera);
                    if (err != EDSDK.EDS_ERR_OK)
                    {
                        System.Diagnostics.Debug.WriteLine($"Failed to open session: {err}");
                        CleanupResources();
                        return false;
                    }

                    // Enable private properties (for live view support)
                    EnablePrivateProperties();

                    // Check if camera supports fixed movie mode
                    uint fixedMovie = 0;
                    EDSDK.EdsGetPropertyData(_camera, EDSDK.PropID_FixedMovie, 0, out fixedMovie);

                    // Clear any pending download items from previous sessions before setting SaveTo
                    Logger.Log("[Init] Clearing any pending download items from previous session...");
                    lock (this)
                    {
                        if (_pendingDownloadItem != IntPtr.Zero)
                        {
                            try
                            {
                                Logger.Log($"[Init] Releasing pending download item: {_pendingDownloadItem}");
                                EDSDK.EdsRelease(_pendingDownloadItem);
                            }
                            catch (Exception ex)
                            {
                                Logger.Log($"[Init] Error releasing pending item: {ex.Message}");
                            }
                            _pendingDownloadItem = IntPtr.Zero;
                        }
                    }
                    // Reset semaphore to clear any old permits
                    while (_downloadSemaphore.CurrentCount > 0)
                    {
                        _downloadSemaphore.Wait(0);
                    }

                    // Set save target to host (computer) - CRITICAL for download events
                    if (fixedMovie == 0)
                    {
                        // Prefer saving to both camera card and host. This preserves a copy on the card
                        // (for manual recovery) while still enabling host-side download events.
                        uint saveTo = (uint)EDSDK.EdsSaveTo.Both;
                        Logger.Log($"[Init] Setting SaveTo to Both (value: {saveTo})...");
                        err = EDSDK.EdsSetPropertyData(_camera, EDSDK.PropID_SaveTo, 0, sizeof(uint), saveTo);
                        if (err != EDSDK.EDS_ERR_OK)
                        {
                            Logger.Log($"[Init] WARNING: Failed to set SaveTo to Host: {err}");
                        }
                        else
                        {
                            Logger.Log("[Init] SaveTo set to Host successfully");
                            
                            // Give camera time to process the setting change
                            System.Threading.Thread.Sleep(100);
                            
                            // Verify it was set correctly
                            uint verifySaveTo = 0;
                            uint verifyErr = EDSDK.EdsGetPropertyData(_camera, EDSDK.PropID_SaveTo, 0, out verifySaveTo);
                            if (verifyErr == EDSDK.EDS_ERR_OK)
                            {
                            Logger.Log($"[Init] Verified SaveTo value: {verifySaveTo} (expected {saveTo})");
                            if (verifySaveTo != saveTo)
                            {
                                Logger.Log($"[Init] WARNING: SaveTo value mismatch! Retrying...");
                                err = EDSDK.EdsSetPropertyData(_camera, EDSDK.PropID_SaveTo, 0, sizeof(uint), saveTo);
                                if (err == EDSDK.EDS_ERR_OK)
                                {
                                        Logger.Log("[Init] SaveTo set again successfully");
                                    }
                                }
                            }
                        }
                        
                        // Set Capacity - CRITICAL for SaveTo=Host to work properly
                        // Canon SDK quirk: cameras refuse to send files unless capacity is set
                        // bytesPerSector MUST be 512 (not 0x1000) as per Canon requirements
                        EDSDK.EdsCapacity capacity;
                        capacity.NumberOfFreeClusters = 0x7FFFFFFF; // Large value = unlimited
                        capacity.BytesPerSector = 512; // MUST be 512, not 4096
                        capacity.Reset = 1; // Reset flag
                        uint capErr = EDSDK.EdsSetCapacity(_camera, capacity);
                        if (capErr == EDSDK.EDS_ERR_OK)
                        {
                            Logger.Log("[Init] Capacity set successfully (NumberOfFreeClusters: 0x7FFFFFFF, BytesPerSector: 512, Reset: 1)");
                        }
                        else
                        {
                            Logger.Log($"[Init] WARNING: Failed to set Capacity: {capErr}");
                        }
                    }
                    else
                    {
                        uint saveTo = (uint)EDSDK.EdsSaveTo.Camera;
                        EDSDK.EdsSetPropertyData(_camera, EDSDK.PropID_SaveTo, 0, sizeof(uint), saveTo);
                    }

            _isInitialized = true;
            return true;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Exception during camera initialization: {ex.Message}");
                    CleanupResources();
                    return false;
                }
            });
        }

        private void EnablePrivateProperties()
        {
            // Enable private properties needed for live view (based on sample code)
            EDSDK.EdsSetPropertyData(_camera, 0x01000000, 0x14840DF1, sizeof(uint), EDSDK.PropID_TempStatus);
            EDSDK.EdsSetPropertyData(_camera, 0x01000000, 0x05B3740D, sizeof(uint), EDSDK.PropID_Evf_RollingPitching);
            EDSDK.EdsSetPropertyData(_camera, 0x01000000, 0x17AF25B1, sizeof(uint), EDSDK.PropID_FixedMovie);
            EDSDK.EdsSetPropertyData(_camera, 0x01000000, 0x2A0C1274, sizeof(uint), EDSDK.PropID_MovieParam);
            EDSDK.EdsSetPropertyData(_camera, 0x01000000, 0x3FB1718B, sizeof(uint), EDSDK.PropID_Aspect);
            EDSDK.EdsSetPropertyData(_camera, 0x01000000, 0x653048A9, sizeof(uint), EDSDK.PropID_Evf_ClickWBCoeffs);
            EDSDK.EdsSetPropertyData(_camera, 0x01000000, 0x4D2879F3, sizeof(uint), EDSDK.PropID_Evf_VisibleRect);
            EDSDK.EdsSetPropertyData(_camera, 0x01000000, 0x20DD3609, sizeof(uint), EDSDK.PropID_ManualWhiteBalanceData);
        }

        private uint HandleObjectEvent(uint inEvent, IntPtr inRef, IntPtr inContext)
        {
            try
            {
                GCHandle handle = GCHandle.FromIntPtr(inContext);
                CameraService service = (CameraService)handle.Target;

                // Log ALL object events to see what's happening
                Logger.Log($"[Event] HandleObjectEvent called with event: 0x{inEvent:X8}, inRef: {inRef}");
                
                switch (inEvent)
                {
                    case EDSDK.ObjectEvent_DirItemCreated:
                        // Camera created a new directory item (photo was captured)
                        // Try to handle this as well, but usually RequestTransfer is used
                        Logger.Log($"[Event] ObjectEvent_DirItemCreated received (using RequestTransfer handler), inRef: {inRef}");
                        // Fall through to RequestTransfer handler
                        goto case EDSDK.ObjectEvent_DirItemRequestTransfer;
                    
                    case EDSDK.ObjectEvent_DirItemRequestTransfer:
                        // Camera wants to transfer a file (photo was captured)
                        // Store the reference - do NOT release it here, we'll release it after download
                        Logger.Log($"[Event] ObjectEvent_DirItemRequestTransfer received, inRef: {inRef}");
                        lock (service)
                        {
                            // If there's already a pending item, release it first (shouldn't happen, but be safe)
                            if (service._pendingDownloadItem != IntPtr.Zero && service._pendingDownloadItem != inRef)
                            {
                                Logger.Log($"[Event] Warning: Releasing old pending item: {service._pendingDownloadItem}");
                                try
                                {
                                    EDSDK.EdsRelease(service._pendingDownloadItem);
                                }
                                catch (Exception ex)
                                {
                                    Logger.Log($"[Event] Error releasing old item: {ex.Message}");
                                }
                            }
                            // CRITICAL: Retain the reference to prevent it from being released
                            // The event handler callback receives a reference that must be retained
                            // if we want to use it later (as per EDSDK documentation)
                            EDSDK.EdsRetain(inRef);
                            service._pendingDownloadItem = inRef;
                            Logger.Log($"[Event] Stored and retained pending download item: {inRef}");
                        }
                        // Release semaphore to signal that download is ready
                        try
                        {
                            int currentCount = service._downloadSemaphore.CurrentCount;
                            Logger.Log($"[Event] Semaphore current count: {currentCount}");
                            
                            if (currentCount == 0)
                            {
                                service._downloadSemaphore.Release();
                                Logger.Log("[Event] Semaphore released successfully");
                            }
                            else
                            {
                                Logger.Log($"[Event] Warning: Semaphore already has {currentCount} permit(s), consuming and releasing");
                                // Consume existing permits first
                                while (service._downloadSemaphore.CurrentCount > 0)
                                {
                                    service._downloadSemaphore.Wait(0);
                                }
                                service._downloadSemaphore.Release();
                            }
                        }
                        catch (SemaphoreFullException ex)
                        {
                            Logger.Log($"[Event] SemaphoreFullException: {ex.Message}");
                            // This shouldn't happen with max count 1, but handle it
                            try
                            {
                                if (service._downloadSemaphore.Wait(0))
                                {
                                    service._downloadSemaphore.Release();
                                }
                            }
                            catch (Exception ex2)
                            {
                                Logger.Log($"[Event] Error handling SemaphoreFullException: {ex2.Message}");
                            }
                        }
                        catch (Exception ex)
                        {
                            Logger.Log($"[Event] Error releasing semaphore: {ex.Message}");
                        }
                        break;

                    default:
                        // Log other events for debugging
                        Logger.Log($"[Event] Unhandled object event: 0x{inEvent:X8} (DirItemCreated=0x{EDSDK.ObjectEvent_DirItemCreated:X8}, RequestTransfer=0x{EDSDK.ObjectEvent_DirItemRequestTransfer:X8})");
                        // Release objects we don't need
                        if (inRef != IntPtr.Zero && inRef != service._pendingDownloadItem)
                        {
                            EDSDK.EdsRelease(inRef);
                        }
                        break;
                }
            }
            catch (Exception ex)
            {
                Logger.Log($"Error in HandleObjectEvent: {ex.Message}");
            }
            
            return EDSDK.EDS_ERR_OK;
        }

        private uint HandlePropertyEvent(uint inEvent, uint inPropertyID, uint inParam, IntPtr inContext)
        {
            // Handle property changes if needed
            return EDSDK.EDS_ERR_OK;
        }

        private uint HandleStateEvent(uint inEvent, uint inParameter, IntPtr inContext)
        {
            // Handle state changes (e.g., camera shutdown)
            return EDSDK.EDS_ERR_OK;
        }

        /// <summary>
        /// Start live view feed from camera
        /// </summary>
        public async Task StartLiveViewAsync()
        {
            if (!_isInitialized || _camera == IntPtr.Zero)
                throw new InvalidOperationException("Camera not initialized");

            await Task.Run(() =>
            {
                try
                {
                    // Get current EVF mode
                    uint evfMode = 0;
                    EDSDK.EdsGetPropertyData(_camera, EDSDK.PropID_Evf_Mode, 0, out evfMode);

                    // Enable live view mode if needed
                    if (evfMode == 0)
                    {
                        evfMode = 1;
                        uint err = EDSDK.EdsSetPropertyData(_camera, EDSDK.PropID_Evf_Mode, 0, sizeof(uint), evfMode);
                        if (err != EDSDK.EDS_ERR_OK)
                        {
                            throw new InvalidOperationException($"Failed to enable live view mode: {err}");
                        }
                    }

                    // Get current output device and set PC as output
                    uint device = 0;
                    EDSDK.EdsGetPropertyData(_camera, EDSDK.PropID_Evf_OutputDevice, 0, out device);
                    device |= EDSDK.EvfOutputDevice_PC;

                    uint err2 = EDSDK.EdsSetPropertyData(_camera, EDSDK.PropID_Evf_OutputDevice, 0, sizeof(uint), device);
                    if (err2 != EDSDK.EDS_ERR_OK)
                    {
                        throw new InvalidOperationException($"Failed to set output device: {err2}");
                    }
            
            _isLiveViewActive = true;
                    
                    // Start live view timer on UI thread
                    Application.Current?.Dispatcher.Invoke(() =>
                    {
                        StartLiveViewTimer();
                    });
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Error starting live view: {ex.Message}");
                    throw;
                }
            });
        }

        private void StartLiveViewTimer()
        {
            _liveViewTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(33) // ~30 FPS
            };
            _liveViewTimer.Tick += (s, e) =>
            {
                if (_isLiveViewActive && _camera != IntPtr.Zero)
                {
                    DownloadLiveViewFrame();
                }
            };
            _liveViewTimer.Start();
        }

        private void DownloadLiveViewFrame()
        {
            try
            {
                IntPtr stream = IntPtr.Zero;
                IntPtr evfImage = IntPtr.Zero;
                UInt64 bufferSize = 2 * 1024 * 1024;

                // Create memory stream
                uint err = EDSDK.EdsCreateMemoryStream(bufferSize, out stream);
                if (err != EDSDK.EDS_ERR_OK) return;

                // Create EVF image reference
                err = EDSDK.EdsCreateEvfImageRef(stream, out evfImage);
                if (err != EDSDK.EDS_ERR_OK)
                {
                    EDSDK.EdsRelease(stream);
                    return;
                }

                // Download live view image
                err = EDSDK.EdsDownloadEvfImage(_camera, evfImage);
                if (err == EDSDK.EDS_ERR_OK)
                {
                    // Get stream pointer and length
                    UInt64 length = 0;
                    IntPtr pointer = IntPtr.Zero;
                    EDSDK.EdsGetPointer(stream, out pointer);
                    EDSDK.EdsGetLength(stream, out length);

                    if (pointer != IntPtr.Zero && length > 0)
                    {
                        // Convert to byte array and create BitmapImage
                        byte[] imageData = new byte[length];
                        Marshal.Copy(pointer, imageData, 0, (int)length);

                        Application.Current?.Dispatcher.Invoke(() =>
                        {
                            try
                            {
                                var bitmapImage = new BitmapImage();
                                bitmapImage.BeginInit();
                                bitmapImage.StreamSource = new MemoryStream(imageData);
                                bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
                                bitmapImage.EndInit();
                                bitmapImage.Freeze();
                                
                                LiveViewFrameReceived?.Invoke(this, bitmapImage);
                            }
                            catch (Exception ex)
                            {
                                System.Diagnostics.Debug.WriteLine($"Error creating BitmapImage: {ex.Message}");
                            }
                        });
                    }
                }

                // Cleanup
                if (evfImage != IntPtr.Zero)
                {
                    EDSDK.EdsRelease(evfImage);
                }
                if (stream != IntPtr.Zero)
                {
                    EDSDK.EdsRelease(stream);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error downloading live view frame: {ex.Message}");
            }
        }

        /// <summary>
        /// Stop live view feed
        /// </summary>
        public void StopLiveView()
        {
            if (_liveViewTimer != null)
            {
                _liveViewTimer.Stop();
                _liveViewTimer = null;
            }
            
            _isLiveViewActive = false;

            if (_camera != IntPtr.Zero)
            {
                try
                {
                    // Disable live view
                    uint evfMode = 0;
                    EDSDK.EdsSetPropertyData(_camera, EDSDK.PropID_Evf_Mode, 0, sizeof(uint), evfMode);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Error stopping live view: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Capture a photo from the camera
        /// CRITICAL: Camera SDK calls must execute on the UI thread for events to fire properly
        /// EDSDK events are dispatched via the Windows message loop which only processes on the UI thread
        /// </summary>
        public async Task<string> CapturePhotoAsync(string savePath)
        {
            if (!_isInitialized || _camera == IntPtr.Zero)
                throw new InvalidOperationException("Camera not initialized");

            // IMPORTANT: Run camera SDK operations on UI thread to allow event processing
            // EDSDK events are dispatched via Windows message loop which only works on UI thread
            IntPtr downloadItem = IntPtr.Zero;
            
            try
            {
                // Ensure directory exists
            Directory.CreateDirectory(Path.GetDirectoryName(savePath)!);
            
                // Clear any pending download items and reset semaphore
                lock (this)
                {
                    // Clean up any leftover download item
                    if (_pendingDownloadItem != IntPtr.Zero)
                    {
                        try
                        {
                            Logger.Log($"[Capture] Cleaning up leftover download item: {_pendingDownloadItem}");
                            EDSDK.EdsRelease(_pendingDownloadItem);
                        }
                        catch (Exception ex)
                        {
                            Logger.Log($"[Capture] Error releasing leftover item: {ex.Message}");
                        }
                        _pendingDownloadItem = IntPtr.Zero;
                    }
                    _pendingDownloadPath = savePath;
                }

                // Reset semaphore by consuming any existing permits (non-blocking)
                int permitsCleared = 0;
                while (_downloadSemaphore.CurrentCount > 0)
                {
                    _downloadSemaphore.Wait(0); // Non-blocking wait to consume permit
                    permitsCleared++;
                }
                if (permitsCleared > 0)
                {
                    Logger.Log($"[Capture] Cleared {permitsCleared} existing semaphore permit(s)");
                }

                // Verify SaveTo is still set to Both before capturing
                uint currentSaveTo = 0;
                uint getErr = EDSDK.EdsGetPropertyData(_camera, EDSDK.PropID_SaveTo, 0, out currentSaveTo);
                if (getErr == EDSDK.EDS_ERR_OK)
                {
                    Logger.Log($"[Capture] Current SaveTo value: {currentSaveTo} (expected 3 for Both)");
                    if (currentSaveTo != (uint)EDSDK.EdsSaveTo.Both)
                    {
                        Logger.Log("[Capture] WARNING: SaveTo is not set to Both! Setting it now...");
                        uint setErr = EDSDK.EdsSetPropertyData(_camera, EDSDK.PropID_SaveTo, 0, sizeof(uint), (uint)EDSDK.EdsSaveTo.Both);
                        if (setErr == EDSDK.EDS_ERR_OK)
                        {
                            Logger.Log("[Capture] SaveTo reset to Both successfully");
                            
                            // Re-set Capacity after changing SaveTo (as per Stack Overflow reference)
                            EDSDK.EdsCapacity capacity;
                            capacity.NumberOfFreeClusters = 0x7FFFFFFF;
                            capacity.BytesPerSector = 512; // MUST be 512 (Canon SDK requirement)
                            capacity.Reset = 1;
                            EDSDK.EdsSetCapacity(_camera, capacity);
                        }
                        else
                        {
                            Logger.Log($"[Capture] ERROR: Failed to reset SaveTo to Host: {setErr}");
                        }
                    }
                }
                else
                {
                    Logger.Log($"[Capture] WARNING: Could not read SaveTo property: {getErr}");
                }

                // Enable flash ON for all photo shots (value 1 = On, 0 = Auto, 2 = Slow Synchro, 3 = Off)
                // Use PropID_DC_Strobe (same as PropID_FlashMode in some cameras)
                uint flashMode = 1; // Flash ON
                uint flashErr = EDSDK.EdsSetPropertyData(_camera, EDSDK.PropID_DC_Strobe, 0, sizeof(uint), flashMode);
                if (flashErr == EDSDK.EDS_ERR_OK)
                {
                    Logger.Log($"[Capture] Flash mode set to ON (value: {flashMode})");
                }
                else
                {
                    Logger.Log($"[Capture] WARNING: Failed to set flash mode: {flashErr} (may not be supported)");
                    // Try alternative property ID
                    flashErr = EDSDK.EdsSetPropertyData(_camera, EDSDK.PropID_FlashMode, 0, sizeof(uint), flashMode);
                    if (flashErr == EDSDK.EDS_ERR_OK)
                    {
                        Logger.Log($"[Capture] Flash mode set to ON using PropID_FlashMode");
                    }
                }

                // Trigger capture. Prefer the TakePicture command (sends the correct
                // download events for SaveTo=Host) and fall back to shutter button
                // presses if the camera rejects it. Retry on DEVICE_BUSY to avoid
                // spuriously treating busy as success.
                Logger.Log("[Capture] Sending TakePicture command...");
                uint err = await SendCameraCommandWithRetryAsync(
                    () => EDSDK.EdsSendCommand(_camera, EDSDK.CameraCommand_TakePicture, 0),
                    "TakePicture");

                if (err != EDSDK.EDS_ERR_OK)
                {
                    Logger.Log($"[Capture] TakePicture command failed or stayed busy ({err}). Falling back to shutter press/release...");

                    Logger.Log("[Capture] Pressing shutter button...");
                    err = await SendCameraCommandWithRetryAsync(
                        () => EDSDK.EdsSendCommand(_camera, EDSDK.CameraCommand_PressShutterButton, (int)EDSDK.EdsShutterButton.CameraCommand_ShutterButton_Completely),
                        "PressShutterButton_Completely");
                    if (err != EDSDK.EDS_ERR_OK && err != EDSDK.EDS_ERR_DEVICE_BUSY)
                    {
                        Logger.Log($"[Capture] ERROR: Failed to press shutter: {err}");
                        throw new InvalidOperationException($"Failed to press shutter: {err}");
                    }
                    Logger.Log($"[Capture] Shutter pressed (err: {err})");

                    Logger.Log("[Capture] Releasing shutter button...");
                    err = await SendCameraCommandWithRetryAsync(
                        () => EDSDK.EdsSendCommand(_camera, EDSDK.CameraCommand_PressShutterButton, (int)EDSDK.EdsShutterButton.CameraCommand_ShutterButton_OFF),
                        "PressShutterButton_OFF");
                    if (err != EDSDK.EDS_ERR_OK && err != EDSDK.EDS_ERR_DEVICE_BUSY)
                    {
                        Logger.Log($"[Capture] ERROR: Failed to release shutter: {err}");
                        throw new InvalidOperationException($"Failed to release shutter: {err}");
                    }
                    Logger.Log($"[Capture] Shutter released (err: {err})");
                }
                else
                {
                    Logger.Log($"[Capture] TakePicture command accepted (err: {err})");
                }

                // Keep delegates alive (prevent GC)
                KeepDelegatesAlive();
                
                // Give camera time to process the capture before waiting for event
                // The camera needs time to create the directory item and send the event
                // Use Task.Delay instead of Thread.Sleep to allow message loop processing on UI thread
                await Task.Delay(300);
                Logger.Log("[Capture] Waited 300ms after capture, now waiting for download event...");
                
                // Keep delegates alive again before waiting
                KeepDelegatesAlive();

                // Wait briefly for the download event; keep timeout short so the
                // flow returns to the next countdown quickly even if the event
                // never arrives.
                Logger.Log("[Capture] Waiting for download event (timeout: 2 seconds)...");
                Logger.Log($"[Capture] Semaphore state before wait - Count: {_downloadSemaphore.CurrentCount}, PendingItem: {_pendingDownloadItem}");
                
                // CRITICAL: Use async wait that allows Windows message loop to process events
                // The sample code relies on Application.Run() message loop - we need to allow our Dispatcher to process messages
                // EdsGetEvent() is for console apps - in GUI apps, events should fire via message loop
                bool downloadStarted = false;
                try
                {
                    // Use WaitAsync with timeout - this allows the UI thread to continue processing messages
                    downloadStarted = await _downloadSemaphore.WaitAsync(TimeSpan.FromSeconds(2));
                    Logger.Log($"[Capture] Semaphore wait completed. Result: {downloadStarted}");
                }
                catch (Exception semEx)
                {
                    Logger.Log($"[Capture] Exception during semaphore wait: {semEx.Message}");
                }
                
                lock (this)
                {
                    downloadItem = _pendingDownloadItem;
                    Logger.Log($"[Capture] Pending download item after wait: {downloadItem != IntPtr.Zero} (ptr: {downloadItem})");
                    _pendingDownloadItem = IntPtr.Zero; // Clear it now
                }
                
                if (!downloadStarted || downloadItem == IntPtr.Zero)
                {
                    Logger.Log($"[Capture] Event timeout - trying fallback: enumerating camera directory for newest file...");
                    
                    // Fallback: Try to find the newest file on the camera
                    downloadItem = FindNewestCameraFile();
                    
                    if (downloadItem != IntPtr.Zero)
                    {
                        Logger.Log($"[Capture] Found newest file on camera via enumeration: {downloadItem}");
                    }
                    else
                    {
                        // No download item available - photo was taken but event didn't fire
                        // Create a dummy/placeholder file so the flow can continue
                        Logger.Log($"[Capture] WARNING: Photo was captured but download event never fired. Creating placeholder.");
                        
                        // Create an empty placeholder file so the app doesn't crash
                        // The photo was physically taken, we just can't download it
                        try
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(savePath)!);
                            // Create a small placeholder file
                            File.WriteAllText(savePath + ".placeholder", "Photo captured but download event not received");
                            Logger.Log($"[Capture] Created placeholder file: {savePath}.placeholder");
                        }
                        catch (Exception createEx)
                        {
                            Logger.Log($"[Capture] ERROR creating placeholder: {createEx.Message}");
                        }
                        
                        // Return the savePath anyway - the calling code should handle missing files gracefully
                        Logger.Log($"[Capture] Returning savePath despite timeout (file may not exist): {savePath}");
                        return savePath;
                    }
                }
                
                Logger.Log("[Capture] Download item obtained, proceeding with download...");

                // Download the photo
                Logger.Log("[Capture] Starting download process...");
                DownloadPhoto(downloadItem, savePath);
                Logger.Log($"[Capture] Download completed successfully: {savePath}");

                // Verify file exists
                if (!File.Exists(savePath))
                {
                    throw new FileNotFoundException($"Downloaded file does not exist: {savePath}");
                }

                return savePath;
            }
            catch (TimeoutException ex)
            {
                Logger.Log($"[Capture] TIMEOUT Exception: {ex.Message}");
                Logger.Log($"[Capture] Stack trace: {ex.StackTrace}");
                // Clean up if download item exists
                if (downloadItem != IntPtr.Zero)
                {
                    try
                    {
                        EDSDK.EdsRelease(downloadItem);
                    }
                    catch (Exception releaseEx)
                    {
                        System.Diagnostics.Debug.WriteLine($"[Capture] Error releasing download item: {releaseEx.Message}");
                    }
                }
                throw;
            }
            catch (Exception ex)
            {
                Logger.Log($"[Capture] ERROR capturing photo: {ex.GetType().Name}: {ex.Message}");
                Logger.Log($"[Capture] Stack trace: {ex.StackTrace}");
                
                // Clean up if download item exists
                if (downloadItem != IntPtr.Zero)
                {
                    try
                    {
                        EDSDK.EdsRelease(downloadItem);
                    }
                    catch (Exception releaseEx)
                    {
                        System.Diagnostics.Debug.WriteLine($"[Capture] Error releasing download item: {releaseEx.Message}");
                    }
                }
                
                throw;
            }
        }

        private void DownloadPhoto(IntPtr directoryItem, string savePath)
        {
            IntPtr stream = IntPtr.Zero;
            
            try
            {
                Logger.Log($"[Download] Starting download to: {savePath}");
                
                // Get directory item info (contains filename from camera)
                EDSDK.EdsDirectoryItemInfo dirItemInfo;
                uint err = EDSDK.EdsGetDirectoryItemInfo(directoryItem, out dirItemInfo);
                if (err != EDSDK.EDS_ERR_OK)
                {
                    Logger.Log($"[Download] ERROR: Failed to get directory item info: {err}");
                    throw new InvalidOperationException($"Failed to get directory item info: {err}");
                }

                Logger.Log($"[Download] Camera file info - Name: {dirItemInfo.szFileName}, Size: {dirItemInfo.Size}, IsFolder: {dirItemInfo.isFolder}");

                // Ensure the directory exists
                string directory = Path.GetDirectoryName(savePath)!;
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                    Logger.Log($"[Download] Created directory: {directory}");
                }

                // Create file stream with our desired path
                // Note: We use our savePath, not dirItemInfo.szFileName, because we want to control the save location
                err = EDSDK.EdsCreateFileStream(savePath, EDSDK.EdsFileCreateDisposition.CreateAlways, EDSDK.EdsAccess.ReadWrite, out stream);
                if (err != EDSDK.EDS_ERR_OK)
                {
                    Logger.Log($"[Download] ERROR: Failed to create file stream for {savePath}: {err}");
                    throw new InvalidOperationException($"Failed to create file stream: {err}");
                }
                
                Logger.Log($"[Download] File stream created successfully");

                // Download the file
                err = EDSDK.EdsDownload(directoryItem, dirItemInfo.Size, stream);
                if (err != EDSDK.EDS_ERR_OK)
                {
                    throw new InvalidOperationException($"Failed to download file: {err}");
                }

                // Complete download (this tells the camera we're done)
                err = EDSDK.EdsDownloadComplete(directoryItem);
                if (err != EDSDK.EDS_ERR_OK)
                {
                    System.Diagnostics.Debug.WriteLine($"Warning: Failed to complete download: {err}");
                    // Continue anyway as the file is already downloaded
                }

                // Release directory item - must be done after download complete
                if (directoryItem != IntPtr.Zero)
                {
                    err = EDSDK.EdsRelease(directoryItem);
                    if (err != EDSDK.EDS_ERR_OK)
                    {
                        Logger.Log($"[Download] WARNING: Failed to release directory item: {err}");
                        System.Diagnostics.Debug.WriteLine($"Warning: Failed to release directory item: {err}");
                    }
                    else
                    {
                        Logger.Log("[Download] Directory item released");
                    }
                }
                
                // Verify file exists
                if (File.Exists(savePath))
                {
                    var fileInfo = new FileInfo(savePath);
                    Logger.Log($"[Download] File verified: {savePath}, Size: {fileInfo.Length} bytes");
                }
                else
                {
                    Logger.Log($"[Download] WARNING: File does not exist after download: {savePath}");
                }
            }
            catch (Exception ex)
            {
                Logger.Log($"[Download] ERROR downloading photo: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"Error downloading photo: {ex.Message}");
                
                // Try to clean up directory item on error
                if (directoryItem != IntPtr.Zero)
                {
                    try
                    {
                        EDSDK.EdsRelease(directoryItem);
                    }
                    catch { }
                }
                
                throw;
            }
            finally
            {
                // Release stream
                if (stream != IntPtr.Zero)
                {
                    try
                    {
                        EDSDK.EdsRelease(stream);
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Error releasing stream: {ex.Message}");
                    }
                }
            }
        }

        private void CleanupResources()
        {
            if (_camera != IntPtr.Zero)
            {
                try
                {
                    EDSDK.EdsCloseSession(_camera);
                    EDSDK.EdsRelease(_camera);
                }
                catch { }
                _camera = IntPtr.Zero;
            }

            if (_cameraList != IntPtr.Zero)
            {
                try
                {
                    EDSDK.EdsRelease(_cameraList);
                }
                catch { }
                _cameraList = IntPtr.Zero;
            }

            if (_handle.IsAllocated)
            {
                _handle.Free();
            }

            try
            {
                EDSDK.EdsTerminateSDK();
            }
            catch { }
        }

        /// <summary>
        /// Fallback method: Enumerate camera directory to find the newest file
        /// </summary>
        private IntPtr FindNewestCameraFile()
        {
            try
            {
                Logger.Log("[Fallback] Starting camera directory enumeration...");
                
                // Get camera volumes
                int volumeCount = 0;
                uint err = EDSDK.EdsGetChildCount(_camera, out volumeCount);
                if (err != EDSDK.EDS_ERR_OK || volumeCount == 0)
                {
                    Logger.Log($"[Fallback] No volumes found or error: {err}");
                    return IntPtr.Zero;
                }
                
                Logger.Log($"[Fallback] Found {volumeCount} volume(s)");
                
                IntPtr newestFile = IntPtr.Zero;
                ulong newestDateTime = 0;
                
                // Check each volume
                for (int volIndex = 0; volIndex < volumeCount; volIndex++)
                {
                    IntPtr volume = IntPtr.Zero;
                    err = EDSDK.EdsGetChildAtIndex(_camera, volIndex, out volume);
                    if (err != EDSDK.EDS_ERR_OK)
                        continue;

                    // Get DCIM folder (standard camera folder)
                    int folderCount = 0;
                    err = EDSDK.EdsGetChildCount(volume, out folderCount);
                    if (err != EDSDK.EDS_ERR_OK)
                    {
                        EDSDK.EdsRelease(volume);
                        continue;
                    }

                    for (int folderIndex = 0; folderIndex < folderCount; folderIndex++)
                    {
                        IntPtr folder = IntPtr.Zero;
                        err = EDSDK.EdsGetChildAtIndex(volume, folderIndex, out folder);
                        if (err != EDSDK.EDS_ERR_OK)
                            continue;

                        EDSDK.EdsDirectoryItemInfo folderInfo;
                        err = EDSDK.EdsGetDirectoryItemInfo(folder, out folderInfo);
                        if (err == EDSDK.EDS_ERR_OK && folderInfo.szFileName == "DCIM")
                        {
                            // Enumerate subfolders (e.g., 100CANON) and their files since files are stored two levels deep
                            int dcimChildCount = 0;
                            err = EDSDK.EdsGetChildCount(folder, out dcimChildCount);
                            if (err == EDSDK.EDS_ERR_OK)
                            {
                                Logger.Log($"[Fallback] Found {dcimChildCount} items in DCIM folder");

                                for (int dcimIndex = 0; dcimIndex < dcimChildCount; dcimIndex++)
                                {
                                    IntPtr subFolder = IntPtr.Zero;
                                    err = EDSDK.EdsGetChildAtIndex(folder, dcimIndex, out subFolder);
                                    if (err != EDSDK.EDS_ERR_OK)
                                        continue;

                                    EDSDK.EdsDirectoryItemInfo subFolderInfo;
                                    err = EDSDK.EdsGetDirectoryItemInfo(subFolder, out subFolderInfo);
                                    if (err == EDSDK.EDS_ERR_OK && subFolderInfo.isFolder != 0)
                                    {
                                        // Traverse files within the subfolder
                                        int fileCount = 0;
                                        if (EDSDK.EdsGetChildCount(subFolder, out fileCount) == EDSDK.EDS_ERR_OK)
                                        {
                                            int startIndex = fileCount > 5 ? fileCount - 5 : 0;
                                            for (int fileIndex = startIndex; fileIndex < fileCount; fileIndex++)
                                            {
                                                IntPtr fileItem = IntPtr.Zero;
                                                err = EDSDK.EdsGetChildAtIndex(subFolder, fileIndex, out fileItem);
                                                if (err != EDSDK.EDS_ERR_OK)
                                                    continue;

                                                EDSDK.EdsDirectoryItemInfo fileInfo;
                                                err = EDSDK.EdsGetDirectoryItemInfo(fileItem, out fileInfo);
                                                if (err == EDSDK.EDS_ERR_OK && fileInfo.isFolder == 0)
                                                {
                                                    if (fileInfo.dateTime > newestDateTime)
                                                    {
                                                        if (newestFile != IntPtr.Zero)
                                                        {
                                                            EDSDK.EdsRelease(newestFile);
                                                        }
                                                        newestFile = fileItem;
                                                        newestDateTime = fileInfo.dateTime;
                                                        Logger.Log($"[Fallback] Found newer file: {fileInfo.szFileName}, DateTime: {fileInfo.dateTime}");
                                                    }
                                                    else
                                                    {
                                                        EDSDK.EdsRelease(fileItem);
                                                    }
                                                }
                                                else
                                                {
                                                    EDSDK.EdsRelease(fileItem);
                                                }
                                            }
                                        }
                                    }

                                    if (subFolder != IntPtr.Zero)
                                    {
                                        EDSDK.EdsRelease(subFolder);
                                    }
                                }
                            }
                        }
                        if (folder != IntPtr.Zero)
                            EDSDK.EdsRelease(folder);
                    }
                    if (volume != IntPtr.Zero)
                        EDSDK.EdsRelease(volume);
                }
                
                if (newestFile != IntPtr.Zero)
                {
                    Logger.Log($"[Fallback] Successfully found newest file via enumeration");
                }
                else
                {
                    Logger.Log($"[Fallback] Could not find any files via enumeration");
                }
                
                return newestFile;
            }
            catch (Exception ex)
            {
                Logger.Log($"[Fallback] ERROR during enumeration: {ex.Message}");
                return IntPtr.Zero;
            }
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    StopLiveView();
                    CleanupResources();
                    _downloadSemaphore?.Dispose();
                }
                _disposed = true;
            }
        }
    }
}
