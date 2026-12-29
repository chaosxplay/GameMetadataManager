using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class ArcadeMameTitleResolutionTests
{
    [Theory]
    [InlineData("aof2.zip", "Art of Fighting 2")]
    [InlineData("altbeastj.zip", "Altered Beast")]
    public void TryGetSteamGridSearchTitle_ResolvesArcadeRomSetToCatalogTitle(
        string romFileName, string expectedTitle)
    {
        Assert.True(MameMachineIndex.TryGetSteamGridSearchTitle(romFileName, out var title));
        Assert.Equal(expectedTitle, title);
    }

    [Fact]
    public void GetSearchTitleCandidates_SplitsMameAlternateTitlesIntoIndependentQueries()
    {
        var candidates = MameMachineIndex.GetSearchTitleCandidates("aof2.zip");

        Assert.Contains("Art of Fighting 2", candidates);
        Assert.Contains("Ryuuko no Ken 2", candidates);
    }
}
