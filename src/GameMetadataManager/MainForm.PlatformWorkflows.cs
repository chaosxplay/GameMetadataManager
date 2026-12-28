using GameMetadataManager.Domain;
using GameMetadataManager.Services;

namespace GameMetadataManager;

public sealed partial class MainForm
{
    private string GetScrapePlatformId(GameMetadata game) =>
        PlatformResolutionService.GetScrapePlatformId(
            game, _currentFolder, _platformBox.Text, _directoryScrapePlatformId,
            UiText.Normalize(UiText.Get("Legacy_0533")));

    private string GetGameDataFolderName(string? fallbackPlatformId = null)
    {
        // An individually detected game platform must never replace the shared
        // storage namespace of an unrecognized mixed ROM root.
        var hasDirectoryPlatform = PlatformDefinition.All.Any(platform =>
            platform.Id.Equals(_directoryScrapePlatformId, StringComparison.OrdinalIgnoreCase));
        if (!hasDirectoryPlatform &&
            !string.IsNullOrWhiteSpace(_romRootFolder) &&
            !PlatformResolutionService.TryGetArcadeRomFolderName(_romRootFolder, out _))
            return PlatformResolutionService.GetUnknownDirectoryDataFolderName(_romRootFolder);

        return PlatformResolutionService.GetGameDataFolderName(
            fallbackPlatformId, _romRootFolder, _directoryScrapePlatformId);
    }

