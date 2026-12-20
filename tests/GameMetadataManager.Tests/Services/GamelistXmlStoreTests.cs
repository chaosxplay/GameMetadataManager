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
