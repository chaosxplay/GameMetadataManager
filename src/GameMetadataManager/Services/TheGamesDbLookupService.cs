using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Performs TheGamesDB candidate search, shared-policy selection, optional
/// metadata enrichment, and media retrieval.
/// </summary>
public sealed class TheGamesDbLookupService
{
    private readonly TheGamesDbCandidateSearchService _candidateSearchService;

    public TheGamesDbLookupService(TheGamesDbCandidateSearchService candidateSearchService) =>
        _candidateSearchService = candidateSearchService ??
            throw new ArgumentNullException(nameof(candidateSearchService));

    public async Task<ExternalScrapeResult?> LookupAsync(
        GameMetadata original,
        string searchTerm,
        string platformId,
        AppSettings settings,
        TheGamesDbClient? client,
        bool includeAllCandidates,
        string? selectedGameId,
        Func<IReadOnlyList<ScreenScraperGame>, string, string,
            IReadOnlyList<string>?, GameMetadata?, ScreenScraperGame?> selectCandidate,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(selectCandidate);
        if (client is null) return null;

        var includeMetadata = ProviderMetadataPolicy.ShouldIncludeMetadata(
            "TheGamesDB", settings.SourceDataCategories);
        TheGamesDbGame detail;
        if (!string.IsNullOrWhiteSpace(selectedGameId))
        {
            // A confirmed candidate is authoritative. Do not repeat the title
            // search: retrieve that exact record by TheGamesDB's stable game ID.
            var selectedDetail = await client.GetGameAsync(
                selectedGameId, cancellationToken, resolveNames: includeMetadata);
            if (selectedDetail is null) return null;
            detail = selectedDetail;
        }
        else
        {
            var candidates = await _candidateSearchService.SearchAsync(
                searchTerm, platformId, client, cancellationToken, includeAllCandidates);
            if (candidates.Count == 0) return null;

            var selected = selectCandidate(candidates.Select(game =>
                new ScreenScraperGame(game.Id, game.Title, "", "",
                    game.Players, game.Rating, game.Overview, game.ReleaseDate, "",
                    game.AlternateTitles?.ToArray() ?? [], [],
                    game.CountryVersion, game.LanguageVersion)).ToArray(),
                searchTerm, "TheGamesDB",
                GameNameMatcher.BuildSearchTerms(original, searchTerm, platformId), original);
            if (selected is null) return null;

            // Use the selected ID for authoritative details rather than relying
            // on the title-search result object.
            var selectedDetail = await client.GetGameAsync(
                selected.Id, cancellationToken, resolveNames: includeMetadata);
            if (selectedDetail is null) return null;
            detail = selectedDetail;
        }
        var wantsImages = !settings.SourceMediaCategories.TryGetValue(
                "TheGamesDB", out var mediaCategories) ||
            mediaCategories.Any(category =>
                category is "image" or "cover" or "screenshot" or "titlescreen" or "wheel" or "marquee" or "fanart");
        var images = wantsImages
            ? await client.GetImagesAsync(detail.Id, cancellationToken)
            : Array.Empty<TheGamesDbImage>();
        return TheGamesDbResultMapper.ToScrapeResult(detail, images);
    }
}
