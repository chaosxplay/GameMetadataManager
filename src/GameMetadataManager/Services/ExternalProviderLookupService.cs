using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Routes external-provider lookups to the dedicated provider services while
/// applying the existing manual-search and manual-selection state.
/// </summary>
public sealed class ExternalProviderLookupService
{
    private readonly LaunchBoxLookupService _launchBox;
    private readonly TheGamesDbLookupService _theGamesDb;
    private readonly ArtworkSourceLookupService _artwork;
    private readonly PcStoreLookupService _pcStore;
    private readonly CatalogProviderLookupService _catalog;

    public ExternalProviderLookupService(
        LaunchBoxLookupService launchBox,
        TheGamesDbLookupService theGamesDb,
        ArtworkSourceLookupService artwork,
        PcStoreLookupService pcStore,
        CatalogProviderLookupService catalog)
    {
        _launchBox = launchBox ?? throw new ArgumentNullException(nameof(launchBox));
        _theGamesDb = theGamesDb ?? throw new ArgumentNullException(nameof(theGamesDb));
        _artwork = artwork ?? throw new ArgumentNullException(nameof(artwork));
        _pcStore = pcStore ?? throw new ArgumentNullException(nameof(pcStore));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
    }

    public Task<ExternalScrapeResult?> LookupAsync(
        string provider,
        string platformId,
        string searchTerm,
        GameMetadata original,
        AppSettings settings,
        TheGamesDbClient? theGamesDbClient,
        ArcadeDbClient? arcadeDbClient,
        IgdbClient? igdbClient,
        MobyGamesClient? mobyGamesClient,
        PcStoreClient? pcStoreClient,
        LaunchBoxClient? launchBoxClient,
        HttpClient mediaHttp,
        bool hasManualSearchTerm,
        string? manualSearchTerm,
        bool hasManualSelection,
        string? manualSelectionId,
        Func<IReadOnlyList<ScreenScraperGame>, string, string,
            IReadOnlyList<string>?, GameMetadata?, ScreenScraperGame?> selectCandidate,
        Action<string> log,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(mediaHttp);
        ArgumentNullException.ThrowIfNull(selectCandidate);
        ArgumentNullException.ThrowIfNull(log);

        if (hasManualSearchTerm)
            searchTerm = manualSearchTerm ?? "";

        if (provider == "LaunchBox")
            return _launchBox.LookupAsync(
                original, searchTerm, platformId, launchBoxClient, mediaHttp,
                hasManualSearchTerm, manualSelectionId, log, cancellationToken);

        if (provider == "TheGamesDB")
            return _theGamesDb.LookupAsync(
                original, searchTerm, platformId, settings, theGamesDbClient,
                hasManualSelection, manualSelectionId, selectCandidate, cancellationToken);

        if (provider is "GitHub Raw" or "GameTDB")
            return _artwork.LookupAsync(
                provider, original, settings, mediaHttp, log, cancellationToken);

        if (provider is "GOG" or "Steam" or "SteamGridDB")
            return _pcStore.LookupAsync(
                provider, original, searchTerm, platformId, settings, pcStoreClient,
                hasManualSelection, manualSelectionId, selectCandidate, log, cancellationToken);

        if (provider == "ArcadeDB")
            return _catalog.LookupArcadeDbAsync(
                original, platformId, searchTerm, hasManualSearchTerm, manualSelectionId,
                settings, arcadeDbClient, log, cancellationToken);

        if (provider == "IGDB")
            return _catalog.LookupIgdbAsync(
                original, searchTerm, platformId, igdbClient, manualSelectionId,
                selectCandidate, cancellationToken);

        if (provider == "MobyGames")
            return _catalog.LookupMobyGamesAsync(
                original, searchTerm, platformId, mobyGamesClient, manualSelectionId,
                selectCandidate, cancellationToken);

        throw new NotSupportedException(UiText.Format("MainForm_Message_102", provider));
    }
}
