namespace GameMetadataManager.Services;

/// <summary>
/// Describes the first-stage outcome of provider-independent candidate ranking.
/// A fuzzy or tied result is deliberately deferred to the second-stage review UI.
/// </summary>
public enum GameMatchDecisionKind
{
    NoCandidates,
    UniqueExactMatch,
    ManualReviewRequired
}

/// <summary>A candidate and its best score against the supplied ROM title variants.</summary>
public sealed record RankedGameMatch<T>(T Candidate, double Score, string MatchedTitle);

/// <summary>The deterministic outcome used by every provider's first matching stage.</summary>
public sealed record GameMatchDecision<T>(
    GameMatchDecisionKind Kind,
    RankedGameMatch<T>? Selected,
    IReadOnlyList<RankedGameMatch<T>> RankedCandidates);

/// <summary>
/// Applies shared plausibility rules, then permits automatic selection only
/// when exactly one provider candidate has a normalized exact-title match.
/// All other plausible results are retained for explicit second-stage review.
/// </summary>
public static class GameMatchDecisionPolicy
{
    public static GameMatchDecision<T> Evaluate<T>(
        IEnumerable<T> candidates,
        IEnumerable<string> searchTerms,
        string primarySearchTitle,
        Func<T, string> getPrimaryTitle,
        Func<T, IEnumerable<string>>? getAlternateTitles = null)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(searchTerms);
        ArgumentNullException.ThrowIfNull(getPrimaryTitle);

        var terms = searchTerms
            .Where(term => !string.IsNullOrWhiteSpace(term))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (terms.Length == 0 || string.IsNullOrWhiteSpace(primarySearchTitle))
            return new(GameMatchDecisionKind.NoCandidates, null, []);

        var plausible = GameNameMatcher.FilterPlausibleCandidates(
            candidates, terms, primarySearchTitle, getPrimaryTitle, getAlternateTitles);
        if (plausible.Count == 0)
            return new(GameMatchDecisionKind.NoCandidates, null, []);

        var ranked = plausible.Select(candidate =>
        {
            var titles = (getAlternateTitles?.Invoke(candidate) ?? [])
                .Append(getPrimaryTitle(candidate))
                .Where(title => !string.IsNullOrWhiteSpace(title))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var matchedTitle = titles
                .Select(title => (Title: title, Score: GameNameMatcher.ScoreBest(terms, [title])))
                .OrderByDescending(item => item.Score)
                .First();
            return new RankedGameMatch<T>(candidate, matchedTitle.Score, matchedTitle.Title);
        })
        .OrderByDescending(item => item.Score)
        .ThenBy(item => getPrimaryTitle(item.Candidate), StringComparer.OrdinalIgnoreCase)
        .ToArray();

        // Exact means normalized title equality, not merely a high fuzzy score.
        // Two provider records with the same exact title remain ambiguous (for
        // example, separate regional editions) and must be reviewed by the user.
        var exactMatches = ranked.Where(item => item.Score >= 1d).ToArray();
        if (exactMatches.Length == 1)
            return new(GameMatchDecisionKind.UniqueExactMatch, exactMatches[0], ranked);

        return new(GameMatchDecisionKind.ManualReviewRequired, null, ranked);
    }
}
