using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Coordinates the remaining catalog-provider lookup flows that have not yet
/// moved behind provider-specific lookup services. Candidate policy remains
/// delegated to ProviderCandidateMatchingService; UI selection remains in MainForm.
/// </summary>
public sealed class CatalogProviderLookupService
{
    private readonly ProviderCandidateMatchingService _candidateMatching;

    public CatalogProviderLookupService(ProviderCandidateMatchingService candidateMatching) =>
        _candidateMatching = candidateMatching ?? throw new ArgumentNullException(nameof(candidateMatching));

    public async Task<ExternalScrapeResult?> LookupArcadeDbAsync(
        GameMetadata original,
        string platformId,
        string searchTerm,
        bool hasManualSearchTerm,
        string? selectedRomSetId,
        AppSettings settings,
        ArcadeDbClient? client,
        Action<string> log,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(log);
        if (client is null) return null;

        var needsExtendedMedia = settings.SourceMediaCategories.TryGetValue("ArcadeDB", out var arcadeCategories) &&
            arcadeCategories.Any(category =>
                category.Equals("manual", StringComparison.OrdinalIgnoreCase) ||
                category.Equals("fanart", StringComparison.OrdinalIgnoreCase) ||
                category.Equals("wheel", StringComparison.OrdinalIgnoreCase) ||
                category.Equals("bezel", StringComparison.OrdinalIgnoreCase));
        var romSearchName = hasManualSearchTerm ? searchTerm :
            (string.IsNullOrWhiteSpace(original.FileName) ? original.RomPath : original.FileName);
        var result = !string.IsNullOrWhiteSpace(selectedRomSetId)
            ? await client.LookupRomSetAsync(
                platformId, selectedRomSetId, needsExtendedMedia, cancellationToken)
            : await client.LookupRomSetAsync(
                platformId, romSearchName, needsExtendedMedia, cancellationToken);
        if (string.IsNullOrWhiteSpace(selectedRomSetId) && !hasManualSearchTerm &&
            result is null && MameMachineIndex.TryGetMachine(
                string.IsNullOrWhiteSpace(original.FileName) ? original.RomPath : original.FileName,
                out var mameMachine) &&
            !string.IsNullOrWhiteSpace(mameMachine?.CloneOf))
        {
            log(UiText.Format("MainForm_Message_101", mameMachine.CloneOf));
            result = await client.LookupRomSetAsync(
                platformId, mameMachine.CloneOf, needsExtendedMedia, cancellationToken);
        }

        return result is null ? null : ArcadeDbResultMapper.ToScrapeResult(result);
    }

    public async Task<ExternalScrapeResult?> LookupIgdbAsync(
        GameMetadata original,
        string searchTerm,
        string platformId,
        IgdbClient? client,
        string? selectedGameId,
        Func<IReadOnlyList<ScreenScraperGame>, string, string, IReadOnlyList<string>?, GameMetadata?, ScreenScraperGame?> selectCandidate,
        CancellationToken cancellationToken)
    {
        if (client is null) return null;
        if (!string.IsNullOrWhiteSpace(selectedGameId))
        {
            // Manual candidate confirmation is keyed by the IGDB game ID.
            // Fetch that exact record rather than depending on another search.
            var selectedDetail = await client.GetGameByIdAsync(selectedGameId, cancellationToken);
            return selectedDetail is null
                ? null : ExternalProviderResultMapper.FromIgdb(selectedDetail);
        }

        var candidates = await _candidateMatching.SearchCandidatesAsync(
            original, searchTerm, platformId,
            (term, token) => client.SearchGamesAsync(term, platformId, token),
            game => game.Id, game => game.Name, cancellationToken);
        if (candidates.Count == 0) return null;

        var selected = selectCandidate(
            candidates.Select(game => new ScreenScraperGame(
                game.Id, game.Name, game.Developers, game.Publishers, "",
                game.Rating, FirstNonEmpty(game.Summary, game.Storyline),
                game.ReleaseDate, game.Genres, game.AlternateNames?.ToArray() ?? [], []))
                .ToArray(),
            searchTerm, "IGDB",
            GameNameMatcher.BuildSearchTerms(original, searchTerm, platformId), original);
        if (selected is null) return null;

        var detail = candidates.First(game =>
            game.Id == selected.Id);
        return detail is null ? null : ExternalProviderResultMapper.FromIgdb(detail);
    }

