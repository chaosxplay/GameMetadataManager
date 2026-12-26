using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class AppPathsTests
{
    [Fact]
    public void SourceDirectories_AreIsolatedByPlatformAndProvider()
    {
        var screenScraper = AppPaths.GetSourceDirectory("arcade", "ScreenScraper");
        var launchBox = AppPaths.GetSourceDirectory("arcade", "LaunchBox");
        var otherPlatform = AppPaths.GetSourceDirectory("cps1", "ScreenScraper");

        Assert.NotEqual(screenScraper, launchBox);
        Assert.NotEqual(screenScraper, otherPlatform);
        Assert.EndsWith(Path.Combine("GameData", "arcade", "ScreenScraper"), screenScraper);
        Assert.Equal(Path.Combine(screenScraper, "gamelist.xml"),
            AppPaths.GetGamelistPath("arcade", "ScreenScraper"));
        Assert.Equal(Path.Combine(launchBox, "gamelist.xml"),
            AppPaths.GetGamelistPath("arcade", "LaunchBox"));
    }

    [Theory]
    [InlineData("image", "covers")]
    [InlineData("cover", "covers")]
    [InlineData("box3d", "3dboxes")]
    [InlineData("physicalmedia", "physicalmedia")]
    [InlineData("support-2d", "physicalmedia")]
    [InlineData("support-texture", "physicalmedia")]
    [InlineData("flyer", "fanart")]
    [InlineData("wheel-hd", "wheels")]
    [InlineData("wheel-tarcisios", "wheels")]
    [InlineData("steamgrid", "covers")]
    [InlineData("overlay", "bezels")]
    [InlineData("logo", "wheels")]
    [InlineData("banner", "marquees")]
    [InlineData("decal", "extras")]
    [InlineData("icon", "extras")]
    [InlineData("miximage", "miximages")]
    [InlineData("screenshot", "screenshots")]
    [InlineData("titlescreen", "titlescreens")]
    [InlineData("marquee", "marquees")]
    [InlineData("bezel-16-9", "bezels")]
    [InlineData("video", "videos")]
    [InlineData("manual", "manuals")]
    public void GetMediaDirectory_UsesCanonicalCategoryAndRomSubdirectory(string key, string expectedFolder)
    {
        var actual = AppPaths.GetMediaDirectory("arcade", "ScreenScraper", key, "cps1");

        Assert.EndsWith(Path.Combine("GameData", "arcade", "ScreenScraper", expectedFolder, "cps1"), actual);
    }

    [Fact]
    public void AppendRomRelativeDirectory_NormalizesWindowsAndUnixSeparators()
    {
        var baseDirectory = Path.Combine(Path.GetTempPath(), "GMM", "GameData", "arcade", "ScreenScraper", "covers");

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
