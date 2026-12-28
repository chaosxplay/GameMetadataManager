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
                item => item.PlatformId,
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
                item => item.PlatformId,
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
            var screenScraperNested = AppPaths.GetMediaDirectory(platform, "ScreenScraper", "image", "cps1");
            var launchBoxNested = AppPaths.GetMediaDirectory(platform, "LaunchBox", "image", "cps1");
            var screenScraperRoot = AppPaths.GetMediaDirectory(platform, "ScreenScraper", "image");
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
            Assert.Equal(Path.GetFullPath(screenScraperPath), game.Media["image"]);
        }
        finally
        {
            if (Directory.Exists(platformRoot))
                Directory.Delete(platformRoot, recursive: true);
        }
    }

    [Fact]
    public async Task MediaDiscovery_FindsExistingMediaInUnknownMixedWorkspaceWithoutGamePlatformId()
    {
        var storageFolder = "gmm-unknown-" + Guid.NewGuid().ToString("N");
        var platformRoot = AppPaths.GetPlatformDirectory(storageFolder);
        try
        {
            var mediaFolder = AppPaths.GetMediaDirectory(storageFolder, "ScreenScraper", "image", "ps");
            Directory.CreateDirectory(mediaFolder);
            var mediaPath = Path.Combine(mediaFolder, "Game.png");
            await File.WriteAllBytesAsync(mediaPath, [1, 2, 3]);

            var game = new GameMetadata
            {
                PlatformId = "",
                FileName = "Game.zip",
                RomPath = Path.Combine(Path.GetTempPath(), "roms", "ps", "Game.zip")
            };
            var service = new MediaDiscoveryService(
                _ => "",
                _ => storageFolder,
                _ => "ps",
                () => "Unknown",
                _ => { });

            var found = service.DiscoverGameMediaFiles(game);

            var item = Assert.Single(found);
            Assert.Equal("image", item.Key);
            Assert.Equal("ScreenScraper", item.Provider);
            Assert.Equal(mediaPath, item.Path);
            Assert.Equal(mediaPath, game.Media["image"]);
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
            var miximageFolder = AppPaths.GetMediaDirectory(platform, "ScreenScraper", "miximage", "cps1");
            var providerMiximageFolder = Path.Combine(AppPaths.GetProviderMediaRoot(platform, "LaunchBox"), "miximages", "cps1");
            Directory.CreateDirectory(boxFolder);
            Directory.CreateDirectory(mediaFolder);
            Directory.CreateDirectory(miximageFolder);
            Directory.CreateDirectory(providerMiximageFolder);
            var boxPath = Path.Combine(boxFolder, "Game.png");
            var mediaPath = Path.Combine(mediaFolder, "Game.png");
            var miximagePath = Path.Combine(miximageFolder, "Game.png");
            var providerMiximagePath = Path.Combine(providerMiximageFolder, "Game.png");
            await File.WriteAllBytesAsync(boxPath, [1]);
            await File.WriteAllBytesAsync(mediaPath, [2]);
            await File.WriteAllBytesAsync(miximagePath, [3]);
            await File.WriteAllBytesAsync(providerMiximagePath, [4]);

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
            Assert.Contains(found, item => item.Key == "miximage" && item.Provider == "ScreenScraper" &&
                Path.GetFullPath(item.Path) == Path.GetFullPath(miximagePath));
            Assert.Equal("miximage", MediaDiscoveryService.InferMediaKey(miximagePath));
            Assert.Equal("miximage", MediaDiscoveryService.InferMediaKey(miximagePath, "LaunchBox"));
            Assert.DoesNotContain(found, item => Path.GetFullPath(item.Path) == Path.GetFullPath(providerMiximagePath));
            Assert.Equal("media", MediaDiscoveryService.InferMediaKey(providerMiximagePath, "LaunchBox"));
            Assert.Equal("media", MediaDiscoveryService.InferMediaKey(providerMiximagePath, "LaunchBox", platformRoot));
            Assert.Equal("miximage", MediaDiscoveryService.InferMediaKey(miximagePath, "LaunchBox", platformRoot));
        }
        finally
        {
            if (Directory.Exists(platformRoot))
                Directory.Delete(platformRoot, recursive: true);
        }
    }

    [Theory]
    [InlineData("covers/Game.png", "image")]
    [InlineData("3dboxes/Game.png", "box3d")]
    [InlineData("screenshots/Game.png", "screenshot")]
    [InlineData("titlescreens/Game.png", "titlescreen")]
    [InlineData("marquees/Game.png", "wheel")]
    [InlineData("fanart/Game.png", "fanart")]
    [InlineData("videos/Game.mp4", "video")]
    [InlineData("manuals/Game.pdf", "manual")]
    [InlineData("Extras/ScreenScraper/steamgrid/Game.png", "steamgrid")]
    [InlineData("Extras/ScreenScraper/wheel-carbon/Game.png", "wheel-carbon")]
    [InlineData("Extras/ScreenScraper/wheel-steel/Game.png", "wheel-steel")]
    [InlineData("Extras/ScreenScraper/bezel/Game.png", "bezel-16-9")]
    [InlineData("Extras/ScreenScraper/support-texture/Game.png", "support-texture")]
    public void MediaDiscovery_InfersScreenScraperCategoriesFromCanonicalDirectories(
        string relativePath, string expectedKey)
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, relativePath.Replace('/', Path.DirectorySeparatorChar));

        Assert.Equal(expectedKey, MediaDiscoveryService.InferMediaKey(path, "ScreenScraper", temp.Path));
    }

    [Theory]
    [InlineData("TheGamesDB", "Extras/TheGamesDB/logos/Game.png", "logo")]
    [InlineData("LaunchBox", "Extras/LaunchBox/logos/Game.png", "wheel")]
    [InlineData("LaunchBox", "Extras/LaunchBox/marquees/Game.png", "marquee")]
    [InlineData("LaunchBox", "Extras/LaunchBox/banners/Game.png", "banner")]
    [InlineData("ArcadeDB", "Extras/ArcadeDB/marquees/Game.png", "marquee")]
    [InlineData("ArcadeDB", "Extras/ArcadeDB/fanart/Game.png", "fanart")]
    [InlineData("ArcadeDB", "Extras/ArcadeDB/decals/Game.png", "decal")]
    [InlineData("SteamGridDB", "Extras/SteamGridDB/grids/Game.png", "steamgrid")]
    [InlineData("SteamGridDB", "Extras/SteamGridDB/heroes/Game.png", "fanart")]
    [InlineData("SteamGridDB", "Extras/SteamGridDB/icons/Game.png", "icon")]
    public void MediaDiscovery_InfersProviderCategoriesFromConfiguredDirectories(
        string provider, string relativePath, string expectedKey)
    {
        using var temp = new TemporaryDirectory();
        var sourceRoot = Path.Combine(temp.Path, provider);
        var path = Path.Combine(sourceRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));

        Assert.Equal(expectedKey,
            MediaDiscoveryService.InferMediaKey(path, provider, sourceRoot));
    }

    [Fact]
    public async Task MediaDiscovery_RecognizesExtrasAsScreenScraperOwnedMedia()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            var extrasFolder = AppPaths.GetMediaDirectory(platform, "ScreenScraper", "wheel-carbon", "cps1");
            Directory.CreateDirectory(extrasFolder);
            var mediaPath = Path.Combine(extrasFolder, "Game.png");
            await File.WriteAllBytesAsync(mediaPath, [1, 2, 3]);

            var game = new GameMetadata
            {
                PlatformId = platform,
                FileName = "Game.zip",
                RomPath = Path.Combine(Path.GetTempPath(), "roms", "cps1", "Game.zip")
            };
            var service = new MediaDiscoveryService(
                item => item.PlatformId,
                item => item.PlatformId,
                _ => "cps1",
                () => "Unknown",
                _ => { });

            var found = service.DiscoverGameMediaFiles(game);

            var item = Assert.Single(found);
            Assert.Equal("wheel-carbon", item.Key);
            Assert.Equal("ScreenScraper", item.Provider);
            Assert.Equal(mediaPath, item.Path);
            Assert.Equal(mediaPath, game.Media["wheel-carbon"]);
        }
        finally
        {
            if (Directory.Exists(platformRoot))
                Directory.Delete(platformRoot, recursive: true);
        }
    }

    [Fact]
    public async Task MediaDiscovery_UsesCurrentProviderKeysWithoutLegacyNormalization()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        try
        {
            var decalFolder = AppPaths.GetMediaDirectory(platform, "ArcadeDB", "decal");
            var iconFolder = AppPaths.GetMediaDirectory(platform, "SteamGridDB", "icon");
            var gridFolder = AppPaths.GetMediaDirectory(platform, "SteamGridDB", "steamgrid");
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
            Assert.Equal(decalPath, game.Media["decal"]);
            Assert.Equal(iconPath, game.Media["icon"]);
            Assert.Equal(gridPath, game.Media["steamgrid"]);
            Assert.False(game.Media.ContainsKey("wheel"));
            Assert.False(game.Media.ContainsKey("marquee"));
            Assert.False(game.Media.ContainsKey("image"));
        }
        finally
        {
            if (Directory.Exists(platformRoot))
                Directory.Delete(platformRoot, recursive: true);
        }
    }

    [Theory]
    [InlineData("Extras/SteamGridDB/grids/cps1/Game.png", "cps1", true)]
    [InlineData("Extras/SteamGridDB/grids/cps2/Game.png", "cps1", false)]
    [InlineData("Extras/ScreenScraper/wheel-carbon/cps1/Game.png", "cps1", true)]
    [InlineData("Extras/LaunchBox/miximages/cps1/Game.png", "cps1", false)]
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
