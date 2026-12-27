using GameMetadataManager;
using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Prepares a provider-specific gamelist workspace for the supplied game set by
/// resetting its metadata and importing that provider's existing list when present.
/// Normal scraping supplies the full platform set; mixed-platform fuzzy scraping
/// supplies one game and may override its storage-folder namespace.
/// </summary>
public sealed class ProviderWorkspaceService
{
    private readonly GamelistXmlStore _xmlStore;
    private readonly Func<GameMetadata, string> _getPlatformId;
    private readonly Func<string, string> _getGameDataFolderName;
    private readonly Action<string> _log;

    public ProviderWorkspaceService(
        GamelistXmlStore xmlStore,
        Func<GameMetadata, string> getPlatformId,
        Func<string, string> getGameDataFolderName,
        Action<string> log)
    {
        _xmlStore = xmlStore ?? throw new ArgumentNullException(nameof(xmlStore));
        _getPlatformId = getPlatformId ?? throw new ArgumentNullException(nameof(getPlatformId));
        _getGameDataFolderName = getGameDataFolderName ?? throw new ArgumentNullException(nameof(getGameDataFolderName));
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    public async Task<ProviderWorkspacePreparationResult?> PrepareAsync(
        IList<GameMetadata> games, string provider, string currentGamelistPath,
        string romRootFolder, CancellationToken cancellationToken = default,
        string? gameDataFolderNameOverride = null)
    {
        ArgumentNullException.ThrowIfNull(games);

        // The supplied game set is the workspace boundary. Normal scraping passes
        // the complete platform list; mixed-platform fuzzy scraping passes one game
        // so processing another platform cannot clear metadata already loaded for it.
        var platformId = games.Select(_getPlatformId)
            .FirstOrDefault(id => !string.IsNullOrWhiteSpace(id) &&
                !id.Equals("unknown", StringComparison.OrdinalIgnoreCase));
        if (string.IsNullOrWhiteSpace(platformId))
            return null;

        var gameDataFolderName = string.IsNullOrWhiteSpace(gameDataFolderNameOverride)
            ? _getGameDataFolderName(platformId)
            : gameDataFolderNameOverride;
        var targetPath = AppPaths.GetGamelistPath(gameDataFolderName, provider);
        if (!string.IsNullOrWhiteSpace(currentGamelistPath) &&
            Path.GetFullPath(currentGamelistPath).Equals(
                Path.GetFullPath(targetPath), StringComparison.OrdinalIgnoreCase))
            return new ProviderWorkspacePreparationResult(currentGamelistPath, true);

        foreach (var game in games)
        {
            cancellationToken.ThrowIfCancellationRequested();
            game.HasLocalizedName = false;
            game.HasLocalizedDescription = false;
            game.Name = Path.GetFileNameWithoutExtension(
                string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);
            game.Description = "";
            game.Developer = "";
            game.Publisher = "";
            game.ReleaseDate = "";
            game.Genre = "";
            game.Players = "";
            game.Rating = "";
            game.HasProviderMetadata = false;
            game.Media.Clear();
            game.Source = "";
        }

        var targetExists = File.Exists(targetPath);
        if (targetExists)
        {
            var imported = await _xmlStore.ImportAsync(
                targetPath, games, cancellationToken, romRootPath: romRootFolder);
            _log(UiText.Format("MainForm_Message_085", provider, imported));
        }
        else
        {
            _log(UiText.Format("MainForm_Message_086", provider));
        }

        return new ProviderWorkspacePreparationResult(targetExists ? targetPath : "", false);
    }
}

public sealed record ProviderWorkspacePreparationResult(
    string CurrentGamelistPath, bool WasAlreadyActive);
