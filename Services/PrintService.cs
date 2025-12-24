using System;
using System.IO;
using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ChanoPhotoBooth.Services
{
    public class PrintService
    {
        public void PrintImage(string imagePath, string printerName, string format)
        {
            try
            {
                if (!File.Exists(imagePath))
                {
                    MessageBox.Show($"Image file not found: {imagePath}", "Print Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                // Load the image
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(imagePath, UriKind.Absolute);
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                bitmap.Freeze();

                // Create a visual element for printing
                var imageControl = new Image
                {
                    Source = bitmap,
                    Stretch = Stretch.Uniform
                };

                // Create print dialog
                var printDialog = new PrintDialog();
                
                // Try to set the printer by name
                try
                {
                    var printQueue = LocalPrintServer.GetDefaultPrintQueue();
                    var printQueues = new PrintServer().GetPrintQueues();
                    foreach (var queue in printQueues)
                    {
                        if (queue.Name.Equals(printerName, StringComparison.OrdinalIgnoreCase))
                        {
                            printDialog.PrintQueue = queue;
                            break;
                        }
                    }
                }
                catch
                {
                    // If printer not found, use default
                }

                // Set page size based on format
                var pageMediaSize = format == "4x6" 
                    ? new PageMediaSize(PageMediaSizeName.ISOA4, 1200, 1800) // 4x6 inches at 300 DPI
                    : new PageMediaSize(PageMediaSizeName.ISOA4, 600, 1800);  // 2x6 inches at 300 DPI

                printDialog.PrintTicket.PageMediaSize = pageMediaSize;
                printDialog.PrintTicket.PageOrientation = PageOrientation.Portrait;

                // Print the image
                printDialog.PrintVisual(imageControl, "Photo Strip");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Print error: {ex.Message}", "Print Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}

