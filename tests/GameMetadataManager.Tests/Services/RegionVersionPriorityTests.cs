using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class RegionVersionPriorityTests
{
    [Theory]
    [InlineData("CN", "mainland")]
    [InlineData("CHN", "mainland")]
    [InlineData("Mainland China", "mainland")]
    [InlineData("TW", "taiwan")]
    [InlineData("Taiwan, China", "taiwan")]
    [InlineData("JP", "japan")]
    [InlineData("JPN", "japan")]
    [InlineData("WW", "world")]
    [InlineData("Worldwide", "world")]
    [InlineData("US", "usa")]
    [InlineData("United States", "usa")]
    [InlineData("North America", "usa")]
    [InlineData("EU", "europe")]
    [InlineData("EUR", "europe")]
    [InlineData("Europe", "europe")]
    [InlineData("", "other")]
    [InlineData(null, "other")]
    [InlineData("Unknown Region", "other")]
    public void NormalizeRegion_MapsKnownAliases(string? input, string expected)
    {
        Assert.Equal(expected, RegionVersionPriority.NormalizeRegion(input));
    }

    [Fact]
    public void GetOrder_ReturnsDefaultOrderWhenProviderHasNoSavedPreference()
    {
        var settings = new AppSettings();

        Assert.Equal(RegionVersionPriority.DefaultOrder,
            RegionVersionPriority.GetOrder(settings, "ScreenScraper"));
    }

    [Fact]
    public void GetOrder_RemovesInvalidAndDuplicateValuesThenAppendsMissingDefaults()
    {
        var settings = new AppSettings();
        settings.SourceRegionPriorities["ScreenScraper"] =
            ["japan", "japan", "invalid", "usa"];

        var order = RegionVersionPriority.GetOrder(settings, "ScreenScraper");

        Assert.Equal(
            ["japan", "usa", "mainland", "taiwan", "world", "europe", "other"],
            order);
    }

    [Fact]
    public void GetOrder_InsertsEuropeBeforeOtherForLegacySavedPreferences()
    {
        var settings = new AppSettings();
        settings.SourceRegionPriorities["ScreenScraper"] =
            ["mainland", "taiwan", "japan", "world", "usa", "other"];

        Assert.Equal(
            ["mainland", "taiwan", "japan", "world", "usa", "europe", "other"],
            RegionVersionPriority.GetOrder(settings, "ScreenScraper"));
    }

    [Fact]
    public void GetOrder_KeepsProviderPreferencesIndependent()
    {
        var settings = new AppSettings
        {
            SourceRegionPriorities = new Dictionary<string, List<string>>(
                StringComparer.OrdinalIgnoreCase)
            {
                ["ScreenScraper"] = ["usa"],
                ["TheGamesDB"] = ["japan"]
            }
        };

        Assert.Equal("usa", RegionVersionPriority.GetOrder(settings, "ScreenScraper")[0]);
        Assert.Equal("japan", RegionVersionPriority.GetOrder(settings, "TheGamesDB")[0]);
    }

    [Fact]
    public void GetRank_UsesConfiguredOrderAndPlacesUnknownRegionsLast()
    {
        var settings = new AppSettings();
        settings.SourceRegionPriorities["ScreenScraper"] = ["usa", "japan"];

        Assert.Equal(0, RegionVersionPriority.GetRank(settings, "ScreenScraper", "USA"));
        Assert.Equal(1, RegionVersionPriority.GetRank(settings, "ScreenScraper", "JP"));
        Assert.Equal(5, RegionVersionPriority.GetRank(settings, "ScreenScraper", "Europe"));
        Assert.Equal(6, RegionVersionPriority.GetRank(settings, "ScreenScraper", null));
    }

    [Fact]
    public void GetOrder_ThrowsForNullSettings()
    {
        Assert.Throws<ArgumentNullException>(
            () => RegionVersionPriority.GetOrder(null!, "ScreenScraper"));
    }
}
