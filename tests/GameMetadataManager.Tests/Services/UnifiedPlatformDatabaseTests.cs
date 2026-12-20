using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class UnifiedPlatformDatabaseTests
{
    [Fact]
    public void Build_KeepsGenericArcadeMappingAndRetainsScreenScraperOnlySystems()
    {
        var systems = new[]
        {
            new ScreenScraperSystem("75", "Arcade", "0"),
            new ScreenScraperSystem("999", "Additional Computer System", "0")
        };

        var database = UnifiedPlatformDatabase.Build(systems);

        Assert.True(database.TryGetScreenScraperId("ARCADE", out var arcadeId));
        Assert.Equal("75", arcadeId);

        var arcade = Assert.Single(database.Entries.Where(entry => entry.Id == "arcade"));
        Assert.Contains(arcade.EsDeDirectoryNames, name =>
            name.Equals("arcade", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(new[] { "75" }, arcade.ScreenScraperSystemIds);

        var extra = Assert.Single(database.Entries.Where(entry => entry.Id == "screenscraper:999"));
        Assert.True(extra.IsScreenScraperOnly);
        Assert.Equal("Additional Computer System", extra.DisplayName);
        Assert.Equal(new[] { "999" }, extra.ScreenScraperSystemIds);
    }

    [Theory]
    [InlineData("naomi", "arcade")]
    [InlineData("naomi2", "arcade")]
    [InlineData("atomiswave", "arcade")]
    [InlineData("famicom", "fc")]
    [InlineData("psx", "ps")]
    public void EsDeCatalog_ResolvesKnownDirectoryAliases(string directory, string expectedPlatform)
    {
        Assert.True(EsDeSystemCatalog.TryResolvePlatformId(directory, out var platformId));
        Assert.Equal(expectedPlatform, platformId);
    }
}
