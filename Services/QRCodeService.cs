using QRCoder;
using System;
using System.IO;
using System.Windows.Media.Imaging;

namespace ChanoPhotoBooth.Services
{
    public class QRCodeService
    {
        public BitmapImage GenerateQRCode(string url, int pixelSize = 20)
        {
            using var qrGenerator = new QRCodeGenerator();
            var qrData = qrGenerator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
            using var qrCode = new PngByteQRCode(qrData);
            var qrBytes = qrCode.GetGraphic(pixelSize);

            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.StreamSource = new MemoryStream(qrBytes);
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();

            return bitmap;
        }
    }
}

