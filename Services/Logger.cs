using System;
using System.IO;

namespace ChanoPhotoBooth.Services
{
    /// <summary>
    /// Simple file logger for debugging
    /// </summary>
    internal static class Logger
    {
        private static readonly string LogFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "debug.log");
        private static readonly object LockObject = new object();

        public static void Log(string message)
        {
            try
            {
                lock (LockObject)
                {
                    string logMessage = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}";
                    File.AppendAllText(LogFile, logMessage + Environment.NewLine);
                    System.Diagnostics.Debug.WriteLine(logMessage);
                    // Also try console output (may not show in WinExe but worth trying)
                    try { Console.WriteLine(logMessage); } catch { }
                }
            }
            catch { } // Don't let logging errors crash the app
        }
    }
}

