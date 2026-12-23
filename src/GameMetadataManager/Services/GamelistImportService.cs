using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Loads a gamelist for the list editor while preserving runtime-only ROM and
/// provider identity fields from the currently scanned library where paths match.
/// </summary>
public sealed class GamelistImportService
{
    private readonly GamelistXmlStore _xmlStore;

    public GamelistImportService(GamelistXmlStore xmlStore) =>
        _xmlStore = xmlStore ?? throw new ArgumentNullException(nameof(xmlStore));

    public async Task<IReadOnlyList<GameMetadata>> LoadPreservingRuntimeStateAsync(
        string xmlPath,
        IEnumerable<GameMetadata> currentGames,
        string romRootPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(xmlPath);
        ArgumentNullException.ThrowIfNull(currentGames);

        var previous = currentGames
            .Where(game => !string.IsNullOrWhiteSpace(game.RomPath))
            .GroupBy(game => game.RomPath, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single(),
                StringComparer.OrdinalIgnoreCase);

        var loaded = await _xmlStore.LoadAsync(
            xmlPath, cancellationToken, romRootPath);
        foreach (var game in loaded)
        {
            if (previous.TryGetValue(game.RomPath, out var existing))
            {
                game.PlatformId = existing.PlatformId;
                game.ScreenScraperGameId = existing.ScreenScraperGameId;
                game.ScreenScraperSystemId = existing.ScreenScraperSystemId;
                game.Source = existing.Source;
            }
        }

        return loaded;
    }
}
