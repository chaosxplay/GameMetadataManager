using System.Xml.Linq;
using GameMetadataManager.Domain;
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

    [Fact]
    public async Task ImportAsync_DetectsStandardMetadataButIgnoresNameOnlyAndMediaOnlyEntries()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        await File.WriteAllTextAsync(xmlPath, """
            <gameList>
              <game><path>./description.zip</path><name>Description</name><desc>Provider description</desc></game>
              <game><path>./developer.zip</path><name>Developer</name><developer>Studio</developer></game>
              <game><path>./publisher.zip</path><name>Publisher</name><publisher>Publisher</publisher></game>
              <game><path>./name-only.zip</path><name>Name only</name></game>
              <game><path>./media-only.zip</path><name>Media only</name><image>./covers/media-only.png</image></game>
              <game><path>./blank-fields.zip</path><name>Blank fields</name><desc>  </desc><developer></developer><publisher /></game>
            </gameList>
            """);

        var games = new[]
        {
            CreateGame(romRoot, "description.zip"),
            CreateGame(romRoot, "developer.zip"),
            CreateGame(romRoot, "publisher.zip"),
            CreateGame(romRoot, "name-only.zip"),
            CreateGame(romRoot, "media-only.zip"),
            CreateGame(romRoot, "blank-fields.zip")
        };

        var imported = await new GamelistXmlStore().ImportAsync(
            xmlPath, games, romRootPath: romRoot);

        Assert.Equal(games.Length, imported);
        Assert.Equal(new[] { true, true, true, false, false, false },
            games.Select(game => game.HasProviderMetadata));
        Assert.Contains("image", games[4].Media.Keys);
    }

    [Theory]
    [InlineData("Description", null, null)]
    [InlineData(null, "Studio", null)]
    [InlineData(null, null, "Publisher")]
    public void ProviderMetadataPolicy_RecognizesEachRepresentativeStandardField(
        string? description, string? developer, string? publisher)
    {
        Assert.True(ProviderMetadataPolicy.HasMetadataContent(description, developer, publisher));
    }

    [Fact]
    public void ProviderMetadataPolicy_IgnoresEmptyOrWhitespaceFields()
    {
        Assert.False(ProviderMetadataPolicy.HasMetadataContent(null, null, null));
        Assert.False(ProviderMetadataPolicy.HasMetadataContent("  ", "\t", ""));
    }

    [Theory]
    [InlineData("ScreenScraper", true)]
    [InlineData("TheGamesDB", true)]
    [InlineData("LaunchBox", true)]
    [InlineData("ArcadeDB", true)]
    [InlineData("IGDB", true)]
    [InlineData("MobyGames", true)]
    [InlineData("Steam", true)]
    [InlineData("GOG", true)]
    [InlineData("IGDB", true)]
    [InlineData("MobyGames", true)]
    [InlineData("GitHub Raw", false)]
    [InlineData("GameTDB", false)]
    [InlineData("SteamGridDB", false)]
    [InlineData("HFSDB", false)]
    public void ProviderMetadataPolicy_UsesExpectedDefaultsWhenNoCategoryIsSaved(
        string provider, bool expected)
    {
        var categories = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        Assert.Equal(expected, ProviderMetadataPolicy.ShouldIncludeMetadata(provider, categories));
    }

    [Fact]
    public void ProviderMetadataPolicy_DefaultsMatchEveryProviderCatalogEntry()
    {
        var categories = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var provider in SourceProviderCatalog.All)
        {
            var expected = provider.Categories.Any(category =>
                category.Key.Equals("metadata", StringComparison.OrdinalIgnoreCase));

            Assert.Equal(expected, ProviderMetadataPolicy.ShouldIncludeMetadata(provider.Name, categories));
        }
    }

    [Theory]
    [InlineData("ScreenScraper", "metadata", true)]
    [InlineData("ScreenScraper", "media", false)]
    [InlineData("GitHub Raw", "metadata", true)]
    [InlineData("TheGamesDB", "media", false)]
    public void ProviderMetadataPolicy_ExplicitCategoryOverridesProviderDefault(
        string provider, string selectedCategory, bool expected)
    {
        var categories = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
        {
            [provider] = [selectedCategory]
        };

        Assert.Equal(expected, ProviderMetadataPolicy.ShouldIncludeMetadata(provider, categories));
    }

    private static GameMetadata CreateGame(string romRoot, string fileName) => new()
    {
        RomPath = Path.Combine(romRoot, fileName),
        FileName = fileName,
        Name = Path.GetFileNameWithoutExtension(fileName)
    };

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
