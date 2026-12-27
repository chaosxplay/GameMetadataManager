using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class MainMediaDeleteServiceTests
{
    private readonly MainMediaDeleteService _service = new();

    [Fact]
    public void DeleteMediaFile_DeletesOnlySelectedScreenScraperMediaFile()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            var directory = AppPaths.GetMediaDirectory(platform, "ScreenScraper", "image", "cps1");
            Directory.CreateDirectory(directory);
            var selectedPath = Path.Combine(directory, "Game.png");
            var otherPath = Path.Combine(directory, "OtherGame.png");
            File.WriteAllBytes(selectedPath, [1, 2, 3]);
            File.WriteAllBytes(otherPath, [4, 5, 6]);

            _service.DeleteMediaFile(platform, "image", selectedPath, "cps1");

            Assert.False(File.Exists(selectedPath));
            Assert.True(File.Exists(otherPath));
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Fact]
    public void DeleteMediaFile_DeletesMiximageFromItsMainMediaDirectory()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            var directory = AppPaths.GetMediaDirectory(platform, "ScreenScraper", "miximage");
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, "Game.png");
            File.WriteAllBytes(path, [1, 2, 3]);

            _service.DeleteMediaFile(platform, "miximage", path);

            Assert.False(File.Exists(path));
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Fact]
    public void DeleteMediaFile_RejectsFileFromAnotherMainMediaCategory()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            var directory = AppPaths.GetMediaDirectory(platform, "ScreenScraper", "screenshot");
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, "Game.png");
            File.WriteAllBytes(path, [1]);

            Assert.Throws<UnauthorizedAccessException>(() =>
                _service.DeleteMediaFile(platform, "image", path));

            Assert.True(File.Exists(path));
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Fact]
    public void DeleteMediaFile_RejectsProviderSpecificMediaWorkspace()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            var directory = AppPaths.GetMediaDirectory(platform, "LaunchBox", "image");
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, "Game.png");
            File.WriteAllBytes(path, [1]);

            Assert.Throws<UnauthorizedAccessException>(() =>
                _service.DeleteMediaFile(platform, "image", path));

            Assert.True(File.Exists(path));
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Fact]
    public void DeleteMediaFile_RejectsPathOutsideMainMediaWorkspace()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        var outsideRoot = Path.Combine(Path.GetTempPath(), "GMM-main-media-delete-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(outsideRoot);
            var path = Path.Combine(outsideRoot, "Game.png");
            File.WriteAllBytes(path, [1]);

            Assert.Throws<UnauthorizedAccessException>(() =>
                _service.DeleteMediaFile(platform, "image", path));

            Assert.True(File.Exists(path));
        }
        finally
        {
            DeletePlatform(platformRoot);
            if (Directory.Exists(outsideRoot))
                Directory.Delete(outsideRoot, recursive: true);
        }
    }

    [Fact]
    public void DeleteMediaFile_RejectsUnknownScreenScraperCategory()
    {
        var platform = UniquePlatform();

        Assert.Throws<ArgumentException>(() =>
            _service.DeleteMediaFile(platform, "banner", Path.Combine(AppPaths.GetPlatformDirectory(platform), "banner.png")));
    }

    [Fact]
    public void DeleteMediaFile_ThrowsWhenSelectedFileDoesNotExist()
    {
        var platform = UniquePlatform();
        var directory = AppPaths.GetMediaDirectory(platform, "ScreenScraper", "image");

        Assert.Throws<FileNotFoundException>(() =>
            _service.DeleteMediaFile(platform, "image", Path.Combine(directory, "missing.png")));
    }

    private static string UniquePlatform() => "main-media-delete-test-" + Guid.NewGuid().ToString("N");

    private static void DeletePlatform(string path)
    {
        if (Directory.Exists(path))
            Directory.Delete(path, recursive: true);
    }
}
