using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class MainMetadataCoverageServiceTests
{
    private const string PlatformId = "3do";

    [Fact]
    public async Task GetMissingRomPathsAsync_UsesOnlyBasicMetadataFromScreenScraperMainGamelist()
    {
        using var temp = new TemporaryDirectory();
        var platformRoot = AppPaths.GetPlatformDirectory(PlatformId);
        try
        {
            var romRoot = Path.Combine(temp.Path, "roms");
            var gameA = CreateGame(romRoot, "cps1", "GameA.zip");
            var gameB = CreateGame(romRoot, "cps1", "GameB.zip");
            var gameC = CreateGame(romRoot, "cps2", "GameC.zip");
            var mainPath = AppPaths.GetGamelistPath(PlatformId, "ScreenScraper");
            var otherProviderPath = AppPaths.GetGamelistPath(PlatformId, "LaunchBox");
            Directory.CreateDirectory(Path.GetDirectoryName(mainPath)!);
            Directory.CreateDirectory(Path.GetDirectoryName(otherProviderPath)!);
            await File.WriteAllTextAsync(mainPath,
                "<gameList>" +
                "<game><path>./cps1/GameA.zip</path><desc>Matched by ScreenScraper</desc></game>" +
                "<game><path>./cps1/GameB.zip</path><name>Only a name, no basic metadata</name></game>" +
                "<game><path>./cps2/GameC.zip</path><publisher>Publisher data</publisher></game>" +
                "</gameList>");
            await File.WriteAllTextAsync(otherProviderPath,
                "<gameList><game><path>./cps1/GameB.zip</path><desc>Secondary provider only</desc></game></gameList>");

            var missing = await new MainMetadataCoverageService(new GamelistXmlStore())
                .GetMissingRomPathsAsync([gameA, gameB, gameC], PlatformId, romRoot);

            Assert.Equal(new[] { Path.GetFullPath(gameB.RomPath) }, missing);
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Fact]
    public async Task GetMissingRomPathsAsync_MarksAllScannedRomsWhenMainGamelistDoesNotExist()
    {
        using var temp = new TemporaryDirectory();
        var platformRoot = AppPaths.GetPlatformDirectory(PlatformId);
        try
        {
            var romRoot = Path.Combine(temp.Path, "roms");
            var gameA = CreateGame(romRoot, "GameA.zip");
            var gameB = CreateGame(romRoot, "subfolder", "GameB.zip");

            var missing = await new MainMetadataCoverageService(new GamelistXmlStore())
                .GetMissingRomPathsAsync([gameA, gameB], PlatformId, romRoot);

            Assert.Equal(
                new[] { Path.GetFullPath(gameA.RomPath), Path.GetFullPath(gameB.RomPath) }
                    .ToHashSet(StringComparer.OrdinalIgnoreCase),
                missing);
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Fact]
    public async Task GetMissingRomPathsAsync_UsesFullRomPathsForSameNamedGamesInDifferentFolders()
    {
        using var temp = new TemporaryDirectory();
        var platformRoot = AppPaths.GetPlatformDirectory(PlatformId);
        try
        {
            var romRoot = Path.Combine(temp.Path, "roms");
            var gameA = CreateGame(romRoot, "cps1", "Game.zip");
            var gameB = CreateGame(romRoot, "cps2", "Game.zip");
            var mainPath = AppPaths.GetGamelistPath(PlatformId, "ScreenScraper");
            Directory.CreateDirectory(Path.GetDirectoryName(mainPath)!);
            await File.WriteAllTextAsync(mainPath,
                "<gameList><game><path>./cps1/Game.zip</path><desc>Matched</desc></game></gameList>");

            var missing = await new MainMetadataCoverageService(new GamelistXmlStore())
                .GetMissingRomPathsAsync([gameA, gameB], PlatformId, romRoot);

            Assert.Equal(new[] { Path.GetFullPath(gameB.RomPath) }, missing);
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Fact]
    public async Task GetMissingRomPathsAsync_UsesExplicitArcadeStorageFolderOverride()
    {
        using var temp = new TemporaryDirectory();
        var storageFolder = "cps1-coverage-" + Guid.NewGuid().ToString("N");
        var platformRoot = AppPaths.GetPlatformDirectory(storageFolder);
        try
        {
            var romRoot = Path.Combine(temp.Path, "roms");
            var gameA = CreateGame(romRoot, "cps1", "GameA.zip");
            var gameB = CreateGame(romRoot, "mame", "GameB.zip");
            var mainPath = AppPaths.GetGamelistPath(storageFolder, "ScreenScraper");
            Directory.CreateDirectory(Path.GetDirectoryName(mainPath)!);
            await File.WriteAllTextAsync(mainPath,
                "<gameList><game><path>./cps1/GameA.zip</path><desc>Matched</desc></game></gameList>");

            var missing = await new MainMetadataCoverageService(new GamelistXmlStore())
                .GetMissingRomPathsAsync(
                    [gameA, gameB], "arcade", romRoot,
                    gameDataFolderNameOverride: storageFolder);

            Assert.Equal(new[] { Path.GetFullPath(gameB.RomPath) }, missing);
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Fact]
    public async Task GetMissingRomPathsForStorageFolderAsync_KeepsWarningsForUnmatchedGamesAcrossMixedPlatforms()
    {
        using var temp = new TemporaryDirectory();
        var storageFolder = "mixed-coverage-" + Guid.NewGuid().ToString("N");
        var platformRoot = AppPaths.GetPlatformDirectory(storageFolder);
        try
        {
            var romRoot = Path.Combine(temp.Path, "roms");
            var matchedPs = CreateGame(romRoot, "ps", "Matched.bin");
            var unmatchedPs = CreateGame(romRoot, "ps", "Unmatched.bin");
            var unmatchedSaturn = CreateGame(romRoot, "saturn", "Unmatched.cue");
            matchedPs.PlatformId = "ps";
            unmatchedPs.PlatformId = "ps";
            unmatchedSaturn.PlatformId = "saturn";

            var mainPath = AppPaths.GetGamelistPath(storageFolder, "ScreenScraper");
            Directory.CreateDirectory(Path.GetDirectoryName(mainPath)!);
            await File.WriteAllTextAsync(mainPath,
                "<gameList><game><path>./ps/Matched.bin</path><desc>Matched metadata</desc></game></gameList>");

            var missing = await new MainMetadataCoverageService(new GamelistXmlStore())
                .GetMissingRomPathsForStorageFolderAsync(
                    [matchedPs, unmatchedPs, unmatchedSaturn], romRoot, storageFolder);

            Assert.Equal(
                new[]
                {
                    Path.GetFullPath(unmatchedPs.RomPath),
                    Path.GetFullPath(unmatchedSaturn.RomPath)
                }.ToHashSet(StringComparer.OrdinalIgnoreCase),
                missing);
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Fact]
    public async Task GetMissingRomPathsAsync_DoesNotMarkGamesMissingWhenMainGamelistCannotBeRead()
    {
        using var temp = new TemporaryDirectory();
        var platformRoot = AppPaths.GetPlatformDirectory(PlatformId);
        try
        {
            var romRoot = Path.Combine(temp.Path, "roms");
            var game = CreateGame(romRoot, "Game.zip");
            var mainPath = AppPaths.GetGamelistPath(PlatformId, "ScreenScraper");
            Directory.CreateDirectory(Path.GetDirectoryName(mainPath)!);
            await File.WriteAllTextAsync(mainPath, "<gameList><game><path>./Game.zip</gameList>");

            var logs = new List<string>();
            var missing = await new MainMetadataCoverageService(
                    new GamelistXmlStore(), logs.Add)
                .GetMissingRomPathsAsync([game], PlatformId, romRoot);

            Assert.Empty(missing);
            Assert.Contains(logs, message => message.Contains(
                "Unable to read ScreenScraper main gamelist", StringComparison.Ordinal));
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    private static GameMetadata CreateGame(string romRoot, params string[] parts)
    {
        var path = Path.Combine([romRoot, .. parts]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, []);
        return new GameMetadata
        {
            FileName = Path.GetFileName(path),
            RomPath = path,
            PlatformId = PlatformId
        };
    }

    private static void DeletePlatform(string path)
    {
        if (Directory.Exists(path))
            Directory.Delete(path, recursive: true);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "GMM.Tests", Guid.NewGuid().ToString("N"));

        public TemporaryDirectory() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
    }
}
