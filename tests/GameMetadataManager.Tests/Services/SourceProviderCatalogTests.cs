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
    public void ScreenScraper_ExposesSixteenRetainedMediaTypes()
    {
        var categories = SourceProviderCatalog.Find("ScreenScraper")!.Categories
            .Select(category => category.Key).Where(key => key != "metadata")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.Equal(16, categories.Count);
        var expected = new[]
        {
            "image", "box3d", "screenshot", "titlescreen", "fanart", "flyer",
            "wheel", "wheel-carbon", "wheel-steel", "steamgrid",
            "overlay", "bezel-16-9", "video", "manual", "physicalmedia", "support-texture"
        }.ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.True(expected.SetEquals(categories));
        Assert.DoesNotContain("marquee", categories);
    }

    [Fact]
    public void TheGamesDb_ExposesEveryMappedImageType()
    {
        var categories = SourceProviderCatalog.Find("TheGamesDB")!.Categories
            .Select(category => category.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.Contains("image", categories);
        Assert.Contains("screenshot", categories);
        Assert.Contains("titlescreen", categories);
        Assert.Contains("logo", categories);
        Assert.Contains("wheel", categories);
        Assert.Contains("marquee", categories);
        Assert.Contains("banner", categories);
        Assert.Contains("fanart", categories);
    }

    [Fact]
    public void ArcadeDbAndSteamGridDb_ExposeSpecialMediaTypesSeparately()
    {
        Assert.Contains(SourceProviderCatalog.Find("ArcadeDB")!.Categories,
            category => category.Key == "decal" && category.Label == "SourceCategory_Decal");
        Assert.Contains(SourceProviderCatalog.Find("SteamGridDB")!.Categories,
            category => category.Key == "steamgrid" && category.Label == "SourceCategory_Grid");
        Assert.Contains(SourceProviderCatalog.Find("SteamGridDB")!.Categories,
            category => category.Key == "icon" && category.Label == "SourceCategory_Icon");
    }

    [Theory]
    [InlineData("ScreenScraper", "physicalmedia", "physicalmedia")]
    [InlineData("ScreenScraper", "support-2d", "physicalmedia")]
    [InlineData("ScreenScraper", "bezel", "bezel-16-9")]
    [InlineData("ScreenScraper", "cover", "image")]
    [InlineData("LaunchBox", "physicalmedia", "physicalmedia")]
    [InlineData("ArcadeDB", "wheel", "decal")]
    [InlineData("SteamGridDB", "marquee", "icon")]
    [InlineData("SteamGridDB", "image", "steamgrid")]
    [InlineData("SteamGridDB", "cover", "steamgrid")]
    public void NormalizeMediaCategoryKey_PreservesLegacySettings(
        string provider, string savedKey, string expected)
    {
        Assert.Equal(expected, SourceProviderCatalog.NormalizeMediaCategoryKey(provider, savedKey));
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
