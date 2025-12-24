@echo off
echo Starting ChanoPhotoBooth...
echo.

REM Check if .NET SDK is installed
dotnet --version >nul 2>&1
if %errorlevel% neq 0 (
    echo ERROR: .NET SDK is not installed or not in PATH
    echo Please install .NET 8.0 SDK from https://dotnet.microsoft.com/download
    pause
    exit /b 1
)

REM Check if appsettings.json exists
if not exist appsettings.json (
    echo WARNING: appsettings.json not found. Creating default...
    echo Please update appsettings.json with your AWS credentials before running.
)

echo Running application...
echo.
echo NOTE: Debug messages will appear in this window.
echo If you want to see detailed debug output, run from Visual Studio instead.
echo.
dotnet run
pause

