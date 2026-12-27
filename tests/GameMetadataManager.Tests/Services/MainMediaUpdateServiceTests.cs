using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class MainMediaUpdateServiceTests
{
    private readonly MainMediaUpdateService _service = new();

    [Fact]
    public async Task UpdateToMainMedia_CopiesProviderMediaToMappedScreenScraperDirectory()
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

            var result = await _service.UpdateToMainMediaAsync(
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
    public async Task UpdateToMainMedia_ReplacesSameNamedMainFileAndPreservesSource()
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

            var result = await _service.UpdateToMainMediaAsync(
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
    public async Task UpdateToMainMedia_AddsDifferentFileWithoutRemovingExistingMainMedia()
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

            var result = await _service.UpdateToMainMediaAsync(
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
    public async Task UpdateToMainMedia_RejectsCategoriesWithoutMainMapping(string provider, string key)
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                _service.UpdateToMainMediaAsync(platform, provider, key, Path.Combine(platformRoot, "unused.png")));
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Theory]
    [InlineData("LaunchBox", "physicalmedia")]
    [InlineData("ArcadeDB", "fanart")]
    public async Task UpdateToMainMedia_RejectsCategoriesRequiringClassification(string provider, string key)
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                _service.UpdateToMainMediaAsync(platform, provider, key, Path.Combine(platformRoot, "unused.png")));
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Fact]
    public async Task UpdateToMainMedia_CopiesLaunchBoxPhysicalMediaToMainPhysicalMediaDirectory()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            var sourceDirectory = AppPaths.GetMediaDirectory(platform, "LaunchBox", "physicalmedia", "cps1");
            Directory.CreateDirectory(sourceDirectory);
            var sourcePath = Path.Combine(sourceDirectory, "Game.png");
            var payload = new byte[] { 5, 6, 7, 8 };
            File.WriteAllBytes(sourcePath, payload);

            var result = await _service.UpdateToMainMediaAsync(
                platform, "LaunchBox", "physicalmedia", sourcePath, "cps1");

            var expectedPath = Path.Combine(
                AppPaths.GetMediaDirectory(platform, "ScreenScraper", "physicalmedia", "cps1"),
                "Game.png");
            Assert.Equal("physicalmedia", result.MainMediaKey);
            Assert.Equal(Path.GetFullPath(expectedPath), Path.GetFullPath(result.DestinationPath));
            Assert.Equal(payload, File.ReadAllBytes(result.DestinationPath));
            Assert.Equal(payload, File.ReadAllBytes(sourcePath));
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Fact]
    public async Task UpdateToMainMedia_RejectsFilesOutsideProviderMediaWorkspace()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            Directory.CreateDirectory(Path.Combine(platformRoot, "covers"));
            var outsidePath = Path.Combine(platformRoot, "covers", "Game.png");
            File.WriteAllBytes(outsidePath, [1]);

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                _service.UpdateToMainMediaAsync(platform, "LaunchBox", "image", outsidePath));
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Fact]
    public async Task UpdateToMainMedia_RejectsEmptySourceFiles()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            var sourceDirectory = AppPaths.GetMediaDirectory(platform, "LaunchBox", "image");
            Directory.CreateDirectory(sourceDirectory);
            var sourcePath = Path.Combine(sourceDirectory, "Game.png");
            File.WriteAllBytes(sourcePath, []);

            await Assert.ThrowsAsync<InvalidDataException>(() =>
                _service.UpdateToMainMediaAsync(platform, "LaunchBox", "image", sourcePath));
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
