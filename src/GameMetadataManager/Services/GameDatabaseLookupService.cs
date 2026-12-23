using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>Performs candidate lookup and detail retrieval for IGDB and MobyGames.</summary>
public sealed class GameDatabaseLookupService
{
    private readonly ProviderCandidateMatchingService _candidateMatchingService;

    public GameDatabaseLookupService(ProviderCandidateMatchingService candidateMatchingService) =>
        _candidateMatchingService = candidateMatchingService ??
            throw new ArgumentNullException(nameof(candidateMatchingService));

    public async Task<ExternalScrapeResult?> LookupAsync(
        string provider,
        GameMetadata original,
        string searchTerm,
        string platformId,
        IgdbClient? igdb,
        MobyGamesClient? moby,
        Func<IReadOnlyList<ScreenScraperGame>, string, string,
            IReadOnlyList<string>?, GameMetadata?, ScreenScraperGame?> selectCandidate,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(selectCandidate);

        if (provider.Equals("IGDB", StringComparison.OrdinalIgnoreCase))
        {
            if (igdb is null) return null;
            var candidates = await _candidateMatchingService.SearchCandidatesAsync(
                original, searchTerm, platformId,
                (term, token) => igdb.SearchGamesAsync(term, platformId, token),
                game => game.Id, game => game.Name, cancellationToken);
            if (candidates.Count == 0) return null;

            var selected = selectCandidate(candidates.Select(game =>
                new ScreenScraperGame(game.Id, game.Name, game.Developers, game.Publishers,
                    "", game.Rating, FirstNonEmpty(game.Summary, game.Storyline),
                    game.ReleaseDate, game.Genres, game.AlternateNames?.ToArray() ?? [], [])).ToArray(),
                searchTerm, provider,
                GameNameMatcher.BuildSearchTerms(original, searchTerm, platformId), original);
            if (selected is null) return null;
            var detail = candidates.First(game => game.Id == selected.Id);
            return ExternalProviderResultMapper.FromIgdb(detail);
        }

        if (provider.Equals("MobyGames", StringComparison.OrdinalIgnoreCase))
        {
            if (moby is null) return null;
            var candidates = await _candidateMatchingService.SearchCandidatesAsync(
                original, searchTerm, platformId,
                (term, token) => moby.SearchGamesAsync(term, platformId, token),
                game => game.Id, game => game.Title, cancellationToken);
            if (candidates.Count == 0) return null;

            var selected = selectCandidate(candidates.Select(game =>
                new ScreenScraperGame(game.Id, game.Title, "", "", "", game.Rating,
                    game.Description, game.ReleaseDate, game.Genre, [], [])).ToArray(),
                searchTerm, provider,
                GameNameMatcher.BuildSearchTerms(original, searchTerm, platformId), original);
            if (selected is null) return null;

            var candidate = candidates.First(game => game.Id == selected.Id);
            var candidatePlatform = candidate.Platforms.FirstOrDefault();
            var selectedPlatform = candidatePlatform?.Id ?? "";
            var selectedPlatformName = candidatePlatform?.Name ?? "";
            var detail = await moby.GetGameAsync(
                selected.Id, selectedPlatform, selectedPlatformName, cancellationToken);
            if (detail is null) return null;
            var mobyReleaseDate = FirstNonEmpty(candidatePlatform?.ReleaseDate ?? "", detail.ReleaseDate);
            return ExternalProviderResultMapper.FromMobyGames(detail, mobyReleaseDate);
        }

        throw new NotSupportedException(UiText.Format("MainForm_Message_102", provider));
    }

    private static string FirstNonEmpty(params string[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? "";
}
