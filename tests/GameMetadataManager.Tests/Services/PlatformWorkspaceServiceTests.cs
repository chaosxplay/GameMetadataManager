using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class PlatformWorkspaceServiceTests
{
    [Fact]
    public async Task LoadExistingGamelistAsync_ReconnectsScannedRomAndRuntimeProviderState()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        var nestedFolder = Directory.CreateDirectory(Path.Combine(romRoot, "cps1")).FullName;
        var scannedRomPath = Path.Combine(nestedFolder, "Game.zip");
        await File.WriteAllBytesAsync(scannedRomPath, [1, 2, 3, 4]);
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        await File.WriteAllTextAsync(xmlPath, """
            <gameList>
              <game><path>./cps1/Game.zip</path><name>Arcade title</name></game>
            </gameList>
            """);

        var scanned = new GameMetadata
        {
            RomPath = scannedRomPath,
            FileName = "Game.zip",
            FileSizeBytes = 4,
            PlatformId = "arcade",
            ScreenScraperGameId = "game-id",
            ScreenScraperSystemId = "system-id",
            Source = "ScreenScraper"
        };

        var loaded = await CreateService().LoadExistingGamelistAsync(
            xmlPath, [scanned], "arcade", romRoot);

        var game = Assert.Single(loaded);
        Assert.Equal("Arcade title", game.Name);
        Assert.Equal(Path.GetFullPath(scannedRomPath), game.RomPath);
        Assert.Equal("Game.zip", game.FileName);
        Assert.Equal(4, game.FileSizeBytes);
        Assert.Equal("arcade", game.PlatformId);
        Assert.Equal("game-id", game.ScreenScraperGameId);
        Assert.Equal("system-id", game.ScreenScraperSystemId);
        Assert.Equal("ScreenScraper", game.Source);
    }

    [Fact]
    public async Task LoadExistingGamelistAsync_AppliesPlatformToEntriesWithoutScannedMatch()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Directory.CreateDirectory(Path.Combine(temp.Path, "roms")).FullName;
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        await File.WriteAllTextAsync(xmlPath, """
            <gameList>
              <game><path>./Missing.zip</path><name>Unscanned title</name></game>
            </gameList>
            """);

        var loaded = await CreateService().LoadExistingGamelistAsync(
            xmlPath, [], "fc", romRoot);

        var game = Assert.Single(loaded);
        Assert.Equal("Unscanned title", game.Name);
        Assert.Equal(Path.GetFullPath(Path.Combine(romRoot, "Missing.zip")), game.RomPath);
        Assert.Equal("fc", game.PlatformId);
        Assert.Equal("", game.ScreenScraperGameId);
        Assert.Equal("", game.ScreenScraperSystemId);
        Assert.Equal("", game.Source);
    }

    [Fact]
    public async Task LoadExistingGamelistAsync_DoesNotReconnectAmbiguousScannedRomPaths()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Directory.CreateDirectory(Path.Combine(temp.Path, "roms")).FullName;
        var romPath = Path.Combine(romRoot, "Game.zip");
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        await File.WriteAllTextAsync(xmlPath, """
            <gameList>
              <game><path>./Game.zip</path><name>Imported title</name></game>
            </gameList>
            """);

        var first = new GameMetadata
        {
            RomPath = romPath,
            FileName = "Game.zip",
            ScreenScraperGameId = "first-id",
            Source = "ProviderOne"
        };
        var second = new GameMetadata
        {
            RomPath = romPath,
            FileName = "Game.zip",
            ScreenScraperGameId = "second-id",
            Source = "ProviderTwo"
        };

        var loaded = await CreateService().LoadExistingGamelistAsync(
            xmlPath, [first, second], "ps", romRoot);

        var game = Assert.Single(loaded);
        Assert.Equal("Imported title", game.Name);
        Assert.Equal("ps", game.PlatformId);
        Assert.Equal("", game.ScreenScraperGameId);
        Assert.Equal("", game.Source);
    }

    [Fact]
    public async Task LoadExistingGamelistAsync_PropagatesCancellation()
    {
        using var temp = new TemporaryDirectory();
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        await File.WriteAllTextAsync(xmlPath, "<gameList />");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CreateService().LoadExistingGamelistAsync(
                xmlPath, [], "fc", temp.Path, cancellation.Token));
    }

    [Fact]
    public async Task LoadExistingGamelistAsync_RejectsInvalidArguments()
    {
        using var temp = new TemporaryDirectory();
        var service = CreateService();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.LoadExistingGamelistAsync(" ", [], "fc", temp.Path));
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            service.LoadExistingGamelistAsync("gamelist.xml", null!, "fc", temp.Path));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.LoadExistingGamelistAsync("gamelist.xml", [], " ", temp.Path));
    }

    [Fact]
    public void Constructor_RejectsNullXmlStore()
    {
        Assert.Throws<ArgumentNullException>(() => new PlatformWorkspaceService(null!));
    }

    private static PlatformWorkspaceService CreateService() =>
        new(new GamelistXmlStore());

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "GMM-platform-workspace-tests-" + Guid.NewGuid().ToString("N"));

        public TemporaryDirectory() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
    }
}
