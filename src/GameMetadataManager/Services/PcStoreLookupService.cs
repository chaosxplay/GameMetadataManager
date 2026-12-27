using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Performs Steam, GOG, and SteamGridDB candidate lookup and detail retrieval.
/// Candidate matching and final selection policy are delegated to the shared
/// matching service/caller.
/// </summary>
public sealed class PcStoreLookupService
{
    private readonly ProviderCandidateMatchingService _candidateMatchingService;

    public PcStoreLookupService(ProviderCandidateMatchingService candidateMatchingService) =>
        _candidateMatchingService = candidateMatchingService ??
            throw new ArgumentNullException(nameof(candidateMatchingService));

    public async Task<ExternalScrapeResult?> LookupAsync(
        string provider,
        GameMetadata original,
        string searchTerm,
        string platformId,
        AppSettings settings,
        PcStoreClient? client,
        bool hasManualSelection,
        string? selectedCandidateId,
        Func<IReadOnlyList<ScreenScraperGame>, string, string,
            IReadOnlyList<string>?, GameMetadata?, ScreenScraperGame?> selectCandidate,
        Action<string> log,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(selectCandidate);
        ArgumentNullException.ThrowIfNull(log);
        if (client is null) return null;

        if (provider.Equals("GOG", StringComparison.OrdinalIgnoreCase) ||
            provider.Equals("Steam", StringComparison.OrdinalIgnoreCase))
        {
            if (!string.IsNullOrWhiteSpace(selectedCandidateId))
            {
                var selectedDetail = provider.Equals("GOG", StringComparison.OrdinalIgnoreCase)
                    ? await client.GetGogGameAsync(selectedCandidateId, cancellationToken)
                    : await client.GetSteamGameAsync(selectedCandidateId, cancellationToken);
                return selectedDetail is null
                    ? null : ExternalProviderResultMapper.FromPcStore(selectedDetail);
            }

            var candidates = provider.Equals("GOG", StringComparison.OrdinalIgnoreCase)
                ? await _candidateMatchingService.SearchCandidatesAsync(
                    original, searchTerm, platformId,
                    (term, token) => client.SearchGogAsync(term, token),
                    candidate => candidate.Id, candidate => candidate.Name, cancellationToken)
                : await _candidateMatchingService.SearchCandidatesAsync(
                    original, searchTerm, platformId,
                    (term, token) => client.SearchSteamAsync(term, token),
                    candidate => candidate.Id, candidate => candidate.Name, cancellationToken);
            if (candidates.Count == 0) return null;

            var selected = selectCandidate(candidates.Select(candidate =>
                new ScreenScraperGame(candidate.Id, candidate.Name,
                    "", "", "", "", "", "", "", [], [])).ToArray(),
                searchTerm, provider,
                GameNameMatcher.BuildSearchTerms(original, searchTerm, platformId), original);
            if (selected is null) return null;

            var detail = provider.Equals("GOG", StringComparison.OrdinalIgnoreCase)
                ? await client.GetGogGameAsync(selected.Id, cancellationToken)
                : await client.GetSteamGameAsync(selected.Id, cancellationToken);
            return detail is null ? null : ExternalProviderResultMapper.FromPcStore(detail);
        }

        if (provider.Equals("SteamGridDB", StringComparison.OrdinalIgnoreCase))
        {
            var apiKey = settings.ApiCredentials.TryGetValue("SteamGridDB.ApiKey", out var savedKey)
                ? savedKey : "";
            var categories = settings.SourceMediaCategories.TryGetValue(provider, out var selectedCategories)
                ? selectedCategories : new List<string> { "steamgrid", "fanart", "wheel", "icon" };
            if (!string.IsNullOrWhiteSpace(selectedCandidateId))
            {
                var selectedMedia = await client.GetSteamGridMediaByGameIdAsync(
                    selectedCandidateId, apiKey, categories, cancellationToken);
                return selectedMedia.Count == 0 ? null :
                    ArtworkSourceResultMapper.FromSteamGridDb(original, searchTerm, selectedMedia);
            }

            var steamGridSearchTitle = searchTerm;
            if (platformId.Equals("arcade", StringComparison.OrdinalIgnoreCase))
            {
                // Arcade ROM filenames are MAME short names. Resolve them from
                // the embedded offline index before querying SteamGridDB.
                if (MameMachineIndex.TryResolveTitle(original.FileName, out var mameTitle))
                {
                    steamGridSearchTitle = mameTitle;
                    log(UiText.Format("MainForm_Message_098",
                        searchTerm, steamGridSearchTitle, MameMachineIndex.Version));
                }
                else
                {
                    log(UiText.Format("MainForm_Message_099", searchTerm));
                }
            }

            var titleCandidates = GameNameMatcher.BuildSearchTerms(
                original, steamGridSearchTitle, platformId);
            var candidates = await _candidateMatchingService.SearchCandidatesAsync(
                original, steamGridSearchTitle, platformId,
                (term, token) => client.SearchSteamGridGamesAsync(term, apiKey, token),
                candidate => candidate.Id, candidate => candidate.Name, cancellationToken);
            var relevantCandidates = hasManualSelection
                ? candidates
                : candidates.Where(candidate =>
                    GameNameMatcher.IsPlausibleCandidate(
                        titleCandidates, steamGridSearchTitle, candidate.Name, [candidate.Name])).ToArray();
            if (relevantCandidates.Count == 0) return null;

            var selected = selectCandidate(relevantCandidates.Select(candidate =>
                new ScreenScraperGame(candidate.Id, candidate.Name,
                    "", "", "", "", "", "", "", [], [])).ToArray(),
                steamGridSearchTitle, provider, titleCandidates, original);
            if (selected is null) return null;

            var media = await client.GetSteamGridMediaByGameIdAsync(
                selected.Id, apiKey, categories, cancellationToken);
            if (media.Count == 0) return null;
            if (!selected.Name.Equals(steamGridSearchTitle, StringComparison.OrdinalIgnoreCase))
                log(UiText.Format("MainForm_Message_100", steamGridSearchTitle, selected.Name));
            return ArtworkSourceResultMapper.FromSteamGridDb(original, selected.Name, media);
        }

        throw new NotSupportedException(UiText.Format("MainForm_Message_102", provider));
    }
}
