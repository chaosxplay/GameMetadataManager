using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class GameMatchDecisionPolicyTests
{
    private sealed record Candidate(string Id, string Title, string[] Aliases);

    private static GameMatchDecision<Candidate> Evaluate(
        IEnumerable<Candidate> candidates, string title) =>
        GameMatchDecisionPolicy.Evaluate(
            candidates,
            GameNameMatcher.BuildTitleCandidates(title),
            title,
            candidate => candidate.Title,
            candidate => candidate.Aliases);

    [Fact]
    public void Evaluate_ReturnsNoCandidates_WhenNothingIsPlausible()
    {
        var result = Evaluate(
            [new Candidate("1", "Super Mario World", [])],
            "Metroid Prime");

        Assert.Equal(GameMatchDecisionKind.NoCandidates, result.Kind);
        Assert.Null(result.Selected);
        Assert.Empty(result.RankedCandidates);
    }

    [Fact]
    public void Evaluate_SelectsOneExactTitle_WithoutRequiringManualReview()
    {
        var exact = new Candidate("2", "SteamWorld Dig 2", []);
        var result = Evaluate(
            [new Candidate("1", "SteamWorld Dig", []), exact],
            "SteamWorld Dig 2");

        Assert.Equal(GameMatchDecisionKind.UniqueExactMatch, result.Kind);
        Assert.Equal("2", result.Selected?.Candidate.Id);
        Assert.Equal(1d, result.Selected?.Score);
    }

    [Fact]
    public void Evaluate_DefersFuzzyOnlyWinner_ToManualReview()
    {
        var result = Evaluate(
            [new Candidate("1", "The Legend of Zelda: A Link to the Past", [])],
            "Legend of Zelda Link to the Past");

        Assert.Equal(GameMatchDecisionKind.ManualReviewRequired, result.Kind);
        Assert.Null(result.Selected);
        Assert.Single(result.RankedCandidates);
    }

    [Fact]
    public void Evaluate_DefersTwoExactRegionalRecords_ToManualReview()
    {
        var result = Evaluate(
            [
                new Candidate("us", "Sonic the Hedgehog", []),
                new Candidate("jp", "Sonic the Hedgehog", [])
            ],
            "Sonic the Hedgehog");

        Assert.Equal(GameMatchDecisionKind.ManualReviewRequired, result.Kind);
        Assert.Null(result.Selected);
        Assert.Equal(2, result.RankedCandidates.Count);
        Assert.All(result.RankedCandidates, item => Assert.Equal(1d, item.Score));
    }

    [Fact]
    public void Evaluate_AllowsExactAlternateTitleMatch()
    {
        var candidate = new Candidate(
            "1", "Zelda Adventure Collection",
            ["The Legend of Zelda: A Link to the Past"]);

        var result = Evaluate([candidate], "The Legend of Zelda: A Link to the Past");

        Assert.Equal(GameMatchDecisionKind.UniqueExactMatch, result.Kind);
        Assert.Equal("1", result.Selected?.Candidate.Id);
        Assert.Equal("The Legend of Zelda: A Link to the Past", result.Selected?.MatchedTitle);
    }

    [Fact]
    public void Evaluate_RejectsDifferentSequelEvenWhenOtherTokensMatch()
    {
        var result = Evaluate(
            [new Candidate("1", "SteamWorld Dig", ["SteamWorld Dig 2"])],
            "SteamWorld Dig 2");

        Assert.Equal(GameMatchDecisionKind.NoCandidates, result.Kind);
    }

    [Fact]
    public void Evaluate_ReturnsNoCandidates_WhenSearchTermsAreBlank()
    {
        var evaluated = false;
        var result = GameMatchDecisionPolicy.Evaluate(
            [new Candidate("1", "Sonic the Hedgehog", [])],
            ["", "  "],
            "Sonic the Hedgehog",
            candidate =>
            {
                evaluated = true;
                return candidate.Title;
            });

        Assert.Equal(GameMatchDecisionKind.NoCandidates, result.Kind);
        Assert.False(evaluated);
    }
}

    [Fact]
    public void Evaluate_UsesNormalizedTitleEqualityForUniqueExactMatch()
    {
        var candidate = new Candidate("normalized", "  SONIC_the-Hedgehog!  ", []);
        var result = Evaluate([candidate], "Sonic the Hedgehog");

        Assert.Equal(GameMatchDecisionKind.UniqueExactMatch, result.Kind);
        Assert.Equal("normalized", result.Selected?.Candidate.Id);
        Assert.Equal(1d, result.Selected?.Score);
    }

    [Fact]
    public void Evaluate_RequiresManualReview_WhenDifferentRecordsShareAnExactAlternateTitle()
    {
        var result = Evaluate(
        [
            new Candidate("regional-us", "Sonic the Hedgehog (USA)", ["Sonic the Hedgehog"]),
            new Candidate("regional-jp", "Sonic the Hedgehog (Japan)", ["Sonic the Hedgehog"])
        ],
        "Sonic the Hedgehog");

        Assert.Equal(GameMatchDecisionKind.ManualReviewRequired, result.Kind);
        Assert.Null(result.Selected);
        Assert.Equal(2, result.RankedCandidates.Count);
        Assert.All(result.RankedCandidates, item => Assert.Equal(1d, item.Score));
    }

    [Fact]
    public void Evaluate_SelectsOneExactMatch_WhenOtherPlausibleCandidatesAreOnlyFuzzyMatches()
    {
        var exact = new Candidate("exact", "Sonic the Hedgehog", []);
        var fuzzy = new Candidate("fuzzy", "Sonic Hedgehog Adventure", []);
        var result = Evaluate([fuzzy, exact], "Sonic the Hedgehog");

        Assert.Equal(GameMatchDecisionKind.UniqueExactMatch, result.Kind);
        Assert.Equal("exact", result.Selected?.Candidate.Id);
        Assert.Equal(2, result.RankedCandidates.Count);
    }

    [Fact]
    public void Evaluate_DoesNotTreatRepeatedSearchTermsAsMultipleExactCandidates()
    {
        var exact = new Candidate("exact", "Sonic the Hedgehog", []);
        var result = GameMatchDecisionPolicy.Evaluate(
            [exact],
            ["Sonic the Hedgehog", "sonic the hedgehog", "Sonic_the_Hedgehog"],
            "Sonic the Hedgehog",
            candidate => candidate.Title);

        Assert.Equal(GameMatchDecisionKind.UniqueExactMatch, result.Kind);
        Assert.Equal("exact", result.Selected?.Candidate.Id);
        Assert.Single(result.RankedCandidates);
    }

    [Fact]
    public void Evaluate_ConsidersAllAliasesButKeepsOneProviderRecordAsOneCandidate()
    {
        var candidate = new Candidate(
            "one-record", "Sonic Origins",
            ["Sonic the Hedgehog", "Sonic The Hedgehog"]);

        var result = Evaluate([candidate], "Sonic the Hedgehog");

        Assert.Equal(GameMatchDecisionKind.UniqueExactMatch, result.Kind);
        Assert.Equal("one-record", result.Selected?.Candidate.Id);
        Assert.Single(result.RankedCandidates);
    }
}
