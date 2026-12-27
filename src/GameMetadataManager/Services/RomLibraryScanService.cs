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
        var requestedPlatformId = isArcadeRomFolder
            ? "arcade"
            : PlatformResolutionService.ResolvePlatformId(selectedPlatformValue, unrecognizedPlatformLabel);
        var folderPlatformId = PlatformResolutionService.InferPlatformIdFromFolderName(folder);

        // Scan all supported extensions first. Per-ROM guesses are discarded
        // when assigning the directory platform below; only directory-level
        // identification or an explicit user choice may enable normal scraping.
        // PNG is a valid PICO-8/TIC-80 cartridge format, but must not be treated as a global
        // ROM extension because ordinary platforms also store artwork in PNG files.
        var pngCartridgePlatformId = RomScanner.IsPngCartridgePlatform(requestedPlatformId)
            ? requestedPlatformId
            : requestedPlatformId is null && RomScanner.IsPngCartridgePlatform(previousDirectoryPlatformId)
                ? previousDirectoryPlatformId
                : requestedPlatformId is null && RomScanner.IsPngCartridgePlatform(folderPlatformId)
                    ? folderPlatformId
                    : null;
        var found = (await _scanner.ScanAsync(
            folder, null, progress, cancellationToken, pngCartridgePlatformId)).ToList();

        var previouslySelectedPlatform = PlatformDefinition.All.Any(platform =>
            platform.Id.Equals(previousDirectoryPlatformId, StringComparison.OrdinalIgnoreCase))
            ? previousDirectoryPlatformId
            : null;
        // A directory's platform comes only from an explicit selection, its
        // recognized folder name, or a previously persisted selection for the
        // same restored directory. Per-ROM extension/ZIP guesses must never
        // promote an unknown or mixed directory to a single platform.
        var directoryPlatformId = isArcadeRomFolder
            ? "arcade"
            : requestedPlatformId ?? previouslySelectedPlatform ?? folderPlatformId ?? "";

        foreach (var game in found)
            game.PlatformId = directoryPlatformId;

        var candidateGamelistPath = PlatformDefinition.All.Any(platform =>
                platform.Id.Equals(directoryPlatformId, StringComparison.OrdinalIgnoreCase))
            ? AppPaths.GetGamelistPath(
                PlatformResolutionService.GetGameDataFolderName(
                    directoryPlatformId, romRootFolder, directoryPlatformId),
                provider)
            : "";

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

        var mainMetadataMissingRomPaths = string.IsNullOrWhiteSpace(directoryPlatformId)
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : await _mainMetadataCoverageService.GetMissingRomPathsAsync(
                found, directoryPlatformId, romRootFolder, cancellationToken);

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
