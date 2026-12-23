using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Loads a platform gamelist and reconnects its records to the freshly scanned
/// ROM paths and runtime provider identifiers before MainForm replaces its list.
/// </summary>
public sealed class PlatformWorkspaceService
{
    private readonly GamelistXmlStore _xmlStore;

    public PlatformWorkspaceService(GamelistXmlStore xmlStore) =>
        _xmlStore = xmlStore ?? throw new ArgumentNullException(nameof(xmlStore));

    public async Task<IReadOnlyList<GameMetadata>> LoadExistingGamelistAsync(
        string gamelistPath,
        IReadOnlyCollection<GameMetadata> scannedGames,
        string platformId,
        string romRootFolder,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gamelistPath);
        ArgumentNullException.ThrowIfNull(scannedGames);
        ArgumentException.ThrowIfNullOrWhiteSpace(platformId);

        var scannedByRomPath = scannedGames
            .Select(game => (Game: game, Key: GamelistWorkspaceService.NormalizeRomPathForComparison(game.RomPath)))
            .Where(item => item.Key.Length > 0)
            .GroupBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single().Game,
                StringComparer.OrdinalIgnoreCase);

        var loaded = await _xmlStore.LoadAsync(gamelistPath, cancellationToken, romRootFolder);
        foreach (var game in loaded)
        {
            cancellationToken.ThrowIfCancellationRequested();
            game.PlatformId = platformId;
            var key = GamelistWorkspaceService.NormalizeRomPathForComparison(game.RomPath);
            if (scannedByRomPath.TryGetValue(key, out var scanned))
            {
                // Workspace gamelists are stored under GameData/<platform>, but
                // their ROM paths are relative to the selected ROM root. Reattach
                // the freshly scanned absolute path and runtime-only file/provider data.
                game.RomPath = scanned.RomPath;
                game.FileName = scanned.FileName;
                game.FileSizeBytes = scanned.FileSizeBytes;
                game.ScreenScraperGameId = scanned.ScreenScraperGameId;
                game.ScreenScraperSystemId = scanned.ScreenScraperSystemId;
                game.Source = scanned.Source;
            }
        }

        return loaded;
    }
}
