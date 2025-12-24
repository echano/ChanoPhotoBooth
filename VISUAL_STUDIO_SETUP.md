# Visual Studio Community 2026 Setup Guide

## Required Installation Components

To work with this ChanoPhotoBooth project, you need to install the following in Visual Studio Community 2026:

### 1. .NET Desktop Development Workload

This is the main workload you need:

1. Open **Visual Studio Installer** (search for it in Windows Start menu)
2. Click **Modify** next to Visual Studio Community 2026
3. Under **Workloads**, check:
   - **".NET desktop development"**
   
   This workload includes:
   - .NET 8.0 SDK (required - the project targets `net8.0-windows`)
   - WPF (Windows Presentation Foundation) - required for the UI
   - Windows Forms (not needed but included)
   - .NET Framework (may be included, not required for this project)

### 2. Verify .NET 8.0 SDK

After installation, verify .NET 8.0 SDK is installed:

1. Open a **Command Prompt** or **PowerShell**
2. Run: `dotnet --list-sdks`
3. You should see something like: `8.0.xxx`

If .NET 8.0 SDK is not listed, install it separately:
- Download from: https://dotnet.microsoft.com/download/dotnet/8.0
- Install the **.NET 8.0 SDK** (not just the runtime)

### 3. Optional but Recommended

- **Git for Windows** - if you want version control (already in VS 2026 usually)
- **Windows 10/11 SDK** - usually included with .NET desktop development workload

## Opening the Project

1. Launch **Visual Studio Community 2026**
2. Click **"Open a project or solution"**
3. Navigate to: `S:\ChanoPhotoBooth`
4. Select: `ChanoPhotoBooth.csproj`
5. Click **Open**

## First Time Setup

When you first open the project:

1. Visual Studio will automatically restore NuGet packages (you'll see this in the Output window)
2. The project should build without errors
3. If you see errors about missing SDK, install the .NET Desktop Development workload

## Building and Running

- **Build**: Press **Ctrl+Shift+B** or go to **Build → Build Solution**
- **Run**: Press **F5** or click the green **Start** button
- **Run without debugging**: Press **Ctrl+F5**

## Viewing Debug Output

Once running, see `VISUAL_STUDIO_GUIDE.md` for how to view debug messages in the Output window.

