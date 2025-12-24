using ChanoPhotoBooth.Models;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ChanoPhotoBooth.Services
{
    public class ImageCompositionService
    {
        /// <summary>
        /// Creates a preview image showing the design template with selected photos overlaid
        /// </summary>
        public string? CreatePreviewImage(PhotoSession session, Design design)
        {
            if (session.SelectedPhotoIndices.Count == 0)
                return null; // No photos selected yet

            // Load design background and normalize layout
            using var background = Image.Load(design.FilePath);
            NormalizeDesign(design, background);
            
            // Resize background to match design output dimensions if needed
            if (background.Width != design.OutputWidth || background.Height != design.OutputHeight)
            {
                background.Mutate(x => x.Resize(new ResizeOptions
                {
                    Size = new Size(design.OutputWidth, design.OutputHeight),
                    Mode = ResizeMode.Max
                }));
            }

            // Load and place each selected photo (only place photos that have been selected)
            for (int i = 0; i < session.SelectedPhotoIndices.Count && i < design.Slots.Count; i++)
            {
                var photoIndex = session.SelectedPhotoIndices[i];
                if (photoIndex >= 0 && photoIndex < session.CapturedPhotos.Count)
                {
                    var photoPath = session.CapturedPhotos[photoIndex];
                    
                    if (File.Exists(photoPath))
                    {
                        var slot = design.Slots[i];
                        using var photo = Image.Load(photoPath);

                        // Resize photo to fit slot
                        photo.Mutate(x => x.Resize(new ResizeOptions
                        {
                            Size = new Size(slot.Width, slot.Height),
                            Mode = ResizeMode.Crop
                        }));

                        // Draw photo onto background at slot position
                        background.Mutate(ctx => ctx.DrawImage(photo, new Point(slot.X, slot.Y), 1f));
                    }
                }
            }

            // Save preview image
            var previewPath = Path.Combine(session.GetSessionFolder(), "preview.jpg");
            background.SaveAsJpeg(previewPath);

            return previewPath;
        }

        public string ComposeFinalImage(PhotoSession session, Design design)
        {
            if (session.SelectedPhotoIndices.Count != 4)
                throw new InvalidOperationException("Exactly 4 photos must be selected");

            // Load design background and normalize layout
            using var background = Image.Load(design.FilePath);
            NormalizeDesign(design, background);
            
            // Resize background to match design output dimensions if needed
            if (background.Width != design.OutputWidth || background.Height != design.OutputHeight)
            {
                background.Mutate(x => x.Resize(new ResizeOptions
                {
                    Size = new Size(design.OutputWidth, design.OutputHeight),
                    Mode = ResizeMode.Max
                }));
            }

            // Load and place each selected photo
            for (int i = 0; i < 4; i++)
            {
                var photoIndex = session.SelectedPhotoIndices[i];
                var photoPath = session.CapturedPhotos[photoIndex];

                if (!File.Exists(photoPath))
                    throw new FileNotFoundException($"Photo not found: {photoPath}");

                var slot = design.Slots[i];
                using var photo = Image.Load(photoPath);

                // Resize photo to fit slot
                photo.Mutate(x => x.Resize(new ResizeOptions
                {
                    Size = new Size(slot.Width, slot.Height),
                    Mode = ResizeMode.Crop
                }));

                // Draw photo onto background at slot position
                background.Mutate(ctx => ctx.DrawImage(photo, new Point(slot.X, slot.Y), 1f));
            }

            // Save final composed image
            var outputPath = Path.Combine(session.GetSessionFolder(), "final.jpg");
            background.SaveAsJpeg(outputPath);

            return outputPath;
        }

        private void NormalizeDesign(Design design, Image background)
        {
            if (design.OutputWidth <= 0 || design.OutputHeight <= 0)
            {
                design.OutputWidth = background.Width;
                design.OutputHeight = background.Height;
            }

            if (design.Slots == null || design.Slots.Count < 4)
            {
                var defaultSlots = BuildDefaultSlots(design.OutputWidth, design.OutputHeight);

                if (design.Slots == null || design.Slots.Count == 0)
                {
                    design.Slots = defaultSlots;
                }
                else
                {
                    // Preserve any existing slot definitions and fill missing ones with defaults
                    var merged = design.Slots.ToList();
                    for (int i = merged.Count; i < 4 && i < defaultSlots.Count; i++)
                    {
                        merged.Add(defaultSlots[i]);
                    }
                    design.Slots = merged;
                }
            }
        }

        private List<PhotoSlot> BuildDefaultSlots(int width, int height)
        {
            var slots = new List<PhotoSlot>();
            var horizontalMargin = (int)(width * 0.05);
            var gap = (int)(height * 0.02);
            var availableHeight = height - gap * 5;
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
    }
}

