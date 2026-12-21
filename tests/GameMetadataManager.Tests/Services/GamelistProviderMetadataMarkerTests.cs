using System.Xml.Linq;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class GamelistProviderMetadataMarkerTests
{
    [Fact]
    public async Task LoadAsync_UsesExplicitMarkerAndLegacyMetadataFallback()
    {
        using var temp = new TemporaryDirectory();
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        await File.WriteAllTextAsync(xmlPath, """
            <gameList>
              <game>
                <path>./explicit-true.zip</path>
                <name>Explicit true</name>
                <gmm_metadata>true</gmm_metadata>
              </game>
              <game>
                <path>./explicit-false.zip</path>
                <name>Explicit false</name>
                <gmm_metadata>false</gmm_metadata>
              </game>
              <game>
                <path>./legacy-metadata.zip</path>
                <name>Legacy metadata</name>
                <desc>Legacy provider description</desc>
              </game>
              <game>
                <path>./name-only.zip</path>
                <name>Name only</name>
              </game>
            </gameList>
            """);

        var games = await new GamelistXmlStore().LoadAsync(xmlPath);

        Assert.Equal(4, games.Count);
        Assert.Equal(
            new[] { true, false, true, false },
            games.Select(game => game.HasProviderMetadata));
    }

    [Fact]
    public async Task LoadAsync_RecognizesEachSupportedLegacyMetadataField()
    {
        using var temp = new TemporaryDirectory();
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        var fields = new[] { "desc", "developer", "publisher", "releasedate", "genre", "players", "rating" };
        var games = new XElement("gameList",
            fields.Select((field, index) =>
                new XElement("game",
                    new XElement("path", $"./legacy-{index}.zip"),
                    new XElement("name", $"Legacy {field}"),
                    new XElement(field, $"value-{index}"))));
        await File.WriteAllTextAsync(xmlPath, games.ToString());

        var loaded = await new GamelistXmlStore().LoadAsync(xmlPath);

        Assert.Equal(fields.Length, loaded.Count);
        Assert.All(loaded, game => Assert.True(game.HasProviderMetadata));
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
