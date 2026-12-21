using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class ProviderAliasCoverageTests
{
    [Theory]
    [InlineData("ScreenScraper", "fc", "Nintendo NES")]
    [InlineData("TheGamesDB", "arcade", "Sammy Atomiswave")]
    [InlineData("IGDB", "ps", "PlayStation (PS1)")]
    [InlineData("MobyGames", "sfc", "SNES")]
    [InlineData("LaunchBox", "megadrive", "Sega Mega Drive")]
    public void GetAliases_ReturnsAliasesForTheSelectedProvider(
        string provider, string platformId, string expectedAlias)
    {
        var aliases = ProviderPlatformMappings.GetAliases(
            provider, platformId, platformId).ToArray();

        Assert.Contains(expectedAlias, aliases);
    }

    [Theory]
    [InlineData("ScreenScraper", false)]
    [InlineData("TheGamesDB", true)]
    [InlineData("IGDB", true)]
    [InlineData("MobyGames", false)]
    [InlineData("LaunchBox", false)]
    public void GetAliases_UsesArcadeAliasesOnlyWhenConfiguredForProvider(
        string provider, bool expectsAtomiswaveAlias)
    {
        var aliases = ProviderPlatformMappings.GetAliases(
            provider, "arcade", "Arcade").ToArray();

        Assert.Equal(expectsAtomiswaveAlias,
            aliases.Contains("Sammy Atomiswave", StringComparer.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("fc")]
    [InlineData("arcade")]
    [InlineData("ps2")]
    [InlineData("PSP")]
    public void SupportsLibretroPlatform_RecognizesMappedPlatforms(string platformId)
    {
        Assert.True(ArtworkSourceClient.SupportsLibretroPlatform(platformId));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("unknown-platform")]
    public void SupportsLibretroPlatform_RejectsUnsupportedPlatforms(string? platformId)
    {
        Assert.False(ArtworkSourceClient.SupportsLibretroPlatform(platformId));
    }
}
