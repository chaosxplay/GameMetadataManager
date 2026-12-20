using Xunit;
using GameMetadataManager.Services;

namespace GameMetadataManager.Tests.Services;

public sealed class GameNameMatcherTests
{
    [Fact]
    public void NormalizeTitle_RemovesChineseReleaseMarker()
    {
        var normalized = GameNameMatcher.NormalizeTitle("SteamWorld Dig 2 (Chinese)");
        Assert.Equal("steamworlddig2", normalized);
    }

    [Fact]
    public void BuildTitleCandidates_RemovesKnownReleaseTagsButPreservesMeaningfulSubtitle()
    {
        var releaseCandidates = GameNameMatcher.BuildTitleCandidates(
            "Crisis Core - Final Fantasy VII (USA) (Chinese)");
        var subtitleCandidates = GameNameMatcher.BuildTitleCandidates(
            "The Legend of Zelda (A Link to the Past)");

        Assert.Contains("Crisis Core Final Fantasy VII", releaseCandidates);
        Assert.Contains("The Legend of Zelda A Link to the Past", subtitleCandidates);
    }

    [Theory]
    [InlineData("SteamWorld Dig 2", "SteamWorld Dig")]
    [InlineData("Final Fantasy VII", "Final Fantasy VIII")]
    [InlineData("Street Fighter II", "Street Fighter III")]
    public void HasCompatibleSequelMarkers_RejectsDifferentInstallments(
        string requestedTitle, string candidateTitle)
    {
        Assert.False(GameNameMatcher.HasCompatibleSequelMarkers(requestedTitle, candidateTitle));
        Assert.Equal(0, GameNameMatcher.Score(requestedTitle, candidateTitle));
    }

    [Fact]
    public void Score_ReturnsOneForEquivalentTitles()
    {
        Assert.Equal(1, GameNameMatcher.Score(
            "The Legend of Zelda: A Link to the Past",
            "The Legend of Zelda A Link to the Past"));
    }

    [Fact]
    public void IsPlausibleCandidate_RejectsFirstGameForSequelSearch()
    {
        var plausible = GameNameMatcher.IsPlausibleCandidate(
            ["SteamWorld Dig 2 Chinese"],
            ["SteamWorld Dig"]);
        Assert.False(plausible);
    }

    [Fact]
    public void FindBest_RanksExactInstallmentAheadOfRelatedTitle()
    {
        var candidates = new[]
        {
            "SteamWorld Dig",
            "SteamWorld Dig 2",
            "SteamWorld Dig 3"
        };

        var result = GameNameMatcher.FindBest(
            candidates,
            ["SteamWorld Dig 2"],
            title => title);

        Assert.Equal("SteamWorld Dig 2", result.Candidate);
        Assert.Equal(1, result.Score);
        Assert.Equal(0, result.RunnerUpScore);
    }
}
