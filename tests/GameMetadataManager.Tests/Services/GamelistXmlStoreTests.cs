using Xunit;
using System.Xml.Linq;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;

namespace GameMetadataManager.Tests.Services;

public sealed class GamelistXmlStoreTests
{
    [Fact]
    public async Task ExportAndLoad_PreservesRomSubdirectoryPath()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        var romPath = Path.Combine(romRoot, "cps1", "GameB.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(romPath)!);

        var xmlPath = Path.Combine(temp.Path, "GameData", "gamelist.xml");
        var game = new GameMetadata
        {
            RomPath = romPath,
            FileName = "GameB.zip",
            Name = "Game B"
        };

        var store = new GamelistXmlStore();
        await store.ExportAsync(xmlPath, [game], romRootPath: romRoot);

        var document = XDocument.Load(xmlPath);
        Assert.Equal("./cps1/GameB.zip",
            document.Root!.Element("game")!.Element("path")!.Value);

        var loaded = await store.LoadAsync(xmlPath, romRootPath: romRoot);

        var loadedGame = Assert.Single(loaded);
        Assert.Equal(Path.GetFullPath(romPath), loadedGame.RomPath);
        Assert.Equal("Game B", loadedGame.Name);
    }

    [Fact]
    public async Task ExportAndLoad_KeepsSameNamedRomsInDifferentSubdirectoriesDistinct()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        var cps1Path = Path.Combine(romRoot, "cps1", "GameB.zip");
        var cps2Path = Path.Combine(romRoot, "cps2", "GameB.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(cps1Path)!);
        Directory.CreateDirectory(Path.GetDirectoryName(cps2Path)!);

        var games = new[]
        {
            new GameMetadata { RomPath = cps1Path, FileName = "GameB.zip", Name = "CPS-1 Game B" },
            new GameMetadata { RomPath = cps2Path, FileName = "GameB.zip", Name = "CPS-2 Game B" }
        };

        var xmlPath = Path.Combine(temp.Path, "GameData", "gamelist.xml");
        var store = new GamelistXmlStore();
        await store.ExportAsync(xmlPath, games, romRootPath: romRoot);

        var document = XDocument.Load(xmlPath);
        var paths = document.Root!.Elements("game")
            .Select(element => element.Element("path")!.Value)
            .ToArray();

        Assert.Equal(new[] { "./cps1/GameB.zip", "./cps2/GameB.zip" }, paths);

        var loaded = await store.LoadAsync(xmlPath, romRootPath: romRoot);

        Assert.Equal(2, loaded.Count);
        Assert.Equal(Path.GetFullPath(cps1Path), loaded[0].RomPath);
        Assert.Equal(Path.GetFullPath(cps2Path), loaded[1].RomPath);
        Assert.Equal("CPS-1 Game B", loaded[0].Name);
        Assert.Equal("CPS-2 Game B", loaded[1].Name);
    }

    [Fact]
    public async Task ExportAndLoad_PreservesNestedRomPathFromProviderWorkspace()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        var romPath = Path.Combine(romRoot, "arcade", "cps1", "vertical", "GameB.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(romPath)!);

        // Provider gamelists live in GameData, separately from the ROM directory.
        var xmlPath = Path.Combine(temp.Path, "GameData", "arcade", "ScreenScraper", "gamelist.xml");
        var game = new GameMetadata
        {
            RomPath = romPath,
            FileName = "GameB.zip",
            Name = "Nested Arcade Game"
        };

        var store = new GamelistXmlStore();
        await store.ExportAsync(xmlPath, [game], romRootPath: romRoot);

        var document = XDocument.Load(xmlPath);
        Assert.Equal("./arcade/cps1/vertical/GameB.zip",
            document.Root!.Element("game")!.Element("path")!.Value);

        var loaded = Assert.Single(await store.LoadAsync(xmlPath, romRootPath: romRoot));
        Assert.Equal(Path.GetFullPath(romPath), loaded.RomPath);
        Assert.Equal("Nested Arcade Game", loaded.Name);
    }

    [Fact]
    public async Task ExportAndLoad_KeepsDeepSameNamedRomPathsDistinct()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        var firstPath = Path.Combine(romRoot, "arcade", "cps1", "set-a", "GameB.zip");
        var secondPath = Path.Combine(romRoot, "arcade", "cps2", "set-b", "GameB.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(firstPath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(secondPath)!);

        var games = new[]
        {
            new GameMetadata { RomPath = firstPath, FileName = "GameB.zip", Name = "Set A" },
            new GameMetadata { RomPath = secondPath, FileName = "GameB.zip", Name = "Set B" }
        };
        var xmlPath = Path.Combine(temp.Path, "GameData", "arcade", "gamelist.xml");
        var store = new GamelistXmlStore();

        await store.ExportAsync(xmlPath, games, romRootPath: romRoot);

        var document = XDocument.Load(xmlPath);
        Assert.Equal(
            new[] { "./arcade/cps1/set-a/GameB.zip", "./arcade/cps2/set-b/GameB.zip" },
            document.Root!.Elements("game").Select(game => game.Element("path")!.Value));

        var loaded = await store.LoadAsync(xmlPath, romRootPath: romRoot);
        Assert.Equal(2, loaded.Count);
        Assert.Equal(Path.GetFullPath(firstPath), loaded[0].RomPath);
        Assert.Equal(Path.GetFullPath(secondPath), loaded[1].RomPath);
        Assert.Equal(new[] { "Set A", "Set B" }, loaded.Select(game => game.Name));
    }

