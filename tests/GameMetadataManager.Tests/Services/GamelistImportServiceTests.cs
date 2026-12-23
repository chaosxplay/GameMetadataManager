using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class GamelistImportServiceTests
{
    [Fact]
    public async Task LoadPreservingRuntimeStateAsync_RestoresRuntimeStateByExactRomPath()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        Directory.CreateDirectory(Path.Combine(romRoot, "cps1"));
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        await File.WriteAllTextAsync(xmlPath, """
            <gameList>
              <game><path>./Game.zip</path><name>Root game</name></game>
              <game><path>./cps1/Game.zip</path><name>Nested game</name></game>
            </gameList>
            """);

        var rootGame = new GameMetadata
        {
            RomPath = Path.Combine(romRoot, "Game.zip"),
            PlatformId = "arcade",
            ScreenScraperGameId = "root-game-id",
            ScreenScraperSystemId = "root-system-id",
            Source = "ScreenScraper"
        };
        var nestedGame = new GameMetadata
        {
            RomPath = Path.Combine(romRoot, "cps1", "Game.zip"),
            PlatformId = "arcade",
            ScreenScraperGameId = "nested-game-id",
            ScreenScraperSystemId = "nested-system-id",
            Source = "LaunchBox"
        };

        var loaded = await new GamelistImportService(new GamelistXmlStore())
            .LoadPreservingRuntimeStateAsync(xmlPath, [rootGame, nestedGame], romRoot);

        Assert.Equal(2, loaded.Count);
        Assert.Equal("Root game", loaded[0].Name);
        Assert.Equal("root-game-id", loaded[0].ScreenScraperGameId);
        Assert.Equal("root-system-id", loaded[0].ScreenScraperSystemId);
        Assert.Equal("arcade", loaded[0].PlatformId);
        Assert.Equal("ScreenScraper", loaded[0].Source);

        Assert.Equal("Nested game", loaded[1].Name);
        Assert.Equal("nested-game-id", loaded[1].ScreenScraperGameId);
        Assert.Equal("nested-system-id", loaded[1].ScreenScraperSystemId);
        Assert.Equal("arcade", loaded[1].PlatformId);
        Assert.Equal("LaunchBox", loaded[1].Source);
    }

    [Fact]
    public async Task LoadPreservingRuntimeStateAsync_DoesNotReuseStateForSameNamedRomInAnotherDirectory()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        Directory.CreateDirectory(Path.Combine(romRoot, "cps2"));
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        await File.WriteAllTextAsync(xmlPath, """
            <gameList>
              <game><path>./cps2/Game.zip</path><name>CPS2 game</name></game>
            </gameList>
            """);

        var rootGame = new GameMetadata
        {
            RomPath = Path.Combine(romRoot, "Game.zip"),
            PlatformId = "root-platform",
            ScreenScraperGameId = "wrong-game-id",
            ScreenScraperSystemId = "wrong-system-id",
            Source = "WrongProvider"
        };

        var loaded = await new GamelistImportService(new GamelistXmlStore())
            .LoadPreservingRuntimeStateAsync(xmlPath, [rootGame], romRoot);

        var game = Assert.Single(loaded);
        Assert.Equal("CPS2 game", game.Name);
        Assert.Equal("unknown", game.PlatformId);
        Assert.Equal("", game.ScreenScraperGameId);
        Assert.Equal("", game.ScreenScraperSystemId);
        Assert.Equal("", game.Source);
    }

    [Fact]
    public async Task LoadPreservingRuntimeStateAsync_DoesNotRestoreStateWhenCurrentRomPathIsAmbiguous()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        Directory.CreateDirectory(romRoot);
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        await File.WriteAllTextAsync(xmlPath, """
            <gameList>
              <game><path>./Game.zip</path><name>Imported game</name></game>
            </gameList>
            """);

        var romPath = Path.Combine(romRoot, "Game.zip");
        var first = new GameMetadata
        {
            RomPath = romPath,
            PlatformId = "platform-one",
            ScreenScraperGameId = "game-one",
            ScreenScraperSystemId = "system-one",
            Source = "ProviderOne"
        };
        var second = new GameMetadata
        {
            RomPath = romPath,
            PlatformId = "platform-two",
            ScreenScraperGameId = "game-two",
            ScreenScraperSystemId = "system-two",
            Source = "ProviderTwo"
        };

        var loaded = await new GamelistImportService(new GamelistXmlStore())
            .LoadPreservingRuntimeStateAsync(xmlPath, [first, second], romRoot);

        var game = Assert.Single(loaded);
        Assert.Equal("Imported game", game.Name);
        Assert.Equal("unknown", game.PlatformId);
        Assert.Equal("", game.ScreenScraperGameId);
        Assert.Equal("", game.ScreenScraperSystemId);
        Assert.Equal("", game.Source);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "GMM-gamelist-import-tests-" + Guid.NewGuid().ToString("N"));

        public TemporaryDirectory() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
    }
}
