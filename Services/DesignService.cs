using ChanoPhotoBooth.Models;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace ChanoPhotoBooth.Services
{
    public class DesignService
    {
        private readonly string _designsFolder;

        public DesignService(string designsFolder)
        {
            _designsFolder = designsFolder;
        }

        public List<Design> LoadDesigns(string format)
        {
            var designs = new List<Design>();

            if (!Directory.Exists(_designsFolder))
            {
                Directory.CreateDirectory(_designsFolder);
            }

            if (!Directory.Exists(_designsFolder))
                return designs;

            var designFolders = Directory.GetDirectories(_designsFolder);
            
            foreach (var folder in designFolders)
            {
                var pngFiles = Directory.GetFiles(folder, "*.png");
                var jsonFiles = Directory.GetFiles(folder, "*.json");

                foreach (var pngFile in pngFiles)
                {
                    var designName = Path.GetFileNameWithoutExtension(pngFile);
                    var jsonFile = jsonFiles.FirstOrDefault(f => 
                        Path.GetFileNameWithoutExtension(f).Equals(designName, StringComparison.OrdinalIgnoreCase));

                    var design = new Design
                    {
                        Name = designName,
                        FilePath = pngFile
                    };

                    // Load metadata from JSON if exists
                    if (jsonFile != null && File.Exists(jsonFile))
                    {
                        try
                        {
                            var jsonContent = File.ReadAllText(jsonFile);
                            var metadata = JsonSerializer.Deserialize<DesignMetadata>(jsonContent);
                            
                            if (metadata != null)
                            {
                                design.Format = metadata.Format ?? "4x6";
                                design.OutputWidth = metadata.OutputWidth;
                                design.OutputHeight = metadata.OutputHeight;
                                design.Slots = metadata.Slots?.Select(s => new PhotoSlot
                                {
                                    X = s.X,
                                    Y = s.Y,
                                    Width = s.Width,
                                    Height = s.Height
                                }).ToList() ?? new List<PhotoSlot>();
                            }
                        }
                        catch
                        {
                            // If JSON parsing fails, use defaults
                        }
                    }

                    // Only include designs matching the requested format
                    if (design.Format == format)
                    {
                        EnsureDefaults(design);
                        designs.Add(design);
                    }
                }
            }

            if (!designs.Any())
            {
                var fallback = CreateDefaultDesign(format);
                EnsureDefaults(fallback);
                designs.Add(fallback);
            }

            return designs;
        }

        private Design CreateDefaultDesign(string format)
        {
            var targetSize = format == "2x6"
                ? new Size(600, 1800)
                : new Size(1200, 1800);

            var defaultName = $"Default_{format}";
            var fileName = Path.Combine(_designsFolder, defaultName + ".png");

            if (!File.Exists(fileName))
            {
                using var canvas = new Image<Rgba32>(targetSize.Width, targetSize.Height, Color.White);
                canvas.Save(fileName);
            }

            return new Design
            {
                Name = defaultName,
                FilePath = fileName,
                Format = format,
                OutputWidth = targetSize.Width,
                OutputHeight = targetSize.Height,
                Slots = BuildDefaultSlots(targetSize.Width, targetSize.Height)
            };
        }

        private void EnsureDefaults(Design design)
        {
            try
            {
                using var image = Image.Load(design.FilePath);

                if (design.OutputWidth <= 0 || design.OutputHeight <= 0)
                {
                    design.OutputWidth = image.Width;
                    design.OutputHeight = image.Height;
                }

                if (design.Slots == null || design.Slots.Count == 0)
                {
                    // Default to four evenly spaced vertical slots (K-photo-booth style)
                    design.Slots = BuildDefaultSlots(design.OutputWidth, design.OutputHeight);
                }
            }
            catch
            {
                // If we can't read the image, fall back to a standard 4x6 layout
                if (design.OutputWidth <= 0) design.OutputWidth = 1200;
                if (design.OutputHeight <= 0) design.OutputHeight = 1800;
                if (design.Slots == null || design.Slots.Count == 0)
                {
                    design.Slots = BuildDefaultSlots(design.OutputWidth, design.OutputHeight);
                }
            }
        }

        private List<PhotoSlot> BuildDefaultSlots(int width, int height)
        {
            var slots = new List<PhotoSlot>();

            // Leave a small margin and evenly distribute four slots vertically
            var horizontalMargin = (int)(width * 0.05);
            var gap = (int)(height * 0.02);
            var availableHeight = height - gap * 5; // top + 3 internal + bottom gap
            var slotHeight = availableHeight / 4;
            var slotWidth = width - horizontalMargin * 2;

            for (int i = 0; i < 4; i++)
            {
                var y = gap * (i + 1) + slotHeight * i;
                slots.Add(new PhotoSlot
                {
                    X = horizontalMargin,
                    Y = y,
                    Width = slotWidth,
                    Height = slotHeight
                });
            }

            return slots;
        }

        private class DesignMetadata
        {
            public string? Format { get; set; }
            public int OutputWidth { get; set; }
            public int OutputHeight { get; set; }
            public List<PhotoSlotMetadata>? Slots { get; set; }
        }

        private class PhotoSlotMetadata
        {
            public int X { get; set; }
            public int Y { get; set; }
            public int Width { get; set; }
            public int Height { get; set; }
        }
    }
}