    [Fact]
    public async Task LoadAsync_ImportsMiximageMediaPath()
    {
        using var temp = new TemporaryDirectory();
        var xmlPath = Path.Combine(temp.Path, "GameData", "arcade", "LaunchBox", "gamelist.xml");
        Directory.CreateDirectory(Path.GetDirectoryName(xmlPath)!);
        await File.WriteAllTextAsync(xmlPath, """
            <gameList>
              <game>
                <path>./Game.zip</path>
                <name>Miximage Test</name>
                <miximage>./miximages/cps1/Game.png</miximage>
              </game>
            </gameList>
            """);

        var loaded = Assert.Single(await new GamelistXmlStore().LoadAsync(xmlPath));
        var expectedPath = Path.Combine(Path.GetDirectoryName(xmlPath)!, "miximages", "cps1", "Game.png");
        Assert.Equal(Path.GetFullPath(expectedPath), Path.GetFullPath(loaded.Media["miximage"]));
    }

    [Fact]
    public async Task UpsertGamesAsync_UpdatesSelectedRomAndPreservesOtherEntries()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        var firstRom = Path.Combine(romRoot, "fc", "GameA.zip");
        var secondRom = Path.Combine(romRoot, "gba", "GameB.zip");
        var thirdRom = Path.Combine(romRoot, "fc", "GameC.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(firstRom)!);
        Directory.CreateDirectory(Path.GetDirectoryName(secondRom)!);
        await File.WriteAllBytesAsync(firstRom, [1]);
        await File.WriteAllBytesAsync(secondRom, [2]);
        await File.WriteAllBytesAsync(thirdRom, [3]);

        var xmlPath = Path.Combine(temp.Path, "GameData", "fc", "ScreenScraper", "gamelist.xml");
        var store = new GamelistXmlStore();
        await store.ExportAsync(xmlPath,
        [
            new GameMetadata { RomPath = firstRom, FileName = "GameA.zip", Name = "Old A" },
            new GameMetadata
            {
                RomPath = secondRom, FileName = "GameB.zip", Name = "Keep B",
                Media = new Dictionary<string, string>
                {
                    ["image"] = Path.Combine(temp.Path, "GameData", "fc", "ScreenScraper", "covers", "KeepB.png")
                }
            }
        ], romRootPath: romRoot);

        var count = await store.UpsertGamesAsync(xmlPath,
        [
            new GameMetadata
            {
                RomPath = firstRom, FileName = "GameA.zip", Name = "Updated A",
                Description = "New description", Developer = "New developer",
                Media = new Dictionary<string, string>
                {
                    ["image"] = Path.Combine(temp.Path, "GameData", "fc", "ScreenScraper", "covers", "UpdatedA.png")
                }
            },
            new GameMetadata
            {
                RomPath = thirdRom, FileName = "GameC.zip", Name = "Added C",
                Description = "Added description"
            }
        ], romRootPath: romRoot);

        Assert.Equal(2, count);
        var loaded = await store.LoadAsync(xmlPath, romRootPath: romRoot);
        Assert.Equal(3, loaded.Count);
        var updatedA = loaded.Single(game => game.FileName == "GameA.zip");
        var keptB = loaded.Single(game => game.FileName == "GameB.zip");
        Assert.Equal("Updated A", updatedA.Name);
        Assert.Equal("New description", updatedA.Description);
        Assert.Equal(Path.GetFullPath(Path.Combine(temp.Path, "GameData", "fc", "ScreenScraper", "covers", "UpdatedA.png")),
            Path.GetFullPath(updatedA.Media["image"]));
        Assert.Equal("Keep B", keptB.Name);
        Assert.Equal(Path.GetFullPath(Path.Combine(temp.Path, "GameData", "fc", "ScreenScraper", "covers", "KeepB.png")),
            Path.GetFullPath(keptB.Media["image"]));
        Assert.Equal("Added C", loaded.Single(game => game.FileName == "GameC.zip").Name);
        Assert.Equal("Added description", loaded.Single(game => game.FileName == "GameC.zip").Description);
    }

