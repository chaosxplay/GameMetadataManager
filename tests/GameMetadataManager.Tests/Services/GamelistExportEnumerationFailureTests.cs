using System.Xml.Linq;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class GamelistExportEnumerationFailureTests
{
    [Fact]
    public async Task ExportAsync_EnumerationFailurePreservesExistingGamelistAndSkipsBackup()
    {
        using var temp = new TemporaryDirectory();
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        const string originalXml = "<gameList><game><name>Keep me</name></game></gameList>";
        await File.WriteAllTextAsync(xmlPath, originalXml);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new GamelistXmlStore().ExportAsync(xmlPath, ThrowAfterFirstGame(temp.Path), romRootPath: temp.Path));

        Assert.Equal(originalXml, await File.ReadAllTextAsync(xmlPath));
        Assert.Empty(Directory.GetFiles(temp.Path, "gamelist-*backup.xml"));
        Assert.Empty(Directory.GetFiles(temp.Path, "*.tmp"));
        Assert.Equal(originalXml, XDocument.Load(xmlPath).ToString(SaveOptions.DisableFormatting));
    }

    [Fact]
    public async Task ExportAsync_EnumerationFailureDoesNotCreateOutputDirectory()
    {
        using var temp = new TemporaryDirectory();
        var outputDirectory = Path.Combine(temp.Path, "GameData", "arcade", "ScreenScraper");
        var xmlPath = Path.Combine(outputDirectory, "gamelist.xml");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new GamelistXmlStore().ExportAsync(xmlPath, ThrowBeforeFirstGame(), romRootPath: temp.Path));

        Assert.False(Directory.Exists(outputDirectory));
        Assert.False(File.Exists(xmlPath));
    }

    private static IEnumerable<GameMetadata> ThrowAfterFirstGame(string root)
    {
        yield return new GameMetadata
        {
            RomPath = Path.Combine(root, "roms", "First.zip"),
            FileName = "First.zip",
            Name = "First"
        };
        throw new InvalidOperationException("Simulated game enumeration failure.");
    }

    private static IEnumerable<GameMetadata> ThrowBeforeFirstGame()
    {
        throw new InvalidOperationException("Simulated game enumeration failure.");
#pragma warning disable CS0162
        yield break;
#pragma warning restore CS0162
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
