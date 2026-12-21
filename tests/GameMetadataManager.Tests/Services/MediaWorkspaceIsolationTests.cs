using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class MediaWorkspaceIsolationTests
{
    [Fact]
    public void GetMediaDirectory_IsolatesProvidersForTheSameRomAndMediaCategory()
    {
        var screenScraper = AppPaths.GetMediaDirectory(
            "arcade", "ScreenScraper", "cover", "cps1");
        var launchBox = AppPaths.GetMediaDirectory(
            "arcade", "LaunchBox", "cover", "cps1");

        Assert.NotEqual(screenScraper, launchBox);
        Assert.EndsWith(
            Path.Combine("GameData", "arcade", "ScreenScraper", "covers", "cps1"),
            screenScraper);
        Assert.EndsWith(
            Path.Combine("GameData", "arcade", "LaunchBox", "covers", "cps1"),
            launchBox);
    }

    [Fact]
    public void GetMediaDirectory_IsolatesSameNamedRomsInDifferentRomSubdirectories()
    {
        var cps1 = AppPaths.GetMediaDirectory(
            "arcade", "ScreenScraper", "screenshot", "cps1");
        var cps2 = AppPaths.GetMediaDirectory(
            "arcade", "ScreenScraper", "screenshot", "cps2");

        Assert.NotEqual(cps1, cps2);
        Assert.EndsWith(
            Path.Combine("GameData", "arcade", "ScreenScraper", "screenshots", "cps1"),
            cps1);
        Assert.EndsWith(
            Path.Combine("GameData", "arcade", "ScreenScraper", "screenshots", "cps2"),
            cps2);
    }

    [Fact]
    public void GetMediaDirectory_SeparatesBothProviderAndRomSubdirectory()
    {
        var paths = new[]
        {
            AppPaths.GetMediaDirectory("arcade", "ScreenScraper", "cover", "cps1"),
            AppPaths.GetMediaDirectory("arcade", "ScreenScraper", "cover", "cps2"),
            AppPaths.GetMediaDirectory("arcade", "LaunchBox", "cover", "cps1"),
            AppPaths.GetMediaDirectory("arcade", "LaunchBox", "cover", "cps2")
        };

        Assert.Equal(paths.Length, paths.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void GetMediaDirectory_KeepsNestedRomDirectoryStructure()
    {
        var actual = AppPaths.GetMediaDirectory(
            "arcade", "ScreenScraper", "cover", "cps1/vertical");

        Assert.EndsWith(
            Path.Combine("GameData", "arcade", "ScreenScraper", "covers", "cps1", "vertical"),
            actual);
    }
}
