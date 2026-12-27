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

    [Fact]
    public void ProviderMatchingIsCaseInsensitive()
    {
        Assert.True(SupplementalSearchPlatformPolicy.RequiresPlatform("arcadedb"));
        Assert.False(SupplementalSearchPlatformPolicy.RequiresPlatform("screenscraper"));
    }
}
