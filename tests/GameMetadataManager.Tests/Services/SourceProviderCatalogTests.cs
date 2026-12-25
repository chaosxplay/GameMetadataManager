using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class SourceProviderCatalogTests
{
    [Fact]
    public void All_PreservesTheExpectedProviderDisplayOrder()
    {
        var names = SourceProviderCatalog.All.Select(source => source.Name).ToArray();

        Assert.Equal(
        [
            "ScreenScraper", "TheGamesDB", "LaunchBox", "ArcadeDB",
            "GitHub Raw", "SteamGridDB", "Steam", "GOG", "GameTDB",
            "IGDB", "MobyGames", "HFSDB"
        ], names);
    }

    [Fact]
    public void MiximageAssets_AreAvailableFromScreenScraperAndLaunchBox()
    {
        foreach (var provider in new[] { "ScreenScraper", "LaunchBox" })
        {
            var categories = SourceProviderCatalog.Find(provider)!.Categories
                .Select(category => category.Key).ToArray();
            Assert.Contains("box3d", categories);
            Assert.Contains("physicalmedia", categories);
        }
    }

    [Fact]
    public void All_ContainsUniqueProviderNamesAndCategoryKeys()
    {
        Assert.Equal(
            SourceProviderCatalog.All.Count,
            SourceProviderCatalog.All.Select(source => source.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase).Count());

        foreach (var source in SourceProviderCatalog.All)
        {
            Assert.Equal(
                source.Categories.Count,
                source.Categories.Select(category => category.Key)
                    .Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }
    }

    [Fact]
    public void Available_ContainsExactlyTheEnabledProviders()
    {
        var expected = SourceProviderCatalog.All
            .Where(source => source.IsAvailable)
            .Select(source => source.Name);

        Assert.Equal(expected, SourceProviderCatalog.Available.Select(source => source.Name));
        Assert.All(SourceProviderCatalog.Available, source =>
        {
            Assert.True(source.IsAvailable);
            Assert.Empty(source.UnavailableReason);
        });
    }

    [Theory]
    [InlineData("screenscraper", "ScreenScraper")]
    [InlineData("THEGAMESDB", "TheGamesDB")]
    [InlineData("launchbox", "LaunchBox")]
    [InlineData("github raw", "GitHub Raw")]
    [InlineData("hfsdb", "HFSDB")]
    public void Find_IsCaseInsensitive(string input, string expectedName)
    {
        Assert.Equal(expectedName, SourceProviderCatalog.Find(input)?.Name);
    }

    [Fact]
    public void Find_ReturnsNullForUnknownOrBlankNames()
    {
        Assert.Null(SourceProviderCatalog.Find("unknown-provider"));
        Assert.Null(SourceProviderCatalog.Find(""));
        Assert.Null(SourceProviderCatalog.Find("   "));
        Assert.Null(SourceProviderCatalog.Find(null!));
    }

    [Fact]
    public void IsAvailable_ReflectsProviderAvailability()
    {
        Assert.True(SourceProviderCatalog.IsAvailable("screenscraper"));
        Assert.True(SourceProviderCatalog.IsAvailable("gametdb"));
        Assert.False(SourceProviderCatalog.IsAvailable("igdb"));
        Assert.False(SourceProviderCatalog.IsAvailable("mobygames"));
        Assert.False(SourceProviderCatalog.IsAvailable("hfsdb"));
        Assert.False(SourceProviderCatalog.IsAvailable("unknown-provider"));
    }

    [Fact]
    public void ProviderDescriptionsAndCategoryLabels_AreResourceKeys()
    {
        foreach (var source in SourceProviderCatalog.All)
        {
            Assert.StartsWith("SourceProvider_", source.Description);
            if (!source.IsAvailable)
                Assert.StartsWith("SourceProvider_Unavailable_", source.UnavailableReason);

            Assert.All(source.Categories, category =>
            {
                Assert.False(string.IsNullOrWhiteSpace(category.Key));
                Assert.StartsWith("SourceCategory_", category.Label);
            });
        }
    }
}
