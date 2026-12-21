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

    private sealed record Candidate(string PrimaryTitle, string[] Aliases);

    [Fact]
    public void FilterPlausibleCandidates_RetainsCandidateWhenAlternateTitleMatches()
    {
        var candidates = new[]
        {
            new Candidate("Zelda Adventure Collection", ["The Legend of Zelda: A Link to the Past"])
        };

        var result = GameNameMatcher.FilterPlausibleCandidates(
            candidates,
            ["The Legend of Zelda A Link to the Past"],
            "The Legend of Zelda A Link to the Past",
            candidate => candidate.PrimaryTitle,
            candidate => candidate.Aliases);

        Assert.Same(candidates[0], Assert.Single(result));
    }

    [Fact]
    public void FilterPlausibleCandidates_DoesNotLetAlternateTitleBypassSequelProtection()
    {
        var candidates = new[]
        {
            new Candidate("SteamWorld Dig", ["SteamWorld Dig 2"])
        };

        var result = GameNameMatcher.FilterPlausibleCandidates(
            candidates,
            ["SteamWorld Dig 2"],
            "SteamWorld Dig 2",
            candidate => candidate.PrimaryTitle,
            candidate => candidate.Aliases);

        Assert.Empty(result);
    }

    [Fact]
    public void FilterPlausibleCandidates_ExcludesBlankPrimaryTitlesAndIgnoresBlankAliases()
    {
        var candidates = new[]
        {
            new Candidate("", ["SteamWorld Dig 2"]),
            new Candidate("SteamWorld Dig 2", ["", "   "])
        };

        var result = GameNameMatcher.FilterPlausibleCandidates(
            candidates,
            ["SteamWorld Dig 2"],
            "SteamWorld Dig 2",
            candidate => candidate.PrimaryTitle,
            candidate => candidate.Aliases);

        var match = Assert.Single(result);
        Assert.Equal("SteamWorld Dig 2", match.PrimaryTitle);
    }

    [Fact]
    public void FilterPlausibleCandidates_ReturnsEmptyForMissingSearchTermsWithoutEvaluatingCandidates()
    {
        var evaluated = false;
        var candidates = new[] { new Candidate("SteamWorld Dig 2", []) };

        var result = GameNameMatcher.FilterPlausibleCandidates(
            candidates,
            ["", "   "],
            "SteamWorld Dig 2",
            candidate =>
            {
                evaluated = true;
                return candidate.PrimaryTitle;
            });

        Assert.Empty(result);
        Assert.False(evaluated);
    }

    [Fact]
    public void FilterPlausibleCandidates_DeduplicatesAliasesWithoutChangingMatch()
    {
        var candidates = new[]
        {
            new Candidate("The Legend of Zelda", [
                "A Link to the Past",
                "A Link to the Past",
                "The Legend of Zelda"
            ])
        };

        var result = GameNameMatcher.FilterPlausibleCandidates(
            candidates,
            ["A Link to the Past"],
            "A Link to the Past",
            candidate => candidate.PrimaryTitle,
            candidate => candidate.Aliases);

        Assert.Same(candidates[0], Assert.Single(result));
    }

}
