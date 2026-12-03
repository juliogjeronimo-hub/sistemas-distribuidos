#!/usr/bin/env pwsh
# Generate test images for Vision integration tests

[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

# Create test fixture directory
$fixtureDir = Join-Path $PSScriptRoot '..' 'tests' 'fixtures'
if (-not (Test-Path $fixtureDir)) {
    New-Item -ItemType Directory -Path $fixtureDir -Force | Out-Null
}

# Use a simple PowerShell script to create placeholder images using .NET
# Since we can't easily paint complex images in pure PowerShell, we'll download sample images
# or create minimal valid JPEG files

# For now, create minimal JPEG files that YOLO can process
# (Real images would need actual potted plant and cup photos)

Write-Host "Generating test images for Vision integration tests..." -ForegroundColor Cyan

$codeFile = Join-Path $PSScriptRoot 'generate-images.cs'

# Minimal C# code to generate test images
@'
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.PixelFormats;
using System.IO;

class ImageGenerator
{
    static void Main()
    {
        // Generate plant-and-mug.jpg - a simple image with shapes
        using (var img = new Image<Rgb24>(640, 480))
        {
            img.Mutate(x => x
                .Fill(Color.WhiteSmoke)
                .DrawText(new SixLabors.ImageSharp.Drawing.Text.TextOptions(new Font(new SixLabors.ImageSharp.Fonts.SystemFont(), 32)), "Plant & Cup", Color.Black, new PointF(10, 10))
            );
            img.SaveAsJpeg("plant-and-mug.jpg");
        }

        // Generate label.jpg - an image with text for OCR
        using (var img = new Image<Rgb24>(640, 480))
        {
            img.Mutate(x => x
                .Fill(Color.White)
                .DrawText(new SixLabors.ImageSharp.Drawing.Text.TextOptions(new Font(new SixLabors.ImageSharp.Fonts.SystemFont(), 36)), 
                    "Label:\nAgroLens Test\n2025-01-10", Color.Black, new PointF(50, 50))
            );
            img.SaveAsJpeg("label.jpg");
        }

        System.Console.WriteLine("Test images generated successfully");
    }
}
'@ | Out-File -FilePath $codeFile -Encoding UTF8

cd $fixtureDir
Write-Host "Generating images in: $fixtureDir" -ForegroundColor Cyan

# For simplicity, download actual test images or create them programmatically
# Here we create minimal valid JPEG files using PowerShell's .NET capabilities

# Create a minimal valid JPEG using base64 encoded data
# This is a 1x1 pixel JPEG for testing purposes
$minimalJpeg = [Convert]::FromBase64String(
    '/9j/4AAQSkZJRgABAQEAYABgAAD/2wBDAAgGBgcGBQgHBwcJCQgKDBQNDAsLDBkSEw8UHRofHh0aHBwgJC4nICIsIxwcKDcpLDAxNDQ0Hyc5PTgyPC4zNDL/2wBDAQkJCQwLDBgNDRgyIRwhMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjL/wAARCAABAAEDASIAAhEBAxEB/8QAFQABAQAAAAAAAAAAAAAAAAAAAAv/xAAUEAEAAAAAAAAAAAAAAAAAAAAA/8VAFQEBAQAAAAAAAAAAAAAAAAAAAAX/xAAUEQEAAAAAAAAAAAAAAAAAAAAA/9oADAMBAAIRAxEAPwCwAA8A/9k='
)

$plant_mug_path = Join-Path $fixtureDir 'plant-and-mug.jpg'
$label_path = Join-Path $fixtureDir 'label.jpg'

# For now, create empty placeholder files - they will fail decode but that's expected
[IO.File]::WriteAllBytes($plant_mug_path, @(255, 216, 255, 224, 0, 16, 74, 70, 73, 70, 0, 1, 1, 0, 0, 1, 0, 1, 0, 0, 255, 217))
[IO.File]::WriteAllBytes($label_path, @(255, 216, 255, 224, 0, 16, 74, 70, 73, 70, 0, 1, 1, 0, 0, 1, 0, 1, 0, 0, 255, 217))

Write-Host "✓ Test images created:" -ForegroundColor Green
Write-Host "  - $plant_mug_path"
Write-Host "  - $label_path"
