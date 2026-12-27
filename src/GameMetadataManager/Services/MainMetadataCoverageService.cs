using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Determines which scanned ROMs have no basic metadata in the ScreenScraper
/// main gamelist. Provider-specific secondary gamelists are deliberately ignored.
/// </summary>
public sealed class MainMetadataCoverageService
{
    private readonly GamelistXmlStore _xmlStore;
    private readonly Action<string> _log;

    public MainMetadataCoverageService(GamelistXmlStore xmlStore, Action<string>? log = null)
    {
        _xmlStore = xmlStore ?? throw new ArgumentNullException(nameof(xmlStore));
        _log = log ?? (_ => { });
    }

    public async Task<IReadOnlySet<string>> GetMissingRomPathsAsync(
        IEnumerable<GameMetadata> games,
        string platformId,
        string romRootFolder,
        CancellationToken cancellationToken = default,
        string? gameDataFolderNameOverride = null)
    {
        ArgumentNullException.ThrowIfNull(games);
        ArgumentException.ThrowIfNullOrWhiteSpace(platformId);
        ArgumentException.ThrowIfNullOrWhiteSpace(romRootFolder);

        var scannedGames = games.ToArray();
        var missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (scannedGames.Length == 0 ||
            !PlatformDefinition.All.Any(platform =>
                platform.Id.Equals(platformId, StringComparison.OrdinalIgnoreCase)))
            return missing;

        var platformFolder = string.IsNullOrWhiteSpace(gameDataFolderNameOverride)
            ? PlatformResolutionService.GetGameDataFolderName(platformId, romRootFolder, platformId)
            : gameDataFolderNameOverride;
        return await GetMissingRomPathsForStorageFolderAsync(
            scannedGames, romRootFolder, platformFolder, cancellationToken);
    }

    /// <summary>
    /// Checks every ROM in one storage namespace together. Mixed-platform ROM roots
    /// share one ScreenScraper gamelist, so coverage is compared by ROM path rather
    /// than treating a platform match as coverage for the whole platform group.
    /// </summary>
    public async Task<IReadOnlySet<string>> GetMissingRomPathsForStorageFolderAsync(
        IEnumerable<GameMetadata> games,
        string romRootFolder,
        string gameDataFolderName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(games);
        ArgumentException.ThrowIfNullOrWhiteSpace(romRootFolder);
        ArgumentException.ThrowIfNullOrWhiteSpace(gameDataFolderName);

        var scannedGames = games.ToArray();
        var missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (scannedGames.Length == 0) return missing;

        var mainGamelistPath = AppPaths.GetGamelistPath(gameDataFolderName, "ScreenScraper");
        var pathsWithBasicMetadata = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (File.Exists(mainGamelistPath))
        {
            try
            {
                var mainGames = await _xmlStore.LoadAsync(
                    mainGamelistPath, cancellationToken, romRootFolder);
                foreach (var mainGame in mainGames)
                {
                    if (!mainGame.HasProviderMetadata || string.IsNullOrWhiteSpace(mainGame.RomPath))
                        continue;

                    var normalizedPath = NormalizeRomPath(mainGame.RomPath, romRootFolder);
                    if (normalizedPath.Length > 0)
                        pathsWithBasicMetadata.Add(normalizedPath);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // An unreadable main list means coverage is unknown, not that every
                // scanned ROM is missing. Avoid displaying misleading warnings.
                _log($"Unable to read ScreenScraper main gamelist '{mainGamelistPath}': {ex.Message}");
                return missing;
            }
        }

        foreach (var game in scannedGames)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var path = NormalizeRomPath(game.RomPath, romRootFolder);
            if (path.Length > 0 && !pathsWithBasicMetadata.Contains(path))
                missing.Add(path);
        }

        return missing;
    }

    private static string NormalizeRomPath(string? path, string romRootFolder)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        try
        {
            var normalized = path.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
            return Path.GetFullPath(Path.IsPathRooted(normalized)
                ? normalized
                : Path.Combine(romRootFolder, normalized))
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            return "";
        }
    }
}
