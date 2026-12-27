using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class MainMediaUpdateServiceTests
{
    private readonly MainMediaUpdateService _service = new();

    [Fact]
    public void UpdateToMainMedia_CopiesProviderMediaToMappedScreenScraperDirectory()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            var sourceDirectory = AppPaths.GetMediaDirectory(platform, "LaunchBox", "wheel", "cps1");
            Directory.CreateDirectory(sourceDirectory);
            var sourcePath = Path.Combine(sourceDirectory, "Game.png");
            var payload = new byte[] { 1, 2, 3, 4 };
            File.WriteAllBytes(sourcePath, payload);

            var result = _service.UpdateToMainMedia(
                platform, "LaunchBox", "wheel", sourcePath, "cps1");

            var expectedPath = Path.Combine(
                AppPaths.GetMediaDirectory(platform, "ScreenScraper", "wheel", "cps1"),
                "Game.png");
            Assert.Equal("wheel", result.MainMediaKey);
            Assert.Equal(Path.GetFullPath(expectedPath), Path.GetFullPath(result.DestinationPath));
            Assert.False(result.ReplacedExisting);
            Assert.Equal(payload, File.ReadAllBytes(result.DestinationPath));
            Assert.Equal(payload, File.ReadAllBytes(sourcePath));
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Fact]
    public void UpdateToMainMedia_ReplacesSameNamedMainFileAndPreservesSource()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            var sourceDirectory = AppPaths.GetMediaDirectory(platform, "SteamGridDB", "steamgrid");
            var mainDirectory = AppPaths.GetMediaDirectory(platform, "ScreenScraper", "steamgrid");
            Directory.CreateDirectory(sourceDirectory);
            Directory.CreateDirectory(mainDirectory);
            var sourcePath = Path.Combine(sourceDirectory, "Game.png");
            var destinationPath = Path.Combine(mainDirectory, "Game.png");
            File.WriteAllBytes(sourcePath, [7, 8, 9]);
            File.WriteAllBytes(destinationPath, [1]);

            var result = _service.UpdateToMainMedia(
                platform, "SteamGridDB", "steamgrid", sourcePath);

            Assert.True(result.ReplacedExisting);
            Assert.Equal(new byte[] { 7, 8, 9 }, File.ReadAllBytes(destinationPath));
            Assert.Equal(new byte[] { 7, 8, 9 }, File.ReadAllBytes(sourcePath));
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Fact]
    public void UpdateToMainMedia_AddsDifferentFileWithoutRemovingExistingMainMedia()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            var sourceDirectory = AppPaths.GetMediaDirectory(platform, "TheGamesDB", "image");
            var mainDirectory = AppPaths.GetMediaDirectory(platform, "ScreenScraper", "image");
            Directory.CreateDirectory(sourceDirectory);
            Directory.CreateDirectory(mainDirectory);
            var sourcePath = Path.Combine(sourceDirectory, "Game-new.png");
            var existingPath = Path.Combine(mainDirectory, "Game-existing.png");
            File.WriteAllBytes(sourcePath, [4, 5]);
            File.WriteAllBytes(existingPath, [1, 2]);

            var result = _service.UpdateToMainMedia(
                platform, "TheGamesDB", "image", sourcePath);

            Assert.False(result.ReplacedExisting);
            Assert.True(File.Exists(existingPath));
            Assert.Equal(new byte[] { 1, 2 }, File.ReadAllBytes(existingPath));
            Assert.Equal(new byte[] { 4, 5 }, File.ReadAllBytes(result.DestinationPath));
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Theory]
    [InlineData("ArcadeDB", "decal")]
    [InlineData("TheGamesDB", "marquee")]
    [InlineData("SteamGridDB", "icon")]
    public void UpdateToMainMedia_RejectsCategoriesWithoutMainMapping(string provider, string key)
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            Assert.Throws<InvalidOperationException>(() =>
                _service.UpdateToMainMedia(platform, provider, key, Path.Combine(platformRoot, "unused.png")));
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Theory]
    [InlineData("LaunchBox", "physicalmedia")]
    [InlineData("ArcadeDB", "fanart")]
    public void UpdateToMainMedia_RejectsCategoriesRequiringClassification(string provider, string key)
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            Assert.Throws<InvalidOperationException>(() =>
                _service.UpdateToMainMedia(platform, provider, key, Path.Combine(platformRoot, "unused.png")));
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Fact]
    public void UpdateToMainMedia_RejectsFilesOutsideProviderWorkspace()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            Directory.CreateDirectory(Path.Combine(platformRoot, "covers"));
            var outsidePath = Path.Combine(platformRoot, "covers", "Game.png");
            File.WriteAllBytes(outsidePath, [1]);

            Assert.Throws<UnauthorizedAccessException>(() =>
                _service.UpdateToMainMedia(platform, "LaunchBox", "image", outsidePath));
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Fact]
    public void UpdateToMainMedia_RejectsEmptySourceFiles()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            var sourceDirectory = AppPaths.GetMediaDirectory(platform, "LaunchBox", "image");
            Directory.CreateDirectory(sourceDirectory);
            var sourcePath = Path.Combine(sourceDirectory, "Game.png");
            File.WriteAllBytes(sourcePath, []);

            Assert.Throws<InvalidDataException>(() =>
                _service.UpdateToMainMedia(platform, "LaunchBox", "image", sourcePath));
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    private static string UniquePlatform() => $"main-media-test-{Guid.NewGuid():N}";

    private static void DeletePlatform(string platformRoot)
    {
        if (Directory.Exists(platformRoot))
            Directory.Delete(platformRoot, recursive: true);
    }
}
