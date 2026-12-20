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
}
