using System.Xml.Linq;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class GamelistXmlStorePersistenceTests
{
    [Fact]
    public async Task ExportAsync_BacksUpExistingGamelistBeforeReplacingIt()
    {
        using var temp = new TemporaryDirectory();
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        const string originalXml = "<gameList><game><name>Original</name></game></gameList>";
        await File.WriteAllTextAsync(xmlPath, originalXml);

        var game = new GameMetadata
        {
            RomPath = Path.Combine(temp.Path, "roms", "Game.zip"),
            FileName = "Game.zip",
            Name = "Updated"
        };

        await new GamelistXmlStore().ExportAsync(
            xmlPath, [game], romRootPath: Path.Combine(temp.Path, "roms"));

        var exported = XDocument.Load(xmlPath);
        Assert.Equal("Updated", exported.Root!.Element("game")!.Element("name")!.Value);

        var backupPath = Assert.Single(Directory.GetFiles(temp.Path, "gamelist-*backup.xml"));
        Assert.Equal(originalXml, await File.ReadAllTextAsync(backupPath));
        Assert.Empty(Directory.GetFiles(temp.Path, "*.tmp"));
    }

    [Fact]
    public async Task ExportAsync_CancellationDuringEnumerationPreservesExistingGamelist()
    {
        using var temp = new TemporaryDirectory();
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        const string originalXml = "<gameList><game><name>Keep me</name></game></gameList>";
        await File.WriteAllTextAsync(xmlPath, originalXml);

        using var cancellation = new CancellationTokenSource();
        var games = CancelAfterFirstGame(cancellation);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new GamelistXmlStore().ExportAsync(xmlPath, games, cancellation.Token, temp.Path));

        Assert.Equal(originalXml, await File.ReadAllTextAsync(xmlPath));
        Assert.Empty(Directory.GetFiles(temp.Path, "gamelist-*backup.xml"));
        Assert.Empty(Directory.GetFiles(temp.Path, "*.tmp"));
    }

    private static IEnumerable<GameMetadata> CancelAfterFirstGame(
        CancellationTokenSource cancellation)
    {
        yield return new GameMetadata
        {
            RomPath = Path.Combine("roms", "First.zip"),
            FileName = "First.zip",
            Name = "First"
        };

        cancellation.Cancel();

        yield return new GameMetadata
        {
            RomPath = Path.Combine("roms", "Second.zip"),
            FileName = "Second.zip",
            Name = "Second"
        };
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
