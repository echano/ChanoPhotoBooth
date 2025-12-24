# Canon EOS SDK Integration Guide

## Photo Capture Flow

### Current Implementation Flow:

1. **User starts session** → `StartSession()` in `PhotoBoothViewModel.cs` (line 158)
2. **Live preview starts** → `StartPhotoCaptureSequence()` → `_cameraService.StartLiveViewAsync()` (line 169)
3. **Countdown begins** → `StartCountdown()` creates a timer (line 173)
4. **When countdown reaches 0** → `CapturePhoto()` is called (line 186)
5. **Photo capture triggered** → `_cameraService.CapturePhotoAsync(photoPath)` (line 198)
   - **THIS IS WHERE THE ACTUAL CAMERA CAPTURE HAPPENS** (currently a placeholder)
6. **Process repeats** → 6 photos total, then moves to selection screen

### Code Locations:

- **Trigger Point**: `ViewModels/PhotoBoothViewModel.cs` → `CapturePhoto()` method (line 192)
- **Camera Service**: `Services/CameraService.cs` → `CapturePhotoAsync()` method (line 49)
- **Countdown Timer**: `ViewModels/PhotoBoothViewModel.cs` → `StartCountdown()` method (line 173)

## Required Canon SDK

### Canon EOS Digital SDK (EDSDK)

**Download**: https://www.canon.com/support/consumer_products/software/eos-digital-sdk.html

**What you need:**
- **EDSDK.dll** - Main Canon SDK library
- **EDSDKTypes.dll** - Type definitions
- **EDSDKLib.dll** - Additional library components

**Installation:**
1. Download Canon EOS Digital SDK from Canon's website
2. Extract the SDK files
3. Copy the DLLs to your project (typically in a `lib` or `Native` folder)
4. Reference them in your project

## Canon EOS Rebel T7 Compatibility

The Canon EOS Rebel T7 (also known as EOS 2000D) is compatible with Canon EDSDK. Make sure you:
1. Install Canon EOS Utility software (includes necessary drivers)
2. Connect camera via USB
3. Set camera to "PC Connection" mode (not "PTP" mode)
4. Install Canon EDSDK SDK

## Implementation Steps

### Step 1: Add Canon SDK DLLs to Project

1. Create a `lib` folder in your project
2. Copy EDSDK DLLs to `lib` folder
3. Update `.csproj` to include native DLLs:

```xml
<ItemGroup>
  <None Include="lib\EDSDK.dll">
    <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
  </None>
  <None Include="lib\EDSDKTypes.dll">
    <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
  </None>
  <None Include="lib\EDSDKLib.dll">
    <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
  </None>
</ItemGroup>
```

### Step 2: Install Canon SDK NuGet Package (Alternative)

There are community NuGet packages that wrap Canon SDK:
- **CanonSDK** (by various maintainers)
- **EDSDK.NET** (community wrapper)

Example:
```xml
<PackageReference Include="CanonSDK" Version="X.X.X" />
```

### Step 3: Implement CameraService Methods

The `CameraService.cs` file needs implementation for:

1. **InitializeAsync()** - Connect to camera
2. **StartLiveViewAsync()** - Start live view feed
3. **CapturePhotoAsync()** - Trigger photo capture
4. **StopLiveView()** - Stop live view
5. **Dispose()** - Cleanup resources

## Example Canon SDK Usage Pattern

```csharp
// Initialize SDK
EdsInitializeSDK();

// Get camera list
EdsCameraListRef cameraList;
EdsGetCameraList(out cameraList);

// Open session with first camera
EdsCameraRef camera;
EdsGetChildAtIndex(cameraList, 0, out camera);
EdsOpenSession(camera);

// Set save target to host (computer)
EdsUInt32 saveTarget = 1; // 1 = host, 2 = camera
EdsSetPropertyData(camera, PropertyID_SaveTarget, 0, sizeof(UInt32), ref saveTarget);

// Trigger capture
EdsSendCommand(camera, CameraCommand_TakePicture, 0);

// Download image
// ... handle download event and save to file

// Cleanup
EdsCloseSession(camera);
EdsRelease(camera);
EdsTerminateSDK();
```

## Alternative: Use gPhoto2 or libgphoto2

If Canon SDK proves difficult, you can use **gPhoto2** (cross-platform):
- Works with many Canon cameras including Rebel T7
- More complex but more flexible
- Requires C++ interop or wrapper library

## Testing Without Camera

The current implementation includes placeholder code that simulates capture:
- Creates empty files at the specified path
- Allows testing the UI flow without a physical camera

## Resources

- **Canon EDSDK Documentation**: Included with SDK download
- **Canon EOS Utility**: Required for camera drivers
- **Canon SDK Forum**: https://www.canon.com/support/consumer_products/software/eos-digital-sdk.html
- **Community Wrappers**: Search NuGet for "Canon SDK" or "EDSDK"

## Next Steps

1. Download and install Canon EOS Digital SDK
2. Install Canon EOS Utility (for drivers)
3. Connect your Canon EOS Rebel T7 via USB
4. Implement the actual SDK calls in `CameraService.cs`
5. Test with a single photo capture first
6. Then implement live view functionality

