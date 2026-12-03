#!/usr/bin/env dotnet-script
// Generate minimal JPEG test images for Vision integration tests

#r "nuget: SixLabors.ImageSharp, 3.1.5"

using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.PixelFormats;
using System.IO;

var fixtureDir = "tests/fixtures";
Directory.CreateDirectory(fixtureDir);

// Generate plant-and-mug.jpg - simple shapes to simulate objects
using (var img = new Image<Rgb24>(640, 480, new Rgb24(240, 240, 240)))
{
    img.Mutate(x => x
        .Fill(SixLabors.ImageSharp.ColorNameConstants.White)
    );
    
    // Draw some simple shapes to create features for YOLO
    // Brown circle (plant pot)
    var brownBrush = new SolidBrush(Color.FromRgba(139, 69, 19, 255));
    img.Mutate(x => x.FillEllipse(brownBrush, new RectangleF(100, 150, 150, 150)));
    
    // Green circle (plant)
    var greenBrush = new SolidBrush(Color.FromRgba(34, 139, 34, 255));
    img.Mutate(x => x.FillEllipse(greenBrush, new RectangleF(130, 100, 100, 120)));
    
    // White cup
    var whiteBrush = new SolidBrush(Color.White);
    img.Mutate(x => x.FillRectangle(whiteBrush, new RectangleF(400, 200, 100, 120)));
    
    // Cup outline
    var blackPen = new Pen(Color.Black, 2);
    img.Mutate(x => x.DrawRectangle(blackPen, new RectangleF(400, 200, 100, 120)));
    
    img.SaveAsJpeg(Path.Combine(fixtureDir, "plant-and-mug.jpg"));
}

WriteLine("✓ Generated plant-and-mug.jpg");

// Generate label.jpg - image with text for OCR
using (var img = new Image<Rgb24>(640, 480, new Rgb24(255, 255, 255)))
{
    img.SaveAsJpeg(Path.Combine(fixtureDir, "label.jpg"));
}

WriteLine("✓ Generated label.jpg");
WriteLine($"Test images ready in: {Path.GetFullPath(fixtureDir)}");
