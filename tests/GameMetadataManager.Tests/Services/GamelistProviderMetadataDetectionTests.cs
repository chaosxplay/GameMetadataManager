using System.Xml.Linq;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class GamelistProviderMetadataDetectionTests
{
    [Fact]
    public async Task LoadAsync_DetectsMetadataFromRepresentativeStandardFields()
    {
        using var temp = new TemporaryDirectory();
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        await File.WriteAllTextAsync(xmlPath, """
            <gameList>
              <game>
                <path>./description.zip</path>
                <name>Description</name>
                <desc>Provider description</desc>
              </game>
              <game>
                <path>./developer.zip</path>
                <name>Developer</name>
                <developer>Studio</developer>
              </game>
              <game>
                <path>./publisher.zip</path>
                <name>Publisher</name>
                <publisher>Publisher</publisher>
              </game>
              <game>
                <path>./name-only.zip</path>
                <name>Name only</name>
              </game>
            </gameList>
            """);

        var games = await new GamelistXmlStore().LoadAsync(xmlPath);

        Assert.Equal(4, games.Count);
        Assert.Equal(new[] { true, true, true, false },
            games.Select(game => game.HasProviderMetadata));
    }

    [Fact]
    public async Task LoadAsync_DoesNotRequireCustomMetadataMarker()
    {
        using var temp = new TemporaryDirectory();
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        var document = new XElement("gameList",
            new XElement("game",
                new XElement("path", "./standard-fields.zip"),
                new XElement("name", "Standard fields"),
                new XElement("desc", "Description"),
                new XElement("developer", "Studio"),
                new XElement("publisher", "Publisher")));
        await File.WriteAllTextAsync(xmlPath, document.ToString());

        var games = await new GamelistXmlStore().LoadAsync(xmlPath);

        Assert.Single(games);
        Assert.True(games[0].HasProviderMetadata);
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
