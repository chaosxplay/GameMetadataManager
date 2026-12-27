using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class SupplementalSearchPlatformPolicyTests
{
    [Theory]
    [InlineData("ArcadeDB")]
    [InlineData("LaunchBox")]
    public void PlatformIsRequiredForPlatformBoundProviders(string provider)
    {
        Assert.True(SupplementalSearchPlatformPolicy.RequiresPlatform(provider));
    }

    [Theory]
    [InlineData("ScreenScraper")]
    [InlineData("TheGamesDB")]
    [InlineData("IGDB")]
    [InlineData("MobyGames")]
    [InlineData("Steam")]
    [InlineData("GOG")]
    [InlineData("SteamGridDB")]
    public void PlatformIsOptionalForTitleSearchProviders(string provider)
    {
        Assert.False(SupplementalSearchPlatformPolicy.RequiresPlatform(provider));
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
        Assert.False(SupplementalSearchPlatformPolicy.RequiresPlatform("screenscraper"));
    }
}
