using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class SupplementalSearchPlatformPolicyTests
{
    [Theory]
    [InlineData("ScreenScraper")]
    [InlineData("TheGamesDB")]
    [InlineData("IGDB")]
    [InlineData("MobyGames")]
    [InlineData("Steam")]
    [InlineData("GOG")]
    [InlineData("SteamGridDB")]
    [InlineData("LaunchBox")]
    [InlineData("ArcadeDB")]
    public void PlatformIsRequiredForEveryFuzzySearchProvider(string provider)
    {
        Assert.True(SupplementalSearchPlatformPolicy.RequiresPlatform(provider));
    }

    [Fact]
    public void PlatformIsNotRequiredWhenProviderIsMissing()
    {
        Assert.False(SupplementalSearchPlatformPolicy.RequiresPlatform(""));
    }

    [Theory]
    [InlineData("Steam", false)]
    [InlineData("GOG", false)]
    [InlineData("SteamGridDB", false)]
    [InlineData("ScreenScraper", true)]
    [InlineData("TheGamesDB", true)]
    [InlineData("IGDB", true)]
    [InlineData("MobyGames", true)]
    [InlineData("LaunchBox", true)]
    [InlineData("ArcadeDB", true)]
    public void PlatformFilterCapabilityIsProviderSpecific(string provider, bool expected)
    {
        Assert.Equal(expected, SupplementalSearchPlatformPolicy.SupportsPlatformFilter(provider));
    }

    [Theory]
    [InlineData("Steam", "gba", true)]
    [InlineData("GOG", "arcade", true)]
    [InlineData("SteamGridDB", "psvita", true)]
    [InlineData("ScreenScraper", "gba", true)]
    [InlineData("GameTDB", "nds", true)]
    [InlineData("GameTDB", "gba", false)]
    public void PlatformSelectionRespectsFilterCapabilityAndProviderSupport(
        string provider, string platformId, bool expected)
    {
        Assert.Equal(expected,
            SupplementalSearchPlatformPolicy.AllowsPlatformSelection(provider, platformId));
    }

    [Theory]
    [InlineData("Steam")]
    [InlineData("GOG")]
    [InlineData("SteamGridDB")]
    public void PlatformSelectionIsAllowedWithoutFilterEvenForUnlistedPlatforms(string provider)
    {
        Assert.True(SupplementalSearchPlatformPolicy.AllowsPlatformSelection(provider, "gba"));
    }

    [Fact]
    public void ProviderMatchingIsCaseInsensitive()
    {
        Assert.True(SupplementalSearchPlatformPolicy.RequiresPlatform("arcadedb"));
        Assert.True(SupplementalSearchPlatformPolicy.RequiresPlatform("screenscraper"));
    }
}