    [Fact]
    public async Task UpsertGamesAsync_RejectsDuplicateExistingRomPathsWithoutChangingFile()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        Directory.CreateDirectory(romRoot);
        var romPath = Path.Combine(romRoot, "Game.zip");
        await File.WriteAllBytesAsync(romPath, [1]);
        var xmlPath = Path.Combine(temp.Path, "GameData", "fc", "gamelist.xml");
        Directory.CreateDirectory(Path.GetDirectoryName(xmlPath)!);
        const string original = """
            <gameList>
              <game><path>./Game.zip</path><name>First</name></game>
              <game><path>./Game.zip</path><name>Duplicate</name></game>
            </gameList>
            """;
        await File.WriteAllTextAsync(xmlPath, original);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            new GamelistXmlStore().UpsertGamesAsync(xmlPath,
                [new GameMetadata { RomPath = romPath, FileName = "Game.zip", Name = "Updated" }],
                romRootPath: romRoot));

        Assert.Equal(original, await File.ReadAllTextAsync(xmlPath));
    }

    [Fact]
    public async Task UpsertGamesAsync_RejectsDuplicateUpdates()
    {
        using var temp = new TemporaryDirectory();
        var romPath = Path.Combine(temp.Path, "Game.zip");
        await File.WriteAllBytesAsync(romPath, [1]);
        var store = new GamelistXmlStore();
        var xmlPath = Path.Combine(temp.Path, "GameData", "fc", "gamelist.xml");

        await Assert.ThrowsAsync<InvalidDataException>(() => store.UpsertGamesAsync(
            xmlPath,
            [
                new GameMetadata { RomPath = romPath, FileName = "Game.zip", Name = "First" },
                new GameMetadata { RomPath = romPath, FileName = "Game.zip", Name = "Second" }
            ],
            romRootPath: temp.Path));

        Assert.False(File.Exists(xmlPath));
    }

    [Fact]
    public async Task UpdateGameInfoFromProviderAsync_CopiesNonEmptyBasicFieldsToMainListOnly()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        Directory.CreateDirectory(Path.Combine(romRoot, "cps1"));
        var romPath = Path.Combine(romRoot, "cps1", "Game.zip");
        await File.WriteAllBytesAsync(romPath, [1]);

        var mainPath = Path.Combine(temp.Path, "GameData", "arcade", "gamelist.xml");
        var providerPath = Path.Combine(temp.Path, "GameData", "arcade", "Extras", "LaunchBox", "gamelist.xml");
        Directory.CreateDirectory(Path.GetDirectoryName(mainPath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(providerPath)!);
        await File.WriteAllTextAsync(mainPath, """
            <gameList>
              <game>
                <path>./cps1/Game.zip</path>
                <name>Old Name</name>
                <desc>Old description</desc>
                <developer>Old developer</developer>
                <publisher>Keep publisher</publisher>
                <genre>Old genre</genre>
                <image>./covers/keep.png</image>
              </game>
            </gameList>
            """);
        await File.WriteAllTextAsync(providerPath, """
            <gameList>
              <game>
                <path>./cps1/Game.zip</path>
                <name>New Name</name>
                <desc>New description</desc>
                <developer>New developer</developer>
                <publisher></publisher>
                <releasedate>1994-01-01</releasedate>
                <genre>Action</genre>
                <players>1-2</players>
                <rating>0.8</rating>
                <image>./provider-image.png</image>
              </game>
            </gameList>
            """);

        var changed = await new GamelistXmlStore().UpdateGameInfoFromProviderAsync(
            mainPath, providerPath,
            new GameMetadata { RomPath = romPath, FileName = "Game.zip" },
            romRoot);

        Assert.True(changed);
        var updated = XDocument.Load(mainPath).Root!.Element("game")!;
        Assert.Equal("New Name", updated.Element("name")!.Value);
        Assert.Equal("New description", updated.Element("desc")!.Value);
        Assert.Equal("New developer", updated.Element("developer")!.Value);
        Assert.Equal("Keep publisher", updated.Element("publisher")!.Value);
        Assert.Equal("1994-01-01", updated.Element("releasedate")!.Value);
        Assert.Equal("Action", updated.Element("genre")!.Value);
        Assert.Equal("1-2", updated.Element("players")!.Value);
        Assert.Equal("0.8", updated.Element("rating")!.Value);
        Assert.Equal("./covers/keep.png", updated.Element("image")!.Value);
        Assert.NotNull(Directory.GetFiles(Path.GetDirectoryName(mainPath)!, "*backup.xml").SingleOrDefault());
    }

    [Fact]
    public async Task UpdateGameInfoFromProviderAsync_RejectsDuplicateRomMatches()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        Directory.CreateDirectory(romRoot);
        var romPath = Path.Combine(romRoot, "Game.zip");
        await File.WriteAllBytesAsync(romPath, [1]);

        var mainPath = Path.Combine(temp.Path, "main.xml");
        var providerPath = Path.Combine(temp.Path, "provider.xml");
        await File.WriteAllTextAsync(mainPath, """
            <gameList>
              <game><path>./Game.zip</path><name>Main 1</name></game>
              <game><path>./Game.zip</path><name>Main 2</name></game>
            </gameList>
            """);
        await File.WriteAllTextAsync(providerPath, """
            <gameList><game><path>./Game.zip</path><name>Provider</name></game></gameList>
            """);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            new GamelistXmlStore().UpdateGameInfoFromProviderAsync(
                mainPath, providerPath,
                new GameMetadata { RomPath = romPath, FileName = "Game.zip" },
                romRoot));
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
