# ChanoPhotoBooth

A WPF-based photo booth application for capturing, composing, printing, and sharing photo strips.

## Requirements

- **Windows** (WPF is Windows-only)
- **.NET 8.0 SDK** - Download from [https://dotnet.microsoft.com/download](https://dotnet.microsoft.com/download)
- **Visual Studio 2022** (optional, for IDE development) or **Visual Studio Code** with C# extension

## Setup

### 1. Install .NET 8.0 SDK

Download and install the .NET 8.0 SDK from Microsoft's website:
[https://dotnet.microsoft.com/download/dotnet/8.0](https://dotnet.microsoft.com/download/dotnet/8.0)

Verify installation:
```bash
dotnet --version
```

### 2. Configure AWS Credentials

Edit `appsettings.json` and add your AWS credentials:

```json
{
  "AwsAccessKey": "YOUR_ACCESS_KEY_HERE",
  "AwsSecretKey": "YOUR_SECRET_KEY_HERE",
  "AwsBucketName": "chanophoto-completed-photos",
  "AwsRegion": "us-east-2",
  "DesignsFolder": "Designs",
  "PrinterName": "DNP QW410"
}
```

**Important:** Never commit `appsettings.json` with real credentials to version control!

### 3. Create Designs Folder

Create a `Designs` folder in the project root (or it will be created automatically at runtime). Place your design template files here.

## Building and Running

### Option 1: Using Build Scripts (Windows)

**Build the application:**
```bash
build.bat
```

**Run the application:**
```bash
run.bat
```

### Option 2: Using .NET CLI

**Restore dependencies:**
```bash
dotnet restore
```

**Build the project:**
```bash
dotnet build
```

**Run the application:**
```bash
dotnet run
```

**Build for Release:**
```bash
dotnet build -c Release
```

The executable will be located at: `bin\Release\net8.0-windows\ChanoPhotoBooth.exe`

### Option 3: Using Visual Studio

1. Open `ChanoPhotoBooth.csproj` in Visual Studio 2022
2. Press **F5** to build and run, or **Ctrl+F5** to run without debugging

## Project Structure

```
ChanoPhotoBooth/
├── Models/              # Data models (AppConfig, PhotoSession, Design, etc.)
├── Services/            # Business logic services
│   ├── AwsS3Service.cs      # AWS S3 upload and pre-signed URL generation
│   ├── CameraService.cs     # Camera integration (Canon SDK placeholder)
│   ├── DesignService.cs     # Design template loading
│   ├── ImageCompositionService.cs  # Photo composition
│   ├── PrintService.cs      # Printing functionality
│   └── QRCodeService.cs     # QR code generation
├── ViewModels/          # MVVM view models
├── Views/               # WPF user controls (screens)
├── App.xaml             # Application entry point
├── MainWindow.xaml      # Main window
├── appsettings.json     # Configuration file
└── ChanoPhotoBooth.csproj  # Project file
```

## Application Flow

1. **Start Screen** - User taps "Touch to Start"
2. **Live Preview** - Camera preview with countdown (6 photos)
3. **Photo Selection** - User selects 4 photos from 6 captured
4. **Design Selection** - User chooses design template (4x6 or 2x6)
5. **Final Preview** - Preview of composed photo strip
6. **QR Code** - Display QR code for downloading photos
7. **Finish** - Return to start screen

## Dependencies

- **AWSSDK.S3** (v3.7.400.30) - AWS S3 integration
- **QRCoder** (v1.6.0) - QR code generation
- **SixLabors.ImageSharp** (v3.1.5) - Image processing

## Configuration

### appsettings.json

| Setting | Description | Default |
|---------|-------------|---------|
| `AwsAccessKey` | AWS Access Key ID | (empty) |
| `AwsSecretKey` | AWS Secret Access Key | (empty) |
| `AwsBucketName` | S3 bucket name | `chanophoto-completed-photos` |
| `AwsRegion` | AWS region | `us-east-2` |
| `DesignsFolder` | Path to design templates | `Designs` |
| `PrinterName` | Printer name | `DNP QW410` |

## Notes

- **Camera Integration**: The `CameraService` is currently a placeholder. You'll need to integrate the Canon EDSDK for actual camera functionality.
- **Design Templates**: Design templates should be JSON files or images with slot definitions. See `Models/Design.cs` for the structure.
- **Printing**: Ensure the printer name in `appsettings.json` matches your installed printer.

## Troubleshooting

### "dotnet command not found"
- Install .NET 8.0 SDK and ensure it's added to your PATH
- Restart your terminal/command prompt after installation

### "Build failed" errors
- Run `dotnet restore` to restore NuGet packages
- Ensure all dependencies are available

### AWS upload errors
- Verify AWS credentials in `appsettings.json`
- Check that the S3 bucket exists and you have permissions
- Verify the AWS region is correct

### Application won't start
- Check that `appsettings.json` exists and is valid JSON
- Ensure the `Designs` folder exists (or will be created automatically)

## License

[Add your license information here]

