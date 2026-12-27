using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class SourceProviderPlatformSupportTests
{
    [Fact]
    public void ArcadeDb_IsAvailableForTheCanonicalArcadePlatform()
    {
        var providers = SourceProviderPlatformSupport.GetAvailableProviders("arcade");

        Assert.Contains(providers, provider => provider.Name == "ArcadeDB");
    }

    [Theory]
    [InlineData("gba")]
    [InlineData("fc")]
    [InlineData("ps")]
    public void ArcadeDb_IsNotAvailableForNonArcadePlatforms(string platformId)
    {
        var providers = SourceProviderPlatformSupport.GetAvailableProviders(platformId);

        Assert.DoesNotContain(providers, provider => provider.Name == "ArcadeDB");
    }

    [Fact]
    public void ArcadeDb_PlatformCheckIsCaseInsensitive()
    {
        Assert.True(SourceProviderPlatformSupport.IsSupported("ArcadeDB", "ARCADE"));
    }

    [Fact]
    public void OtherProviderPlatformRestrictionsRemainUnchanged()
    {
        Assert.Contains(SourceProviderPlatformSupport.GetAvailableProviders("nds"),
            provider => provider.Name == "GameTDB");
        Assert.DoesNotContain(SourceProviderPlatformSupport.GetAvailableProviders("gba"),
            provider => provider.Name == "GameTDB");
    }
}
