using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class GameInfoAndMediaDiscoveryRegressionTests
{
    [Fact]
    public async Task GameInfoDiscovery_UsesExactRelativeRomPathAcrossProviderGamelists()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        Directory.CreateDirectory(Path.Combine(romRoot, "cps1"));
        var rootRom = Path.Combine(romRoot, "Game.zip");
        var nestedRom = Path.Combine(romRoot, "cps1", "Game.zip");
        await File.WriteAllBytesAsync(rootRom, [1]);
        await File.WriteAllBytesAsync(nestedRom, [2]);

        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            await WriteGamelistAsync(
                AppPaths.GetGamelistPath(platform, "ScreenScraper"),
                ("./Game.zip", "Root ScreenScraper title"),
                ("./cps1/Game.zip", "Nested ScreenScraper title"));
            await WriteGamelistAsync(
                AppPaths.GetGamelistPath(platform, "LaunchBox"),
                ("./Game.zip", "Root LaunchBox title"),
                ("./cps1/Game.zip", "Nested LaunchBox title"));

            var game = new GameMetadata
            {
                PlatformId = platform,
                FileName = "Game.zip",
                RomPath = nestedRom
            };
            var service = new GameInfoDiscoveryService(
                item => item.PlatformId,
                id => id,
                _ => { });

            var discovered = service.Discover(game, romRoot);

            Assert.Equal(2, discovered.Count);
            Assert.Contains("Nested ScreenScraper title", discovered["ScreenScraper"]);
            Assert.Contains("Nested LaunchBox title", discovered["LaunchBox"]);
            Assert.DoesNotContain("Root ScreenScraper title", discovered["ScreenScraper"]);
            Assert.DoesNotContain("Root LaunchBox title", discovered["LaunchBox"]);
        }
        finally
        {
            if (Directory.Exists(platformRoot))
                Directory.Delete(platformRoot, recursive: true);
        }
    }

    [Fact]
    public async Task GameInfoDiscovery_DoesNotTreatNameOnlyEntriesAsBasicMetadata()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        Directory.CreateDirectory(romRoot);
        var romPath = Path.Combine(romRoot, "NameOnly.zip");
        await File.WriteAllBytesAsync(romPath, [1]);

        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            var gamelist = AppPaths.GetGamelistPath(platform, "LaunchBox");
            Directory.CreateDirectory(Path.GetDirectoryName(gamelist)!);
            await File.WriteAllTextAsync(gamelist, """
                <gameList>
                  <game>
                    <path>./NameOnly.zip</path>
                    <name>Name only</name>
                    <image>./covers/NameOnly.png</image>
                  </game>
                </gameList>
                """);

            var game = new GameMetadata
            {
                PlatformId = platform,
                FileName = "NameOnly.zip",
                RomPath = romPath
            };
            var service = new GameInfoDiscoveryService(
                item => item.PlatformId,
                id => id,
                _ => { });

            Assert.Empty(service.Discover(game, romRoot));
        }
        finally
        {
            if (Directory.Exists(platformRoot))
                Directory.Delete(platformRoot, recursive: true);
        }
    }

    [Fact]
    public async Task MediaDiscovery_SeparatesProvidersAndSameNamedRomsInDifferentDirectories()
    {
        using var temp = new TemporaryDirectory();
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            var screenScraperNested = AppPaths.GetMediaDirectory(platform, "ScreenScraper", "cover", "cps1");
            var launchBoxNested = AppPaths.GetMediaDirectory(platform, "LaunchBox", "cover", "cps1");
            var screenScraperRoot = AppPaths.GetMediaDirectory(platform, "ScreenScraper", "cover");
            Directory.CreateDirectory(screenScraperNested);
            Directory.CreateDirectory(launchBoxNested);
            Directory.CreateDirectory(screenScraperRoot);

            var screenScraperPath = Path.Combine(screenScraperNested, "Game.png");
            var launchBoxPath = Path.Combine(launchBoxNested, "Game.jpg");
            var rootDuplicatePath = Path.Combine(screenScraperRoot, "Game.png");
            await File.WriteAllBytesAsync(screenScraperPath, [1]);
            await File.WriteAllBytesAsync(launchBoxPath, [2]);
            await File.WriteAllBytesAsync(rootDuplicatePath, [3]);

            var game = new GameMetadata
            {
                PlatformId = platform,
                FileName = "Game.zip",
                RomPath = Path.Combine(temp.Path, "roms", "cps1", "Game.zip")
            };
            var service = new MediaDiscoveryService(
                item => item.PlatformId,
                item => item.PlatformId,
                _ => "cps1",
                () => "Unknown",
                _ => { });

            var found = service.DiscoverGameMediaFiles(game);

            Assert.Equal(2, found.Count);
            Assert.Contains(found, item => item.Provider == "ScreenScraper" &&
                Path.GetFullPath(item.Path) == Path.GetFullPath(screenScraperPath));
            Assert.Contains(found, item => item.Provider == "LaunchBox" &&
                Path.GetFullPath(item.Path) == Path.GetFullPath(launchBoxPath));
            Assert.DoesNotContain(found, item =>
                Path.GetFullPath(item.Path) == Path.GetFullPath(rootDuplicatePath));
            Assert.Equal(Path.GetFullPath(screenScraperPath), game.Media["cover"]);
        }
        finally
        {
            if (Directory.Exists(platformRoot))
                Directory.Delete(platformRoot, recursive: true);
        }
    }

    [Fact]
    public async Task MediaDiscovery_RecognizesMiximageAssetsForNestedRomDirectories()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            var boxFolder = AppPaths.GetMediaDirectory(platform, "LaunchBox", "box3d", "cps1");
            var mediaFolder = AppPaths.GetMediaDirectory(platform, "LaunchBox", "physicalmedia", "cps1");
            var miximageFolder = AppPaths.GetMediaDirectory(platform, "LaunchBox", "miximage", "cps1");
            Directory.CreateDirectory(boxFolder);
            Directory.CreateDirectory(mediaFolder);
            Directory.CreateDirectory(miximageFolder);
            var boxPath = Path.Combine(boxFolder, "Game.png");
            var mediaPath = Path.Combine(mediaFolder, "Game.png");
            var miximagePath = Path.Combine(miximageFolder, "Game.png");
            await File.WriteAllBytesAsync(boxPath, [1]);
            await File.WriteAllBytesAsync(mediaPath, [2]);
            await File.WriteAllBytesAsync(miximagePath, [3]);

            var game = new GameMetadata
            {
                PlatformId = platform,
                FileName = "Game.zip",
                RomPath = Path.Combine("roms", "cps1", "Game.zip")
            };
            var service = new MediaDiscoveryService(
                item => item.PlatformId,
                item => item.PlatformId,
                _ => "cps1",
                () => "Unknown",
                _ => { });

            var found = service.DiscoverGameMediaFiles(game);

            Assert.Contains(found, item => item.Key == "box3d" && item.Provider == "LaunchBox" &&
                Path.GetFullPath(item.Path) == Path.GetFullPath(boxPath));
            Assert.Contains(found, item => item.Key == "physicalmedia" && item.Provider == "LaunchBox" &&
                Path.GetFullPath(item.Path) == Path.GetFullPath(mediaPath));
            Assert.Contains(found, item => item.Key == "miximage" && item.Provider == "LaunchBox" &&
                Path.GetFullPath(item.Path) == Path.GetFullPath(miximagePath));
            Assert.Equal("miximage", MediaDiscoveryService.InferMediaKey(miximagePath));
        }
        finally
        {
            if (Directory.Exists(platformRoot))
                Directory.Delete(platformRoot, recursive: true);
        }
    }

    [Theory]
    [InlineData("covers/Game.png", "cover")]
    [InlineData("3dboxes/Game.png", "box3d")]
    [InlineData("screenshots/Game.png", "screenshot")]
    [InlineData("titlescreens/Game.png", "titlescreen")]
    [InlineData("marquees/Game.png", "wheel")]
    [InlineData("fanart/Game.png", "fanart")]
    [InlineData("videos/Game.mp4", "video")]
    [InlineData("manuals/Game.pdf", "manual")]
    [InlineData("Extras/steamgrid/Game.png", "steamgrid")]
    [InlineData("Extras/wheel-carbon/Game-wheel-carbon.png", "wheel-carbon")]
    [InlineData("Extras/wheel-steel/Game-wheel-steel.png", "wheel-steel")]
    [InlineData("Extras/bezel/Game.png", "bezel-16-9")]
    [InlineData("Extras/support-texture/Game.png", "support-texture")]
    public void MediaDiscovery_InfersScreenScraperCategoriesFromCanonicalDirectories(
        string relativePath, string expectedKey)
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, relativePath.Replace('/', Path.DirectorySeparatorChar));

        Assert.Equal(expectedKey, MediaDiscoveryService.InferMediaKey(path, "ScreenScraper"));
    }

    [Theory]
    [InlineData("wheels/Game-wheel-carbon.png", "wheel-carbon")]
    [InlineData("wheels/Game-wheel-steel.png", "wheel-steel")]
    [InlineData("covers/Game-steamgrid.png", "steamgrid")]
    [InlineData("physicalmedia/Game-support-texture.png", "support-texture")]
    [InlineData("bezels/Game-bezel-16-9.png", "bezel-16-9")]
    [InlineData("bezels/Game-unknown-variant.png", "media")]
    [InlineData("bezels/Game-bezel-4-3.png", "media")]
    [InlineData("wheels/Game-logo.png", "logo")]
    [InlineData("marquees/Game-banner.png", "banner")]
    [InlineData("extras/Game-decal.png", "decal")]
    [InlineData("extras/Game-icon.png", "icon")]
    public void MediaDiscovery_InfersDistinctVariantsFromSharedFolders(
        string relativePath, string expectedKey)
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, relativePath.Replace('/', Path.DirectorySeparatorChar));

        Assert.Equal(expectedKey, MediaDiscoveryService.InferMediaKey(path));
    }

    [Theory]
    [InlineData("wheels/Game.png", "decal", "ArcadeDB")]
    [InlineData("marquees/Game.png", "icon", "SteamGridDB")]
    [InlineData("covers/Game.png", "steamgrid", "SteamGridDB")]
    public void MediaDiscovery_RecognizesLegacyProviderSpecificMediaFolders(
        string relativePath, string expectedKey, string provider)
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, relativePath.Replace('/', Path.DirectorySeparatorChar));

        Assert.Equal(expectedKey, MediaDiscoveryService.InferMediaKey(path, provider));
    }

    [Fact]
    public async Task MediaDiscovery_NormalizesLegacyArcadeDecalAndSteamGridIconReferences()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            var decalFolder = AppPaths.GetMediaDirectory(platform, "ArcadeDB", "wheel");
            var iconFolder = AppPaths.GetMediaDirectory(platform, "SteamGridDB", "marquee");
            var gridFolder = AppPaths.GetMediaDirectory(platform, "SteamGridDB", "image");
            Directory.CreateDirectory(decalFolder);
            Directory.CreateDirectory(iconFolder);
            Directory.CreateDirectory(gridFolder);
            var decalPath = Path.Combine(decalFolder, "Game.png");
            var iconPath = Path.Combine(iconFolder, "Game.png");
            var gridPath = Path.Combine(gridFolder, "Game.png");
            await File.WriteAllBytesAsync(decalPath, [1]);
            await File.WriteAllBytesAsync(iconPath, [2]);
            await File.WriteAllBytesAsync(gridPath, [3]);

            var game = new GameMetadata
            {
                PlatformId = platform,
                FileName = "Game.zip",
                RomPath = Path.Combine(Path.GetTempPath(), "Game.zip")
            };
            game.Media["wheel"] = decalPath;
            game.Media["marquee"] = iconPath;
            game.Media["image"] = gridPath;

            var service = new MediaDiscoveryService(
                item => item.PlatformId,
                item => item.PlatformId,
                _ => "",
                () => "Unknown",
                _ => { });
            var found = service.DiscoverGameMediaFiles(game);

            Assert.Contains(found, item => item.Key == "decal" && item.Provider == "ArcadeDB");
            Assert.Contains(found, item => item.Key == "icon" && item.Provider == "SteamGridDB");
            Assert.Contains(found, item => item.Key == "steamgrid" && item.Provider == "SteamGridDB");
            Assert.False(game.Media.ContainsKey("wheel"));
            Assert.False(game.Media.ContainsKey("marquee"));
            Assert.False(game.Media.ContainsKey("image"));
            Assert.Equal(decalPath, game.Media["decal"]);
            Assert.Equal(iconPath, game.Media["icon"]);
            Assert.Equal(gridPath, game.Media["steamgrid"]);
        }
        finally
        {
            if (Directory.Exists(platformRoot))
                Directory.Delete(platformRoot, recursive: true);
        }
    }

    [Theory]
    [InlineData("covers/Game.png", "cps1", false)]
    [InlineData("covers/cps1/Game.png", "cps1", true)]
    [InlineData("covers/cps2/Game.png", "cps1", false)]
    [InlineData("miximages/cps1/Game.png", "cps1", true)]
    [InlineData("miximages/Game.png", "cps1", false)]
    [InlineData("covers/Game.png", "", true)]
    public void MediaDiscovery_MatchesMediaToExpectedRomSubdirectory(
        string relativeMediaPath, string expectedRomDirectory, bool expected)
    {
        using var temp = new TemporaryDirectory();
        var platformRoot = Path.Combine(temp.Path, "GameData", "arcade");
        var mediaPath = Path.Combine(platformRoot,
            relativeMediaPath.Replace('/', Path.DirectorySeparatorChar));

        Assert.Equal(expected, MediaDiscoveryService.IsMediaPathForRomDirectory(
            mediaPath, platformRoot, expectedRomDirectory));
    }

    private static async Task WriteGamelistAsync(
        string path, params (string RomPath, string Name)[] entries)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var games = string.Join(Environment.NewLine, entries.Select(entry =>
            $"  <game><path>{entry.RomPath}</path><name>{entry.Name}</name><desc>Description</desc></game>"));
        await File.WriteAllTextAsync(path, $"<gameList>{Environment.NewLine}{games}{Environment.NewLine}</gameList>");
    }

    private static string UniquePlatform() => "test-discovery-" + Guid.NewGuid().ToString("N");

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "GMM-discovery-tests-" + Guid.NewGuid().ToString("N"));

        public TemporaryDirectory() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
    }
}
