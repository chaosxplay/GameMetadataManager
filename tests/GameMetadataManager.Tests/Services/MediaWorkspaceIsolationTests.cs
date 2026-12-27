using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class MediaWorkspaceIsolationTests
{
    [Fact]
    public void GetSourceDirectory_StoresNonScreenScraperGamelistInsideExtras()
    {
        var platform = AppPaths.GetPlatformDirectory("arcade");
        var launchBox = AppPaths.GetSourceDirectory("arcade", "LaunchBox");

        Assert.Equal(Path.Combine(platform, "Extras", "LaunchBox"), launchBox);
        Assert.Equal(Path.Combine(platform, "Extras", "LaunchBox", "gamelist.xml"),
            AppPaths.GetGamelistPath("arcade", "LaunchBox"));
        Assert.False(Directory.Exists(Path.Combine(platform, "LaunchBox")));
    }

    [Fact]
    public void GetMediaDirectory_UsesOneMainMiximageDirectoryForEveryProvider()
    {
        var main = AppPaths.GetMediaDirectory("arcade", "ScreenScraper", "miximage", "cps1");
        var provider = AppPaths.GetMediaDirectory("arcade", "LaunchBox", "miximage", "cps1");

        Assert.Equal(main, provider);
        Assert.EndsWith(Path.Combine("GameData", "arcade", "miximages", "cps1"), main);
    }

    [Fact]
    public void GetMediaDirectory_IsolatesProvidersForTheSameRomAndMediaCategory()
    {
        var screenScraper = AppPaths.GetMediaDirectory(
            "arcade", "ScreenScraper", "image", "cps1");
        var launchBox = AppPaths.GetMediaDirectory(
            "arcade", "LaunchBox", "image", "cps1");

        Assert.NotEqual(screenScraper, launchBox);
        Assert.EndsWith(
            Path.Combine("GameData", "arcade", "covers", "cps1"),
            screenScraper);
        Assert.EndsWith(
            Path.Combine("GameData", "arcade", "Extras", "LaunchBox", "images", "cps1"),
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
            Path.Combine("GameData", "arcade", "screenshots", "cps1"),
            cps1);
        Assert.EndsWith(
            Path.Combine("GameData", "arcade", "screenshots", "cps2"),
            cps2);
    }

    [Fact]
    public void GetMediaDirectory_SeparatesBothProviderAndRomSubdirectory()
    {
        var paths = new[]
        {
            AppPaths.GetMediaDirectory("arcade", "ScreenScraper", "image", "cps1"),
            AppPaths.GetMediaDirectory("arcade", "ScreenScraper", "image", "cps2"),
            AppPaths.GetMediaDirectory("arcade", "LaunchBox", "image", "cps1"),
            AppPaths.GetMediaDirectory("arcade", "LaunchBox", "image", "cps2")
        };

        Assert.Equal(paths.Length, paths.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void GetMediaDirectory_KeepsNestedRomDirectoryStructure()
    {
        var actual = AppPaths.GetMediaDirectory(
            "arcade", "ScreenScraper", "image", "cps1/vertical");

        Assert.EndsWith(
            Path.Combine("GameData", "arcade", "covers", "cps1", "vertical"),
            actual);
    }
}
