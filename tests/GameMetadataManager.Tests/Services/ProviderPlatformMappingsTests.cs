using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class ProviderPlatformMappingsTests
{
    [Fact]
    public void PlatformIds_RemainProviderSpecific()
    {
        Assert.True(ProviderPlatformMappings.TryGetScreenScraperId("arcade", out var screenScraperId));
        Assert.Equal("75", screenScraperId);

        Assert.Equal(new[] { "23" }, ProviderPlatformMappings.GetTheGamesDbIds("arcade"));

        Assert.True(ProviderPlatformMappings.TryGetMobyGamesId("arcade", out var mobyGamesId));
        Assert.Equal("143", mobyGamesId);
    }

    [Fact]
    public void PlatformIdLookups_AreCaseInsensitive()
    {
        Assert.True(ProviderPlatformMappings.TryGetScreenScraperId("ARCADE", out var systemId));
        Assert.Equal("75", systemId);
        Assert.Equal(new[] { "7" }, ProviderPlatformMappings.GetTheGamesDbIds("FC"));
    }

    [Fact]
    public void GetAliases_CombinesDisplayAndProviderAliases()
    {
        var aliases = ProviderPlatformMappings.GetAliases(
            "TheGamesDB", "arcade", "Arcade System").ToArray();

        Assert.Contains("Arcade System", aliases);
        Assert.Contains("Sega Naomi", aliases);
        Assert.Contains("Sammy Atomiswave", aliases);
    }

    [Fact]
    public void GetLaunchBoxName_UsesCanonicalPlatformNameOrFallback()
    {
        Assert.Equal("Nintendo Entertainment System",
            ProviderPlatformMappings.GetLaunchBoxName("fc", "Fallback"));
        Assert.Equal("Custom Platform",
            ProviderPlatformMappings.GetLaunchBoxName("custom", "Custom Platform"));
    }

    [Fact]
    public void NormalizeName_UsesCompatibilityNormalizationAndRemovesPunctuation()
    {
        Assert.Equal("sega32x", ProviderPlatformMappings.NormalizeName("Ｓｅｇａ 32-X!"));
    }

    [Fact]
    public void CanonicalPlatforms_UseConfirmedProviderSpecificIds()
    {
        Assert.True(ProviderPlatformMappings.TryGetScreenScraperId("fc", out var fcScreenScraper));
        Assert.Equal("3", fcScreenScraper);
        Assert.True(ProviderPlatformMappings.TryGetScreenScraperId("sfc", out var sfcScreenScraper));
        Assert.Equal("4", sfcScreenScraper);
        Assert.True(ProviderPlatformMappings.TryGetScreenScraperId("ps", out var psScreenScraper));
        Assert.Equal("57", psScreenScraper);
        Assert.True(ProviderPlatformMappings.TryGetScreenScraperId("megacd", out var megacdScreenScraper));
        Assert.Equal("20", megacdScreenScraper);
        Assert.True(ProviderPlatformMappings.TryGetScreenScraperId("megadrive32x", out var x32ScreenScraper));
        Assert.Equal("19", x32ScreenScraper);

        var additionalScreenScraperIds = new Dictionary<string, string>
        {
            ["3do"] = "29",
            ["atari2600"] = "26",
            ["atari5200"] = "40",
            ["atari7800"] = "41",
            ["atarijaguar"] = "27",
            ["atarijaguarcd"] = "171",
            ["pcenginecd"] = "114",
            ["pcfx"] = "72",
            ["saturn"] = "22",
            ["sg-1000"] = "109"
        };
        foreach (var (platformId, expectedId) in additionalScreenScraperIds)
        {
            Assert.True(ProviderPlatformMappings.TryGetScreenScraperId(platformId, out var actualId));
            Assert.Equal(expectedId, actualId);
        }

        Assert.Equal(new[] { "7" }, ProviderPlatformMappings.GetTheGamesDbIds("fc"));
        Assert.Equal(new[] { "6" }, ProviderPlatformMappings.GetTheGamesDbIds("sfc"));
        Assert.Equal(new[] { "21" }, ProviderPlatformMappings.GetTheGamesDbIds("megacd"));
        Assert.Equal(new[] { "10" }, ProviderPlatformMappings.GetTheGamesDbIds("ps"));
        Assert.Equal(new[] { "33" }, ProviderPlatformMappings.GetTheGamesDbIds("megadrive32x"));

        Assert.True(ProviderPlatformMappings.TryGetMobyGamesId("fc", out var fcMoby));
        Assert.Equal("22", fcMoby);
        Assert.True(ProviderPlatformMappings.TryGetMobyGamesId("sfc", out var sfcMoby));
        Assert.Equal("15", sfcMoby);
        Assert.True(ProviderPlatformMappings.TryGetMobyGamesId("megacd", out var megacdMoby));
        Assert.Equal("20", megacdMoby);
        Assert.True(ProviderPlatformMappings.TryGetMobyGamesId("ps", out var psMoby));
        Assert.Equal("6", psMoby);
        Assert.True(ProviderPlatformMappings.TryGetMobyGamesId("megadrive32x", out var x32Moby));
        Assert.Equal("21", x32Moby);
    }

}
