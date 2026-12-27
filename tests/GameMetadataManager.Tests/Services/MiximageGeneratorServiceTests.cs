using System.Drawing;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class MiximageGeneratorServiceTests
{
    private readonly MiximageGeneratorService _service = new();

    [Theory]
    [InlineData(640, 480)]
    [InlineData(1920, 1440)]
    public async Task GenerateAsync_UsesConfiguredEsDeResolution(int width, int height)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"gmm-miximage-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var screenshotPath = Path.Combine(directory, "screenshot.png");
        var outputPath = Path.Combine(directory, "miximage.png");

        try
        {
            SaveImage(screenshotPath, 320, 240, Color.DarkSlateBlue);
            var result = await _service.GenerateAsync(
                new MiximageAssets(screenshotPath), outputPath,
                new MiximageOptions { Width = width, Height = height });

            Assert.Equal(MiximageGenerationStatus.Generated, result.Status);
            using var generated = new Bitmap(outputPath);
            Assert.Equal(width, generated.Width);
            Assert.Equal(height, generated.Height);
            Assert.Equal(0, generated.GetPixel(10, 10).A);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task GenerateAsync_RequiresReadableGameplayScreenshot()
    {
        var output = Path.Combine(Path.GetTempPath(), $"gmm-miximage-{Guid.NewGuid():N}", "mix.png");
        try
        {
            var result = await _service.GenerateAsync(new MiximageAssets(null), output);

            Assert.Equal(MiximageGenerationStatus.MissingScreenshot, result.Status);
            Assert.False(File.Exists(output));
        }
        finally
        {
            DeleteParent(output);
        }
    }

    [Fact]
    public async Task GenerateAsync_CreatesEsDeDefaultPngDimensions()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"gmm-miximage-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var screenshotPath = Path.Combine(directory, "screenshot.png");
        var marqueePath = Path.Combine(directory, "marquee.png");
        var boxPath = Path.Combine(directory, "box.png");
        var physicalPath = Path.Combine(directory, "physical.png");
        var outputPath = Path.Combine(directory, "miximage.png");

        try
        {
            SaveImage(screenshotPath, 640, 480, Color.DarkSlateBlue);
            SaveImage(marqueePath, 320, 100, Color.Gold);
            SaveImage(boxPath, 180, 260, Color.IndianRed);
            SaveImage(physicalPath, 180, 120, Color.SeaGreen);

            var result = await _service.GenerateAsync(
                new MiximageAssets(screenshotPath, marqueePath, boxPath, null, physicalPath),
                outputPath);

            Assert.Equal(MiximageGenerationStatus.Generated, result.Status);
            Assert.True(File.Exists(outputPath));
            using var generated = new Bitmap(outputPath);
            Assert.Equal(1280, generated.Width);
            Assert.Equal(960, generated.Height);
            Assert.Equal(Color.DarkSlateBlue.ToArgb(), generated.GetPixel(680, 480).ToArgb());
            Assert.Equal(Color.Gold.ToArgb(), generated.GetPixel(960, 96).ToArgb());
            Assert.Equal(Color.IndianRed.ToArgb(), generated.GetPixel(207, 648).ToArgb());
            Assert.Equal(Color.SeaGreen.ToArgb(), generated.GetPixel(609, 848).ToArgb());
            Assert.Equal(0, generated.GetPixel(20, 20).A);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task GenerateAsync_IgnoresUnreadableOptionalArtwork()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"gmm-miximage-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var screenshotPath = Path.Combine(directory, "screenshot.png");
        var invalidMarquee = Path.Combine(directory, "marquee.png");
        var invalidBox = Path.Combine(directory, "box.png");
        var invalidPhysical = Path.Combine(directory, "physical.png");
        var outputPath = Path.Combine(directory, "miximage.png");

        try
        {
            SaveImage(screenshotPath, 640, 480, Color.DarkSlateBlue);
            await File.WriteAllTextAsync(invalidMarquee, "not an image");
            await File.WriteAllTextAsync(invalidBox, "not an image");
            await File.WriteAllTextAsync(invalidPhysical, "not an image");

            var result = await _service.GenerateAsync(
                new MiximageAssets(screenshotPath, invalidMarquee, invalidBox, null, invalidPhysical),
                outputPath);

            Assert.Equal(MiximageGenerationStatus.Generated, result.Status);
            Assert.True(File.Exists(outputPath));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task GenerateAsync_SkipsExistingOutputBeforeCheckingScreenshot()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"gmm-miximage-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var outputPath = Path.Combine(directory, "miximage.png");

        try
        {
            SaveImage(outputPath, 32, 32, Color.Red);

            var result = await _service.GenerateAsync(new MiximageAssets(null), outputPath);

            Assert.Equal(MiximageGenerationStatus.SkippedExisting, result.Status);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task GenerateAsync_SkipsExistingOutputUnlessOverwriteIsEnabled()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"gmm-miximage-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var screenshotPath = Path.Combine(directory, "screenshot.png");
        var outputPath = Path.Combine(directory, "miximage.png");

        try
        {
            SaveImage(screenshotPath, 320, 240, Color.DarkBlue);
            SaveImage(outputPath, 32, 32, Color.Red);

            var skipped = await _service.GenerateAsync(new MiximageAssets(screenshotPath), outputPath);
            Assert.Equal(MiximageGenerationStatus.SkippedExisting, skipped.Status);
            using (var existing = new Bitmap(outputPath))
                Assert.Equal(32, existing.Width);

            var overwritten = await _service.GenerateAsync(
                new MiximageAssets(screenshotPath), outputPath,
                new MiximageOptions { OverwriteExisting = true });
            Assert.Equal(MiximageGenerationStatus.Generated, overwritten.Status);
            using var generated = new Bitmap(outputPath);
            Assert.Equal(1280, generated.Width);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task GenerateForGameAsync_UsesMainMediaAssetsAndMainOutput()
    {
        var platform = $"miximage-test-{Guid.NewGuid():N}";
        var source = "LaunchBox";
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            var screenshotDirectory = AppPaths.GetMediaDirectory(platform, "ScreenScraper", "screenshot", "cps1");
            Directory.CreateDirectory(screenshotDirectory);
            var screenshotPath = Path.Combine(screenshotDirectory, "Game.png");
            SaveImage(screenshotPath, 640, 480, Color.DarkSlateGray);

            var result = await _service.GenerateForGameAsync(
                platform, source, "Game.zip", "cps1");

            var expectedOutput = Path.Combine(
                AppPaths.GetMediaDirectory(platform, "ScreenScraper", "miximage", "cps1"), "Game.png");
            Assert.Equal(MiximageGenerationStatus.Generated, result.Status);
            Assert.Equal(Path.GetFullPath(expectedOutput), Path.GetFullPath(result.OutputPath));
            Assert.True(File.Exists(expectedOutput));
        }
        finally
        {
            if (Directory.Exists(platformRoot))
                Directory.Delete(platformRoot, recursive: true);
        }
    }

    [Fact]
    public async Task GenerateForGameAsync_UsesWheelsArtworkAndDoesNotUseMarquees()
    {
        var platform = $"miximage-test-{Guid.NewGuid():N}";
        var source = "LaunchBox";
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            var screenshotDirectory = AppPaths.GetMediaDirectory(platform, "ScreenScraper", "screenshot");
            var wheelsDirectory = AppPaths.GetMediaDirectory(platform, "ScreenScraper", "wheel");
            var marqueesDirectory = Path.Combine(AppPaths.GetSourceDirectory(platform, source), "marquees");
            Directory.CreateDirectory(screenshotDirectory);
            Directory.CreateDirectory(wheelsDirectory);
            Directory.CreateDirectory(marqueesDirectory);

            SaveImage(Path.Combine(screenshotDirectory, "Game.png"), 640, 480, Color.DarkSlateBlue);
            SaveImage(Path.Combine(wheelsDirectory, "Game.png"), 320, 100, Color.Gold);
            SaveImage(Path.Combine(marqueesDirectory, "Game.png"), 320, 100, Color.Red);

            var result = await _service.GenerateForGameAsync(platform, source, "Game.zip", null);

            Assert.Equal(MiximageGenerationStatus.Generated, result.Status);
            using var generated = new Bitmap(result.OutputPath);
            Assert.Equal(Color.Gold.ToArgb(), generated.GetPixel(960, 96).ToArgb());
        }
        finally
        {
            if (Directory.Exists(platformRoot))
                Directory.Delete(platformRoot, recursive: true);
        }
    }

    [Fact]
    public async Task GenerateForGameAsync_DoesNotBorrowScreenshotFromAnotherProvider()
    {
        var platform = $"miximage-test-{Guid.NewGuid():N}";
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            var providerScreenshot = AppPaths.GetMediaDirectory(platform, "LaunchBox", "screenshot");
            Directory.CreateDirectory(providerScreenshot);
            SaveImage(Path.Combine(providerScreenshot, "Game.png"), 320, 240, Color.DarkSlateBlue);

            var result = await _service.GenerateForGameAsync(
                platform, "LaunchBox", "Game.zip", null);

            Assert.Equal(MiximageGenerationStatus.MissingScreenshot, result.Status);
            Assert.False(File.Exists(Path.Combine(
                AppPaths.GetMediaDirectory(platform, "ScreenScraper", "miximage"), "Game.png")));
        }
        finally
        {
            if (Directory.Exists(platformRoot))
                Directory.Delete(platformRoot, recursive: true);
        }
    }

    [Fact]
    public async Task GenerateAsync_RejectsUnsupportedResolution()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"gmm-miximage-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var screenshotPath = Path.Combine(directory, "screenshot.png");
        try
        {
            SaveImage(screenshotPath, 320, 240, Color.Black);
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
                _service.GenerateAsync(new MiximageAssets(screenshotPath),
                    Path.Combine(directory, "mix.png"), new MiximageOptions { Width = 800, Height = 600 }));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static void SaveImage(string path, int width, int height, Color color)
    {
        using var bitmap = new Bitmap(width, height);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(color);
        bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
    }

    private static void DeleteParent(string path)
    {
        var parent = Path.GetDirectoryName(path);
        if (parent is not null && Directory.Exists(parent))
            Directory.Delete(parent, recursive: true);
    }
}
