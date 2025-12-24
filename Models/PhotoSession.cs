using System;
using System.Collections.Generic;
using System.IO;

namespace ChanoPhotoBooth.Models
{
    public class PhotoSession
    {
        public string SessionId { get; set; } = Guid.NewGuid().ToString();
        public List<string> CapturedPhotos { get; set; } = new();
        public List<int> SelectedPhotoIndices { get; set; } = new();
        public Design? SelectedDesign { get; set; }
        public string? FinalComposedImagePath { get; set; }
        public string? UploadedImageUrl { get; set; }
        public string? PreSignedUrl { get; set; }
        
        public string GetSessionFolder()
        {
            var basePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChanoPhotoBooth", "Sessions", DateTime.Now.ToString("yyyyMMdd"));
            Directory.CreateDirectory(basePath);
            return Path.Combine(basePath, SessionId);
        }
    }
}

