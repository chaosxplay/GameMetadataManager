using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Coordinates ROM discovery, directory platform resolution, and initial
/// provider-gamelist import. UI state and presentation remain in MainForm.
/// </summary>
public sealed class RomLibraryScanService
{
    private readonly RomScanner _scanner;
    private readonly GamelistXmlStore _xmlStore;
    private readonly MainMetadataCoverageService _mainMetadataCoverageService;

    public RomLibraryScanService(
        RomScanner scanner, GamelistXmlStore xmlStore, Action<string>? log = null)
    {
        _scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));
        _xmlStore = xmlStore ?? throw new ArgumentNullException(nameof(xmlStore));
        _mainMetadataCoverageService = new MainMetadataCoverageService(_xmlStore, log);
    }

    public Task<IReadOnlySet<string>> GetMainMetadataMissingRomPathsAsync(
        IEnumerable<GameMetadata> games, string platformId, string romRootFolder,
        CancellationToken cancellationToken = default, string? gameDataFolderNameOverride = null) =>
        _mainMetadataCoverageService.GetMissingRomPathsAsync(
            games, platformId, romRootFolder, cancellationToken, gameDataFolderNameOverride);

    public Task<IReadOnlySet<string>> GetMainMetadataMissingRomPathsForStorageFolderAsync(
        IEnumerable<GameMetadata> games, string romRootFolder, string gameDataFolderName,
        CancellationToken cancellationToken = default) =>
        _mainMetadataCoverageService.GetMissingRomPathsForStorageFolderAsync(
            games, romRootFolder, gameDataFolderName, cancellationToken);

    public async Task<RomLibraryScanResult> ScanAsync(
        string folder,
        string selectedPlatformValue,
        string previousDirectoryPlatformId,
        string romRootFolder,
        string provider,
        string unrecognizedPlatformLabel,
        IProgress<int>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);

        var isArcadeRomFolder = PlatformResolutionService.TryGetArcadeRomFolderName(folder, out _);
        var selectedPlatformId = PlatformResolutionService.ResolvePlatformId(
            selectedPlatformValue, unrecognizedPlatformLabel);
        var previouslySelectedPlatform = PlatformDefinition.All.Any(platform =>
            platform.Id.Equals(previousDirectoryPlatformId, StringComparison.OrdinalIgnoreCase))
            ? previousDirectoryPlatformId
            : null;
        var folderPlatformId = PlatformResolutionService.InferPlatformIdFromFolderName(folder);
        var directoryPlatformId = selectedPlatformId ?? previouslySelectedPlatform ??
            (isArcadeRomFolder ? "arcade" : folderPlatformId) ?? "";

        // Per-ROM extension/ZIP guesses never determine the directory platform.
        // PNG is a valid PICO-8/TIC-80 cartridge format, but must not be treated as a
        // global ROM extension because ordinary platforms also store artwork in PNG files.
        var pngCartridgePlatformId = RomScanner.IsPngCartridgePlatform(selectedPlatformId)
            ? selectedPlatformId
            : selectedPlatformId is null && RomScanner.IsPngCartridgePlatform(previouslySelectedPlatform)
                ? previouslySelectedPlatform
                : selectedPlatformId is null && RomScanner.IsPngCartridgePlatform(folderPlatformId)
                    ? folderPlatformId
                    : null;
        var found = (await _scanner.ScanAsync(
            folder, null, progress, cancellationToken, pngCartridgePlatformId)).ToList();

        // A recognized or explicitly selected directory platform is authoritative.
        // For an unknown/mixed directory, keep each ROM's independent extension/ZIP
        // detection so later per-game fuzzy search can use the correct platform.
        if (!string.IsNullOrWhiteSpace(directoryPlatformId))
        {
            foreach (var game in found)
                game.PlatformId = directoryPlatformId;
        }

        // Unknown/mixed ROM roots still have one provider workspace. Resolve it
        // from the ROM root name rather than a per-game platform guess so existing
        // media and gamelist records can be loaded for the whole mixed collection.
        var gameDataFolderName = PlatformDefinition.All.Any(platform =>
                platform.Id.Equals(directoryPlatformId, StringComparison.OrdinalIgnoreCase))
            ? PlatformResolutionService.GetGameDataFolderName(
                directoryPlatformId, romRootFolder, directoryPlatformId)
            : PlatformResolutionService.GetUnknownDirectoryDataFolderName(
                string.IsNullOrWhiteSpace(romRootFolder) ? folder : romRootFolder);
        var candidateGamelistPath = AppPaths.GetGamelistPath(gameDataFolderName, provider);

        var imported = 0;
        var unmatchedRomPaths = new List<string>();
        var hasExistingGamelist = !string.IsNullOrWhiteSpace(candidateGamelistPath) &&
            File.Exists(candidateGamelistPath);
        var missingProviderGamelist = !string.IsNullOrWhiteSpace(candidateGamelistPath) &&
            !hasExistingGamelist;
        if (hasExistingGamelist)
        {
            imported = await _xmlStore.ImportAsync(candidateGamelistPath, found,
                romRootPath: romRootFolder, unmatchedRomPaths: unmatchedRomPaths,
                token: cancellationToken);
        }

        var mainMetadataMissingRomPaths = PlatformDefinition.All.Any(platform =>
                platform.Id.Equals(directoryPlatformId, StringComparison.OrdinalIgnoreCase))
            ? await _mainMetadataCoverageService.GetMissingRomPathsAsync(
                found, directoryPlatformId, romRootFolder, cancellationToken)
            : await _mainMetadataCoverageService.GetMissingRomPathsForStorageFolderAsync(
                found, romRootFolder,
                PlatformResolutionService.GetUnknownDirectoryDataFolderName(romRootFolder),
                cancellationToken);

        return new RomLibraryScanResult(
            found, directoryPlatformId,
            hasExistingGamelist ? candidateGamelistPath : "",
            imported, unmatchedRomPaths, isArcadeRomFolder,
            hasExistingGamelist, missingProviderGamelist, mainMetadataMissingRomPaths);
    }
}

public sealed record RomLibraryScanResult(
    IReadOnlyList<GameMetadata> Games,
    string DirectoryPlatformId,
    string GamelistPath,
    int ImportedCount,
    IReadOnlyList<string> UnmatchedRomPaths,
    bool IsArcadeRomFolder,
    bool ImportedExistingGamelist,
    bool MissingProviderGamelist,
    IReadOnlySet<string> MainMetadataMissingRomPaths);
