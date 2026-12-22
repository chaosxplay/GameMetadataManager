using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Retrieves and filters TheGamesDB candidates using the existing title-normalization
/// and plausibility rules. Provider selection and UI orchestration remain in MainForm.
/// </summary>
public sealed class TheGamesDbCandidateSearchService
{
    private readonly Action<string> _log;

    public TheGamesDbCandidateSearchService(Action<string> log)
    {
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    public async Task<IReadOnlyList<TheGamesDbGame>> SearchAsync(
        GameMetadata game, string fallbackSearchTerm, string platformId,
        TheGamesDbClient client, CancellationToken cancellationToken,
        bool includeAllCandidates = false)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentException.ThrowIfNullOrWhiteSpace(fallbackSearchTerm);
        ArgumentException.ThrowIfNullOrWhiteSpace(platformId);
        ArgumentNullException.ThrowIfNull(client);

        var searchTerms = new List<string>();
        void AddTerm(string value)
        {
            var term = GameNameMatcher.CleanTitle(value);
            if (term.Length >= 2 && !searchTerms.Contains(term, StringComparer.OrdinalIgnoreCase))
                searchTerms.Add(term);
        }

        // Keep the raw ROM title first, then search a canonical title with
        // release/language suffixes removed. Natural full-text search can
        // return games matching only one generic word, so add a distinctive
        // trailing-token phrase as a separate recall query (e.g. "Ghost Sparta").
        AddTerm(fallbackSearchTerm);
        var titleVariants = GameNameMatcher.BuildTitleCandidates(fallbackSearchTerm);
        foreach (var variant in titleVariants) AddTerm(variant);
        var canonical = titleVariants.LastOrDefault() ?? fallbackSearchTerm;
        var ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "the", "and", "for", "with", "from", "into", "onto", "over",
            "under", "this", "that", "a", "an", "of", "to", "in", "on", "at", "by"
        };
        var tokens = System.Text.RegularExpressions.Regex.Split(
                GameNameMatcher.CleanTitle(canonical), @"[^\p{L}\p{N}]+")
            .Where(token => token.Length >= 2 && !ignored.Contains(token))
            .ToArray();
        if (tokens.Length >= 2) AddTerm(string.Join(" ", tokens));
        if (tokens.Length >= 3) AddTerm(string.Join(" ", tokens.TakeLast(2)));

        var results = new List<TheGamesDbGame>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var term in searchTerms)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var matches = await client.SearchGamesAsync(term, platformId, cancellationToken);
            var beforeCount = results.Count;
            foreach (var match in matches)
            {
                if (!string.IsNullOrWhiteSpace(match.Id) && seen.Add(match.Id))
                    results.Add(match);
            }
            _log(UiText.Format("MainForm_Message_110", platformId, term,
                matches.Count, results.Count - beforeCount, results.Count));
        }

        // Keep sequel identity and title plausibility in the shared matcher.
        // TheGamesDB supplies aliases; its primary title remains authoritative
        // for installment identity so a generic alias cannot bypass the check.
        if (includeAllCandidates) return results.ToArray();
        return results.Where(candidate =>
        {
            var candidateTitles = (candidate.AlternateTitles ?? Array.Empty<string>())
                .Append(candidate.Title)
                .Where(title => !string.IsNullOrWhiteSpace(title))
                .ToArray();
            return GameNameMatcher.IsPlausibleCandidate(
                searchTerms, canonical, candidate.Title, candidateTitles);
        }).ToArray();
    }
}
