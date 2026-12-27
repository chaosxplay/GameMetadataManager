using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class AppPathsTests
{
    [Fact]
    public void ProviderGamelistsUsePlatformRootOrExtrasWorkspace()
    {
        var platform = AppPaths.GetPlatformDirectory("arcade");
        var screenScraper = AppPaths.GetSourceDirectory("arcade", "ScreenScraper");
        var launchBox = AppPaths.GetSourceDirectory("arcade", "LaunchBox");

        Assert.Equal(platform, screenScraper);
        Assert.EndsWith(Path.Combine("GameData", "arcade"), screenScraper);
        Assert.EndsWith(Path.Combine("GameData", "arcade", "Extras", "LaunchBox"), launchBox);
        Assert.Equal(Path.Combine(platform, "gamelist.xml"),
            AppPaths.GetGamelistPath("arcade", "ScreenScraper"));
        Assert.Equal(Path.Combine(launchBox, "gamelist.xml"),
            AppPaths.GetGamelistPath("arcade", "LaunchBox"));
    }

    [Theory]
    [InlineData("image", "covers")]
    [InlineData("box3d", "3dboxes")]
    [InlineData("physicalmedia", "physicalmedia")]
    [InlineData("steamgrid", "Extras/ScreenScraper/steamgrid")]
    [InlineData("wheel-carbon", "Extras/ScreenScraper/wheel-carbon")]
    [InlineData("wheel-steel", "Extras/ScreenScraper/wheel-steel")]
    [InlineData("support-texture", "Extras/ScreenScraper/support-texture")]
    [InlineData("bezel-16-9", "Extras/ScreenScraper/bezel")]
    [InlineData("miximage", "miximages")]
    [InlineData("screenshot", "screenshots")]
    [InlineData("titlescreen", "titlescreens")]
    [InlineData("wheel", "marquees")]
    [InlineData("video", "videos")]
    [InlineData("manual", "manuals")]
    public void GetMediaDirectory_UsesCanonicalCategoryAndRomSubdirectory(string key, string expectedFolder)
    {
        var actual = AppPaths.GetMediaDirectory("arcade", key == "miximage" ? "ScreenScraper" : "ScreenScraper", key, "cps1");

        Assert.EndsWith(Path.Combine("GameData", "arcade", expectedFolder.Replace("/", Path.DirectorySeparatorChar.ToString()), "cps1"), actual);
    }

    [Theory]
    [InlineData("TheGamesDB", "image", "Extras/TheGamesDB/images")]
    [InlineData("TheGamesDB", "logo", "Extras/TheGamesDB/logos")]
    [InlineData("TheGamesDB", "banner", "Extras/TheGamesDB/banners")]
    [InlineData("LaunchBox", "box3d", "Extras/LaunchBox/3dboxes")]
    [InlineData("LaunchBox", "miximage", "miximages")]
    [InlineData("LaunchBox", "physicalmedia", "Extras/LaunchBox/physicalmedia")]
    [InlineData("LaunchBox", "screenshot", "Extras/LaunchBox/screenshots")]
    [InlineData("LaunchBox", "titlescreen", "Extras/LaunchBox/titlescreens")]
    [InlineData("LaunchBox", "wheel", "Extras/LaunchBox/logos")]
    [InlineData("LaunchBox", "marquee", "Extras/LaunchBox/marquees")]
    [InlineData("LaunchBox", "banner", "Extras/LaunchBox/banners")]
    [InlineData("ArcadeDB", "decal", "Extras/ArcadeDB/decals")]
    [InlineData("ArcadeDB", "marquee", "Extras/ArcadeDB/marquees")]
    [InlineData("ArcadeDB", "fanart", "Extras/ArcadeDB/fanart")]
    [InlineData("ArcadeDB", "video", "Extras/ArcadeDB/videos")]
    [InlineData("ArcadeDB", "manual", "Extras/ArcadeDB/manuals")]
    [InlineData("SteamGridDB", "steamgrid", "Extras/SteamGridDB/grids")]
    [InlineData("SteamGridDB", "icon", "Extras/SteamGridDB/icons")]
    [InlineData("SteamGridDB", "fanart", "Extras/SteamGridDB/heroes")]
    [InlineData("Steam", "image", "Extras/Steam/images")]
    [InlineData("GOG", "screenshot", "Extras/GOG/screenshots")]
    [InlineData("GameTDB", "image", "Extras/GameTDB/images")]
    public void GetMediaDirectory_UsesProviderSpecificCategoryDirectory(
        string provider, string key, string expectedFolder)
    {
        var actual = AppPaths.GetMediaDirectory("arcade", provider, key, "cps1");

        Assert.EndsWith(
            Path.Combine("GameData", "arcade", expectedFolder.Replace("/", Path.DirectorySeparatorChar.ToString()), "cps1"),
            actual);
    }

    [Fact]
    public void GetMediaSubdirectory_RejectsCategoriesNotDefinedForProvider()
    {
        Assert.Throws<ArgumentException>(() => AppPaths.GetMediaSubdirectory("overlay", "ScreenScraper"));
        Assert.Throws<ArgumentException>(() => AppPaths.GetMediaSubdirectory("flyer", "ScreenScraper"));
        Assert.Throws<ArgumentException>(() => AppPaths.GetMediaSubdirectory("icon", "ArcadeDB"));
    }

    [Fact]
    public void AppendRomRelativeDirectory_NormalizesWindowsAndUnixSeparators()
    {
        var baseDirectory = Path.Combine(Path.GetTempPath(), "GMM", "GameData", "arcade", "covers");

        var windowsStyle = AppPaths.AppendRomRelativeDirectory(baseDirectory, @"cps1\GameB");
        var unixStyle = AppPaths.AppendRomRelativeDirectory(baseDirectory, "cps1/GameB");

        Assert.Equal(Path.GetFullPath(Path.Combine(baseDirectory, "cps1", "GameB")), windowsStyle);
        Assert.Equal(windowsStyle, unixStyle);
    }

    [Theory]
    [InlineData("../outside")]
    [InlineData("cps1/../../outside")]
    [InlineData(@"cps1\..\..\outside")]
    public void AppendRomRelativeDirectory_RejectsTraversalSegments(string relativeDirectory)
    {
        var baseDirectory = Path.Combine(Path.GetTempPath(), "GMM", "covers");

        Assert.Throws<ArgumentException>(() =>
            AppPaths.AppendRomRelativeDirectory(baseDirectory, relativeDirectory));
    }

    [Fact]
    public void AppendRomRelativeDirectory_RejectsRootedPath()
    {
        var baseDirectory = Path.Combine(Path.GetTempPath(), "GMM", "covers");
        var rootedPath = Path.GetPathRoot(baseDirectory)!;

        Assert.Throws<ArgumentException>(() =>
            AppPaths.AppendRomRelativeDirectory(baseDirectory, rootedPath));
    }

    [Fact]
    public void AppendRomRelativeDirectory_UsesBaseForEmptySubdirectory()
    {
        var baseDirectory = Path.Combine(Path.GetTempPath(), "GMM", "covers");

        Assert.Equal(Path.GetFullPath(baseDirectory),
            AppPaths.AppendRomRelativeDirectory(baseDirectory, null));
        Assert.Equal(Path.GetFullPath(baseDirectory),
            AppPaths.AppendRomRelativeDirectory(baseDirectory, " "));
    }
    [Theory]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData(" . ")]
    [InlineData(" .. ")]
    public void GetPlatformDirectory_RejectsDotPathSegments(string platformId)
    {
        Assert.Throws<ArgumentException>(() => AppPaths.GetPlatformDirectory(platformId));
    }

    [Theory]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData(" . ")]
    [InlineData(" .. ")]
    public void GetSourceDirectory_RejectsDotPathSegments(string sourceName)
    {
        Assert.Throws<ArgumentException>(() => AppPaths.GetSourceDirectory("arcade", sourceName));
    }


}
