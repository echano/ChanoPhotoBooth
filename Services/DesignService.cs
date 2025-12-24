using ChanoPhotoBooth.Models;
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
                        designs.Add(design);
                    }
                }
            }

            return designs;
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

