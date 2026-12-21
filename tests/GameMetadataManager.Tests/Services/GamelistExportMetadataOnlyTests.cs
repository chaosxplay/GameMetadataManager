using System.Xml.Linq;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class GamelistExportMetadataOnlyTests
{
    [Fact]
    public async Task ExportAsync_WritesProviderMetadataMarkerWithoutExportingMediaPaths()
    {
        using var temp = new TemporaryDirectory();
        var xmlPath = Path.Combine(temp.Path, "ScreenScraper", "gamelist.xml");
        var withMetadata = new GameMetadata
        {
            RomPath = Path.Combine(temp.Path, "roms", "GameA.zip"),
            FileName = "GameA.zip",
            Name = "Game A",
            Description = "Provider description",
            HasProviderMetadata = true,
            Media = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["image"] = Path.Combine(temp.Path, "ScreenScraper", "covers", "GameA.png"),
                ["screenshot"] = Path.Combine(temp.Path, "ScreenScraper", "screenshots", "GameA.png"),
                ["manual"] = Path.Combine(temp.Path, "ScreenScraper", "manuals", "GameA.pdf")
            }
        };
        var withoutMetadata = new GameMetadata
        {
            RomPath = Path.Combine(temp.Path, "roms", "GameB.zip"),
            FileName = "GameB.zip",
            Name = "Game B",
            HasProviderMetadata = false,
            Media = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["image"] = Path.Combine(temp.Path, "ScreenScraper", "covers", "GameB.png")
            }
        };

        var store = new GamelistXmlStore();
        await store.ExportAsync(xmlPath, [withMetadata, withoutMetadata]);

        var document = XDocument.Load(xmlPath);
        var exportedGames = document.Root!.Elements("game").ToArray();

        Assert.Equal(2, exportedGames.Length);
        Assert.Equal(new[] { "true", "false" },
            exportedGames.Select(game => game.Element("gmm_metadata")!.Value));
        Assert.All(exportedGames, game =>
        {
            Assert.Null(game.Element("image"));
            Assert.Null(game.Element("thumbnail"));
            Assert.Null(game.Element("screenshot"));
            Assert.Null(game.Element("titlescreen"));
            Assert.Null(game.Element("wheel"));
            Assert.Null(game.Element("marquee"));
            Assert.Null(game.Element("fanart"));
            Assert.Null(game.Element("manual"));
            Assert.Null(game.Element("mix"));
        });

        var loaded = await store.LoadAsync(xmlPath);
        Assert.Equal(new[] { true, false }, loaded.Select(game => game.HasProviderMetadata));
        Assert.Empty(loaded[0].Media);
        Assert.Empty(loaded[1].Media);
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