    public ExternalScrapeResult? CreateIgdbResult(
        IReadOnlyList<IgdbGame> candidates,
        string searchTerm,
        GameMetadata original,
        string platformId,
        Func<IReadOnlyList<ScreenScraperGame>, string, string, IReadOnlyList<string>?, GameMetadata?, ScreenScraperGame?> selectCandidate)
    {
        if (candidates.Count == 0) return null;
        var selected = selectCandidate(
            candidates.Select(game => new ScreenScraperGame(
                game.Id, game.Name, game.Developers, game.Publishers, "",
                game.Rating, FirstNonEmpty(game.Summary, game.Storyline),
                game.ReleaseDate, game.Genres, game.AlternateNames?.ToArray() ?? [],
                SupplementalCandidateSearchService.ToReviewMediaAssets(game.MediaUrls)))
                .ToArray(),
            searchTerm, "IGDB",
            GameNameMatcher.BuildSearchTerms(original, searchTerm, platformId), original);
        if (selected is null) return null;

        var detail = candidates.First(game =>
            game.Id == selected.Id);
        return detail is null ? null : ExternalProviderResultMapper.FromIgdb(detail);
    }

    public async Task<ExternalScrapeResult?> LookupMobyGamesAsync(
        GameMetadata original,
        string searchTerm,
        string platformId,
        MobyGamesClient? client,
        string? selectedGameId,
        Func<IReadOnlyList<ScreenScraperGame>, string, string, IReadOnlyList<string>?, GameMetadata?, ScreenScraperGame?> selectCandidate,
        CancellationToken cancellationToken)
    {
        if (client is null) return null;
        if (!string.IsNullOrWhiteSpace(selectedGameId))
        {
            // The confirmed MobyGames ID is authoritative. Resolve the
            // source-specific platform from GMM's platform ID for artwork.
            var selectedDetail = await client.GetGameByIdAsync(
                selectedGameId, platformId, cancellationToken);
            return selectedDetail is null
                ? null : ExternalProviderResultMapper.FromMobyGames(
                    selectedDetail, selectedDetail.ReleaseDate);
        }

        var candidates = await _candidateMatching.SearchCandidatesAsync(
            original, searchTerm, platformId,
            (term, token) => client.SearchGamesAsync(term, platformId, token),
            game => game.Id, game => game.Title, cancellationToken);
        if (candidates.Count == 0) return null;

        var selected = selectCandidate(
            candidates.Select(game => new ScreenScraperGame(
                game.Id, game.Title, "", "", "", game.Rating,
                game.Description, game.ReleaseDate, game.Genre, [], []))
                .ToArray(),
            searchTerm, "MobyGames",
            GameNameMatcher.BuildSearchTerms(original, searchTerm, platformId), original);
        if (selected is null) return null;

        var candidate = candidates.First(game =>
            game.Id == selected.Id);
        if (candidate is null) return null;
        var candidatePlatform = candidate.Platforms.FirstOrDefault();
        var detail = await client.GetGameAsync(
            selected.Id, candidatePlatform?.Id ?? "", candidatePlatform?.Name ?? "", cancellationToken);
        if (detail is null) return null;

        var releaseDate = FirstNonEmpty(candidatePlatform?.ReleaseDate ?? "", detail.ReleaseDate);
        return ExternalProviderResultMapper.FromMobyGames(detail, releaseDate);
    }

    private static string FirstNonEmpty(params string[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? "";
}
