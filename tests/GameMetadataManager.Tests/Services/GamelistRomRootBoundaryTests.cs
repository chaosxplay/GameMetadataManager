using System.Xml.Linq;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class GamelistRomRootBoundaryTests
{
    [Fact]
    public async Task ExportAsync_DoesNotTreatSiblingDirectoryAsChildOfRomRoot()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        var siblingRomPath = Path.Combine(temp.Path, "roms-backup", "Game.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(siblingRomPath)!);
        var xmlPath = Path.Combine(temp.Path, "GameData", "arcade", "ScreenScraper", "gamelist.xml");

        var game = new GameMetadata
        {
            RomPath = siblingRomPath,
            FileName = "Game.zip",
            Name = "Outside ROM"
        };

        await new GamelistXmlStore().ExportAsync(xmlPath, [game], romRootPath: romRoot);

        var exportedPath = XDocument.Load(xmlPath)
            .Root!.Element("game")!.Element("path")!.Value;

        // A sibling such as "roms-backup" must never be serialized as a path
        // that escapes the selected ROM root.
        Assert.Equal("./Game.zip", exportedPath);
        Assert.DoesNotContain("..", exportedPath);
    }

    [Fact]
    public async Task ExportAsync_PreservesRelativeNestedRomPathWhenNoRootIsProvided()
    {
        using var temp = new TemporaryDirectory();
        var xmlPath = Path.Combine(temp.Path, "GameData", "arcade", "LaunchBox", "gamelist.xml");
        var game = new GameMetadata
        {
            RomPath = Path.Combine("arcade", "cps1", "vertical", "Game.zip"),
            FileName = "Game.zip",
            Name = "Nested ROM"
        };

        await new GamelistXmlStore().ExportAsync(xmlPath, [game]);

        var exportedPath = XDocument.Load(xmlPath)
            .Root!.Element("game")!.Element("path")!.Value;

        Assert.Equal("./arcade/cps1/vertical/Game.zip", exportedPath);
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
