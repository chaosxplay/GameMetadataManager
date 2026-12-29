using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class GameNameMatcherRegressionTests
{
    [Theory]
    [InlineData("Crisis Core Final Fantasy VII (USA, Australia)", "Crisis Core Final Fantasy VII")]
    [InlineData("Patapon 2 (EU) (Chinese)", "Patapon 2")]
    [InlineData("Ridge Racer 2 (En,Fr,De,Es,It,Nl)", "Ridge Racer 2")]
    public void BuildTitleCandidates_RemovesCombinedBracketedTags(
        string input, string expected)
    {
        Assert.Contains(expected, GameNameMatcher.BuildTitleCandidates(input));
    }

    [Theory]
    [InlineData("Game (USA)", "Game")]
    [InlineData("Game (USA) (Chinese)", "Game")]
    [InlineData("Game [Rev 1]", "Game")]
    [InlineData("Game (Japan) [En,Ja]", "Game")]
    [InlineData("Game (Subtitle [Nested])", "Game")]
    [InlineData("Patapon 2 EU Chinese", "Patapon 2 EU Chinese")]
    public void BuildTitleCandidates_RemovesAllBracketedContent(
        string input, string expected)
    {
        Assert.Equal([expected], GameNameMatcher.BuildTitleCandidates(input));
    }

    [Fact]
    public void RemoveBracketedContent_PreservesRomFileExtension()
    {
        Assert.Equal("Game.zip",
            GameNameMatcher.RemoveBracketedContent("Game (USA) [Rev 1].zip"));
    }

    [Fact]
    public void CleanTitle_RemovesBracketedContentBeforeNormalizingSeparators()
    {
        Assert.Equal("Final Fantasy VII",
            GameNameMatcher.CleanTitle("Final_Fantasy.VII (USA) [CHS]"));
    }

    [Fact]
    public void NormalizeTitle_RemovesNestedParenthesesAndSquareBrackets()
    {
        Assert.Equal("game",
            GameNameMatcher.NormalizeTitle("Game (Subtitle [USA])"));
    }

    [Fact]
    public void ScoreFuzzySearch_IgnoresAllBracketedQueryAndCandidateContent()
    {
        Assert.Equal(1, GameNameMatcher.ScoreFuzzySearch(
            "Game (2) [USA]", ["Game (Special Edition) [Rev 1]"]));
    }

    [Fact]
    public void NormalizeTitle_AppliesUnicodeCompatibilityNormalization()
    {
        Assert.Equal("finalfantasy7",
            GameNameMatcher.NormalizeTitle("Ｆｉｎａｌ Ｆａｎｔａｓｙ ７"));
    }

    [Theory]
    [InlineData("Final Fantasy 2nd", "Final Fantasy II", true)]
    [InlineData("Street Fighter III", "Street Fighter 3", true)]
    [InlineData("NBA 2K24", "NBA 2K23", false)]
    [InlineData("Game 10", "Game 9", false)]
    [InlineData("Game", "Game 2", false)]
    public void HasCompatibleSequelMarkers_HandlesOrdinalsRomanNumeralsAndSeriesIds(
        string requested, string candidate, bool expected)
    {
        Assert.Equal(expected,
            GameNameMatcher.HasCompatibleSequelMarkers(requested, candidate));
    }

    [Fact]
    public void BuildTokenPrefixes_IgnoresGenericWordsAndDeduplicatesTokens()
    {
        var prefixes = GameNameMatcher.BuildTokenPrefixes(
            ["The Legend of Zelda", "Zelda: The Wind Waker"]);

        Assert.Contains("lege", prefixes);
        Assert.Contains("zeld", prefixes);
        Assert.Contains("wind", prefixes);
        Assert.DoesNotContain("the", prefixes);
        Assert.Equal(prefixes.Count, prefixes.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void IsPlausibleCandidate_RejectsFirstInstallmentForSequelSearch()
    {
        Assert.False(GameNameMatcher.IsPlausibleCandidate(
            ["Exit 2"], ["Exit"]));
    }

    [Fact]
    public void IsPlausibleCandidate_RejectsShortSingleTokenOverlap()
    {
        Assert.False(GameNameMatcher.IsPlausibleCandidate(
            ["The Amazing Spider-Man"], ["Man"]));
    }

    [Fact]
    public void FilterPlausibleCandidates_UsesAlternateTitlesButKeepsSequelIdentity()
    {
        var candidates = new[]
        {
            new Candidate("Game Alpha", ["Game One"]),
            new Candidate("Game Alpha 2 Special Edition", ["Game Alpha 2"]),
            new Candidate("Unrelated", ["Completely Different"])
        };

        var filtered = GameNameMatcher.FilterPlausibleCandidates(
            candidates,
            ["Game Alpha 2"],
            "Game Alpha 2",
            candidate => candidate.Title,
            candidate => candidate.Aliases);

        Assert.Equal("Game Alpha 2 Special Edition", Assert.Single(filtered).Title);
    }

    [Fact]
    public void ScoreBest_ReturnsZeroForEmptyTermsOrTitles()
    {
        Assert.Equal(0, GameNameMatcher.ScoreBest([], ["Some Game"]));
        Assert.Equal(0, GameNameMatcher.ScoreBest(["Some Game"], []));
    }

    [Fact]
    public void FindBest_ReturnsEmptyResultWhenThereAreNoCandidates()
    {
        var result = GameNameMatcher.FindBest(
            Array.Empty<string>(), ["Some Game"], title => title);

        Assert.Null(result.Candidate);
        Assert.Equal(0, result.Score);
        Assert.Equal(0, result.RunnerUpScore);
    }

    [Fact]
    public void ScoreFuzzySearch_RanksSingleWordMatchesAmongProviderReturnedTitles()
    {
        var results = new[]
        {
            "Soul Stone",
            "Chrono Trigger",
            "Inazuma Eleven GO 2: Chrono Stone"
        };

        var ranked = results
            .Select((title, index) => new
            {
                Title = title,
                Index = index,
                Score = GameNameMatcher.ScoreFuzzySearch("Eleven", [title])
            })
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Index)
            .ToArray();

        Assert.Equal("Inazuma Eleven GO 2: Chrono Stone", ranked[0].Title);
        Assert.True(ranked[0].Score > 0.8);
        Assert.Equal(0, GameNameMatcher.ScoreFuzzySearch("Eleven", []));
    }

    [Fact]
    public void ScoreFuzzySearch_ProtectsTwoKSeriesInstallments()
    {
        var correct = GameNameMatcher.ScoreFuzzySearch("NBA 2K24", ["NBA 2K24"]);
        var wrong = GameNameMatcher.ScoreFuzzySearch("NBA 2K24", ["NBA 2K23"]);

        Assert.Equal(1, correct);
        Assert.True(wrong < 0.2);
    }

    [Fact]
    public void ScoreFuzzySearch_PrioritizesCompleteTitleAndCompatibleInstallment()
    {
        var exact = GameNameMatcher.ScoreFuzzySearch(
            "Inazuma Eleven GO 2: Chrono Stone",
            ["Inazuma Eleven GO 2: Chrono Stone"]);
        var partial = GameNameMatcher.ScoreFuzzySearch(
            "Inazuma Eleven GO 2: Chrono Stone",
            ["Inazuma Eleven GO 2"]);
        var wrongInstallment = GameNameMatcher.ScoreFuzzySearch(
            "SteamWorld Dig 2",
            ["SteamWorld Dig 3"]);

        Assert.Equal(1, exact);
        Assert.True(exact > partial);
        Assert.True(wrongInstallment < 0.2);
    }

    private sealed record Candidate(string Title, IReadOnlyList<string> Aliases);


}
