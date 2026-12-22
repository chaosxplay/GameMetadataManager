using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Runs provider-neutral candidate retrieval and matching through the shared
/// GameNameMatcher and GameMatchDecisionPolicy implementations.
/// Provider-specific API queries and UI selection remain outside this service.
/// </summary>
public sealed class ProviderCandidateMatchingService
{
    private readonly Action<string> _log;
    private readonly Func<GameMetadata, string, string?> _manualSelectionResolver;

    public ProviderCandidateMatchingService(
        Action<string> log,
        Func<GameMetadata, string, string?> manualSelectionResolver)
    {
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _manualSelectionResolver = manualSelectionResolver ??
            throw new ArgumentNullException(nameof(manualSelectionResolver));
    }

    public async Task<IReadOnlyList<T>> SearchCandidatesAsync<T>(
        GameMetadata game, string fallbackSearchTerm, string platformId,
        Func<string, CancellationToken, Task<IReadOnlyList<T>>> search,
        Func<T, string> getId, Func<T, string> getTitle,
        CancellationToken cancellationToken)
        where T : class
    {
        var terms = GameNameMatcher.BuildSearchTerms(game, fallbackSearchTerm, platformId);
        var results = new List<T>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var term in terms)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var matches = await search(term, cancellationToken);
            var beforeCount = results.Count;
            foreach (var match in matches)
            {
                var id = getId(match);
                if (string.IsNullOrWhiteSpace(id) || seen.Add(id))
                    results.Add(match);
            }
            _log(UiText.Format("MainForm_Message_110", platformId, term,
                matches.Count, results.Count - beforeCount, results.Count));

            // Search every safe title variant before deciding uniqueness. Stopping
            // after an early apparent winner can hide a duplicate regional edition
            // returned by a later query and cause an incomplete candidate set to be selected automatically.
        }
        return results;
    }

    public ScreenScraperGame? SelectCandidate(
        IReadOnlyList<ScreenScraperGame> candidates, string searchTerm, string provider,
        IReadOnlyList<string>? searchTerms, GameMetadata? original)
    {
        if (candidates.Count == 0)
            return null;

        var manualSelectionId = original is null ? null : _manualSelectionResolver(original, provider);
        if (!string.IsNullOrWhiteSpace(manualSelectionId) && original is not null)
        {
            var manuallySelected = candidates.FirstOrDefault(candidate =>
                candidate.Id.Equals(manualSelectionId, StringComparison.OrdinalIgnoreCase));
            if (manuallySelected is not null)
            {
                _log(UiText.Format("PendingReview_Log_Confirmed", provider, original.Name, manuallySelected.Name));
                return manuallySelected;
            }
            _log(UiText.Format("PendingReview_Log_CandidateMissing", provider, original.Name, manualSelectionId));
            return null;
        }

        var terms = searchTerms ?? [searchTerm];
        var decision = GameMatchDecisionPolicy.Evaluate(
            candidates, terms, searchTerm,
            candidate => candidate.Name,
            candidate => candidate.AlternateNames);

        if (decision.Kind == GameMatchDecisionKind.NoCandidates)
        {
            _log(UiText.Format("MainForm_Message_104", provider, searchTerm, 0, ""));
            return null;
        }

        var rankingSummary = string.Join("；", decision.RankedCandidates.Take(3)
            .Select((item, index) => UiText.Format(
                "MainForm_Message_103", index + 1, item.Candidate.Name, item.Score, item.MatchedTitle)));
        _log(UiText.Format("MainForm_Message_104", provider,
            searchTerm, decision.RankedCandidates.Count, rankingSummary));

        if (decision.Kind != GameMatchDecisionKind.UniqueExactMatch || decision.Selected is null)
        {
            // Normal scraping skips ambiguous and fuzzy-only results without opening manual selection.
            _log(UiText.Format("MainForm_Message_107", provider));
            return null;
        }

        _log(UiText.Format("MainForm_Message_105", provider, searchTerm,
            decision.Selected.Candidate.Name, decision.Selected.Score));
        return decision.Selected.Candidate;
    }
}
