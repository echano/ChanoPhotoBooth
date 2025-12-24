using System.Collections.Generic;

namespace ChanoPhotoBooth.Models
{
    public class Design
    {
        public string Name { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public string Format { get; set; } = "4x6"; // "4x6" or "2x6"
        public int OutputWidth { get; set; }
        public int OutputHeight { get; set; }
        public List<PhotoSlot> Slots { get; set; } = new();
    }

    public class PhotoSlot
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
    }
}

