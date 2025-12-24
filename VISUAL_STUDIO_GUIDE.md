# How to Run and Debug in Visual Studio

## Step 1: Open the Project in Visual Studio

1. Open **Visual Studio** (any version that supports .NET 8.0, like Visual Studio 2022)
2. Go to **File → Open → Project/Solution**
3. Navigate to `S:\ChanoPhotoBooth`
4. Select `ChanoPhotoBooth.csproj` and click **Open**

## Step 2: View Debug Output

Once the project is open, you can see detailed debug output in two ways:

### Option A: Output Window (Recommended)

1. Run the application by pressing **F5** (or click the green "Start" button, or go to **Debug → Start Debugging**)
2. Open the **Output** window:
   - Go to **View → Output** (or press **Ctrl+Alt+O**)
3. In the Output window, use the dropdown at the top that says "Show output from:"
   - Select **"Debug"** from the dropdown
4. You will see all debug messages in real-time as the application runs

### Option B: Debug Log File

The application now also writes to a log file:
- Location: `S:\ChanoPhotoBooth\bin\Debug\net8.0-windows\debug.log`
- Open this file in any text editor (Notepad, VS Code, etc.)
- The log file is appended to each time the app runs, so you can see a complete history

## Step 3: Set Breakpoints (Optional)

If you want to pause execution to inspect variables:

1. Click in the left margin next to any line of code (a red dot will appear)
2. When the code reaches that line, execution will pause
3. You can inspect variables by hovering over them
4. Press **F5** to continue, or **F10** to step line by line

## Step 4: Common Debugging Tasks

- **Stop debugging**: Press **Shift+F5** or click the stop button
- **Restart debugging**: Press **Ctrl+Shift+F5**
- **Clear Output window**: Right-click in the Output window and select "Clear All"

## What to Look For

When debugging the photo capture issue, look for these messages in the Output window or log file:

- `[Capture] Pressing shutter button...` - Shutter command sent
- `[Capture] Shutter pressed (err: 0)` - Shutter command succeeded (0 = success)
- `[Event] ObjectEvent_DirItemRequestTransfer received` - **This is the key message** - if you don't see this, the event isn't firing
- `[Event] Semaphore released successfully` - Event handler is working
- `[Capture] Semaphore wait completed. Result: True/False` - Whether the semaphore was released
- `[Capture] ERROR: Timeout...` - The download event didn't fire

If you see the shutter commands succeed but **never see** `[Event] ObjectEvent_DirItemRequestTransfer received`, that means the camera event handler isn't being called, which is the root cause of the timeout.

