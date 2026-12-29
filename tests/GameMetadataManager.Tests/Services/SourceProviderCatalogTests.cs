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
            "ScreenScraper", "LaunchBox", "ArcadeDB", "SteamGridDB",
            "TheGamesDB", "Steam", "GOG",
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
    public void ScreenScraper_ExposesFourteenRetainedMediaTypes()
    {
        var categories = SourceProviderCatalog.Find("ScreenScraper")!.Categories
            .Select(category => category.Key).Where(key => key != "metadata")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.Equal(14, categories.Count);
        var expected = new[]
        {
            "image", "box3d", "screenshot", "titlescreen", "fanart",
            "wheel", "wheel-carbon", "wheel-steel", "steamgrid",
            "bezel-16-9", "video", "manual", "physicalmedia", "support-texture"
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
        Assert.Contains("banner", categories);
        Assert.Contains("fanart", categories);
        Assert.DoesNotContain("wheel", categories);
        Assert.DoesNotContain("marquee", categories);
    }

    [Fact]
    public void LaunchBox_SeparatesArcadeMarqueeBannerAndClearLogo()
    {
        var categories = SourceProviderCatalog.Find("LaunchBox")!.Categories;
        Assert.Contains(categories, category =>
            category.Key == "marquee" && category.DirectoryName == "Extras/LaunchBox/marquees" &&
            category.MainMediaKey is null);
        Assert.Contains(categories, category =>
            category.Key == "banner" && category.DirectoryName == "Extras/LaunchBox/banners" &&
            category.MainMediaKey is null);
        Assert.Contains(categories, category =>
            category.Key == "wheel" && category.MainMediaKey == "wheel");
    }

    [Fact]
    public void ArcadeDbAndSteamGridDb_ExposeSpecialMediaTypesSeparately()
    {
        var arcadeCategories = SourceProviderCatalog.Find("ArcadeDB")!.Categories;
        Assert.Contains(arcadeCategories, category =>
            category.Key == "decal" && category.Label == "SourceCategory_Decal" &&
            category.MainMediaKey == "wheel" && !category.RequiresMediaClassification);
        Assert.Contains(arcadeCategories, category =>
            category.Key == "marquee" && category.MainMediaKey is null &&
            !category.RequiresMediaClassification);
        Assert.Contains(arcadeCategories, category =>
            category.Key == "fanart" && category.MainMediaKey is null &&
            !category.RequiresMediaClassification);
        Assert.Contains(SourceProviderCatalog.Find("SteamGridDB")!.Categories,
            category => category.Key == "steamgrid" && category.Label == "SourceCategory_Grid");
        Assert.Contains(SourceProviderCatalog.Find("SteamGridDB")!.Categories,
            category => category.Key == "icon" && category.Label == "SourceCategory_Icon");
    }

    [Theory]
    [InlineData("TheGamesDB", "image", "image")]
    [InlineData("TheGamesDB", "logo", "wheel")]
    [InlineData("TheGamesDB", "wheel", null)]
    [InlineData("TheGamesDB", "marquee", null)]
    [InlineData("TheGamesDB", "banner", null)]
    [InlineData("LaunchBox", "box3d", "box3d")]
    [InlineData("LaunchBox", "wheel", "wheel")]
    [InlineData("LaunchBox", "marquee", null)]
    [InlineData("LaunchBox", "banner", null)]
    [InlineData("LaunchBox", "physicalmedia", "physicalmedia")]
    [InlineData("ArcadeDB", "decal", "wheel")]
    [InlineData("ArcadeDB", "fanart", null)]
    [InlineData("SteamGridDB", "steamgrid", "steamgrid")]
    [InlineData("SteamGridDB", "fanart", "fanart")]
    [InlineData("SteamGridDB", "wheel", "wheel")]
    [InlineData("SteamGridDB", "icon", null)]
    [InlineData("Steam", "screenshot", "screenshot")]
    public void GetMainMediaCategory_UsesExplicitSemanticMappings(
        string provider, string sourceKey, string? expectedMainKey)
    {
        Assert.Equal(expectedMainKey,
            SourceProviderCatalog.GetMainMediaCategory(provider, sourceKey));
        Assert.Equal(expectedMainKey is not null,
            SourceProviderCatalog.CanUpdateToMainMedia(provider, sourceKey));
    }

    [Fact]
    public void EveryAvailableMediaCategoryHasAnExplicitDirectoryAndValidMainMapping()
    {
        var mainKeys = SourceProviderCatalog.Find("ScreenScraper")!.Categories
            .Where(category => category.MainMediaKey is not null)
            .Select(category => category.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var provider in SourceProviderCatalog.Available)
        foreach (var category in provider.Categories.Where(category => category.Key != "metadata"))
        {
            Assert.False(string.IsNullOrWhiteSpace(category.DirectoryName));
            if (category.MainMediaKey is not null)
                Assert.Contains(category.MainMediaKey, mainKeys);
            if (category.RequiresMediaClassification)
                Assert.Null(category.MainMediaKey);
        }
    }

    [Fact]
    public void SourceDirectoriesAndMainMediaCategoriesAreIndependent()
    {
        var logo = SourceProviderCatalog.FindCategory("LaunchBox", "wheel")!;
        Assert.Equal("Extras/LaunchBox/logos", logo.DirectoryName);
        Assert.Equal("wheel", logo.MainMediaKey);

        var grid = SourceProviderCatalog.FindCategory("SteamGridDB", "steamgrid")!;
        Assert.Equal("Extras/SteamGridDB/grids", grid.DirectoryName);
        Assert.Equal("steamgrid", grid.MainMediaKey);
    }

    [Theory]
    [InlineData("ScreenScraper", "Extras/ScreenScraper/wheel-carbon/Game.png", "wheel-carbon")]
    [InlineData("LaunchBox", "Extras/LaunchBox/logos/cps1/Game.png", "wheel")]
    [InlineData("SteamGridDB", "Extras/SteamGridDB/heroes/Game.png", "fanart")]
    [InlineData("ArcadeDB", "Extras/ArcadeDB/decals/Game.png", "decal")]
    public void FindCategoryByRelativeDirectory_ResolvesCurrentProviderFolders(
        string provider, string relativeDirectory, string expectedKey)
    {
        Assert.Equal(expectedKey,
            SourceProviderCatalog.FindCategoryByRelativeDirectory(provider, relativeDirectory)?.Key);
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
        Assert.False(SourceProviderCatalog.IsAvailable("gametdb"));
        Assert.Null(SourceProviderCatalog.Find("GameTDB"));
        Assert.False(SourceProviderCatalog.IsAvailable("github raw"));
        Assert.Null(SourceProviderCatalog.Find("GitHub Raw"));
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