    private async Task ApplySelectedPlatformToGamesAsync()
    {
        var platformId = ResolvePlatformId(_platformBox.Text);
        if (platformId is null || _games.Count == 0 ||
            _directoryScrapePlatformId.Equals(platformId, StringComparison.OrdinalIgnoreCase))
            return;

        var version = ++_platformSelectionVersion;
        _directoryScrapePlatformId = platformId;
        foreach (var game in _games)
            game.PlatformId = platformId;

        SetLocalizationPlatform(platformId);
        var targetPath = AppPaths.GetGamelistPath(GetGameDataFolderName(platformId), GetActiveMetadataProvider());
        SetCurrentGamelistPath(targetPath);

        if (File.Exists(targetPath))
        {
            try
            {
                var loaded = await _platformWorkspaceService.LoadExistingGamelistAsync(
                    targetPath, _games, platformId, _romRootFolder);
                if (version != _platformSelectionVersion ||
                    !string.Equals(ResolvePlatformId(_platformBox.Text), platformId, StringComparison.OrdinalIgnoreCase))
                    return;

                _games.Clear();
                _games.AddRange(loaded);
                _originalMetadataValues.Clear();
                _romFilesList.BeginUpdate();
                try
                {
                    _romFilesList.Items.Clear();
                    foreach (var game in GamelistWorkspaceService.GetGamesInDisplayOrder(_games, _romRootFolder))
                        _romFilesList.Items.Add(CreateRomFileListItem(game));
                }
                finally { _romFilesList.EndUpdate(); }

                RefreshGameRows();
                Log(UiText.Format("MainForm_Message_003", platformId, loaded.Count, targetPath));
                _statusLabel.Text = UiText.Format("MainForm_Message_004", platformId, loaded.Count);
            }
            catch (Exception ex)
            {
                Log(UiText.Format("MainForm_Message_005", targetPath, ex.Message));
                ShowMessage(this, ex.Message, UiText.Get("Legacy_0690"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        else
        {
            RefreshGameRows();
            Log(UiText.Format("MainForm_Message_006", platformId, targetPath));
            _statusLabel.Text = UiText.Format("MainForm_Message_007", platformId);
        }

        await RefreshMainMetadataWarningsAsync(platformId);

        var settings = await _settingsStore.LoadAsync();
        settings.LastPlatformId = platformId;
        await _settingsStore.SaveAsync(settings);
    }

    private string GetActiveMetadataProvider()
    {
        var provider = _scrapeProviderBox.SelectedItem?.ToString();
        return !string.IsNullOrWhiteSpace(provider) && SourceProviderCatalog.IsAvailable(provider)
            ? provider
            : "ScreenScraper";
    }

    private string GetGameDataFolderNameForGame(GameMetadata game)
    {
        var unrecognizedPlatformLabel = UiText.Get("Legacy_0533");
        var directoryPlatformId = PlatformResolutionService.ResolvePlatformId(
            _platformBox.Text, unrecognizedPlatformLabel) ?? _directoryScrapePlatformId;
        var gamePlatformId = PlatformResolutionService.ResolvePlatformId(
            game.PlatformId, unrecognizedPlatformLabel);

        // Unknown/mixed ROM roots own one shared GameData namespace. Per-game
        // platform detection is only for metadata lookup and must not split media
        // or provider gamelists into ps/, saturn/, n64/, etc.
        if (!PlatformDefinition.All.Any(platform => platform.Id.Equals(
                directoryPlatformId, StringComparison.OrdinalIgnoreCase)))
            return PlatformResolutionService.GetUnknownDirectoryDataFolderName(_romRootFolder);

        if (PlatformDefinition.All.Any(platform => platform.Id.Equals(
                directoryPlatformId, StringComparison.OrdinalIgnoreCase)) &&
            (string.IsNullOrWhiteSpace(gamePlatformId) ||
             gamePlatformId.Equals(directoryPlatformId, StringComparison.OrdinalIgnoreCase)))
            return GetGameDataFolderName(directoryPlatformId);

        var gameFolder = Path.GetDirectoryName(game.RomPath);
        if (string.IsNullOrWhiteSpace(gameFolder))
            gameFolder = _romRootFolder;
        return PlatformResolutionService.GetGameDataFolderName(
            game.PlatformId, gameFolder, game.PlatformId);
    }

    private string GetMediaRelativeDirectoryForGame(GameMetadata game) =>
        PlatformResolutionService.GetGameMediaRelativeDirectory(
            game, _romRootFolder, GetGameDataFolderNameForGame(game));

    private bool IsDirectoryPlatformUnknown()
    {
        var selectedPlatform = PlatformResolutionService.ResolvePlatformId(
            _platformBox.Text, UiText.Normalize(UiText.Get("Legacy_0533")));
        return string.IsNullOrWhiteSpace(_directoryScrapePlatformId) && selectedPlatform is null;
    }

    private bool EnsureScrapePlatformSelected(IEnumerable<GameMetadata> games)
    {
        if (games.All(game => !string.IsNullOrWhiteSpace(GetScrapePlatformId(game)))) return true;
        ShowMessage(this, UiText.Get("Legacy_0102"), UiText.Get("Legacy_0571"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        _tabs.SelectedIndex = 0;
        _platformBox.Focus();
        return false;
    }

    private static bool TryGetArcadeRomFolderName(string folder, out string folderName) =>
        PlatformResolutionService.TryGetArcadeRomFolderName(folder, out folderName);

    private static string? InferPlatformIdFromFolderName(string folder) =>
        PlatformResolutionService.InferPlatformIdFromFolderName(folder);

    private async Task ApplyPlatformToAllGamesAsync()
    {
        if (_games.Count == 0)
        {
            ShowMessage(this, UiText.Get("Legacy_0393"), UiText.Get("Legacy_0576"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (_platformBox.SelectedItem is not PlatformListItem selected ||
            string.IsNullOrWhiteSpace(selected.Id))
        {
            ShowMessage(this, UiText.Get("Legacy_0130"),
                UiText.Get("Legacy_0591"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            _platformBox.Focus();
            return;
        }

        var changed = _games.Count(game =>
            !string.Equals(game.PlatformId, selected.Id, StringComparison.OrdinalIgnoreCase));
        if (changed == 0)
        {
            ShowMessage(this, UiText.Format("MainForm_Message_038", _games.Count, selected.Name),
                UiText.Get("Legacy_0592"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var matchedRecords = _games.Count(game =>
            !string.IsNullOrWhiteSpace(game.ScreenScraperGameId) ||
            !string.IsNullOrWhiteSpace(game.ScreenScraperSystemId));
        var prompt = UiText.Format("MainForm_Message_039", _games.Count, selected.Name, selected.Id) +
            UiText.Format("MainForm_Message_040", changed);
        if (matchedRecords > 0)
            prompt += UiText.Format("MainForm_Message_041", matchedRecords);
        prompt += UiText.Get("Legacy_0420");

        if (ShowMessage(this, prompt, UiText.Get("Legacy_0593"), MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        foreach (var game in _games)
        {
            if (!string.Equals(game.PlatformId, selected.Id, StringComparison.OrdinalIgnoreCase))
            {
                game.PlatformId = selected.Id;
                game.ScreenScraperGameId = "";
                game.ScreenScraperSystemId = "";
            }
        }

        await RefreshMainMetadataWarningsAsync(selected.Id);

        var settings = await _settingsStore.LoadAsync();
        settings.LastPlatformId = selected.Id;
        await _settingsStore.SaveAsync(settings);

        RefreshGameRows();
        _statusLabel.Text = UiText.Format("MainForm_Message_042", _games.Count, selected.Name);
        ShowMessage(this,
            UiText.Format("MainForm_Message_043", _games.Count, selected.Name, selected.Id),
            UiText.Get("Legacy_0594"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
