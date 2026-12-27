using System.Diagnostics;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;

namespace GameMetadataManager;

public sealed partial class MainForm
{
    private bool _hasLoadedGamelistForListEditor;
    private LocalizedLabel? _listPathLabel;
    private LocalizedLabel? _listCountLabel;

    private string GetGameListDisplayName(GameMetadata game)
    {
        var name = game.Name ?? "";
        var romPath = game.RomPath;
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(romPath))
            return name;

        try
        {
            var normalizedPath = romPath.Replace('/', Path.DirectorySeparatorChar)
                .Replace('\\', Path.DirectorySeparatorChar);
            var parentName = Path.GetFileName(Path.GetDirectoryName(normalizedPath) ?? "");
            if (!string.IsNullOrWhiteSpace(parentName))
            {
                var suffix = " (" + parentName + ")";
                if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    return name[..^suffix.Length];
            }
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            // Keep the provider's original title if the ROM path cannot be parsed.
        }

        return name;
    }

    private void SetCurrentGamelistPath(string? path)
    {
        _currentGamelistPath = path?.Trim() ?? "";
        _hasLoadedGamelistForListEditor = !string.IsNullOrWhiteSpace(_currentGamelistPath) &&
            File.Exists(_currentGamelistPath);
        var currentFileText = _hasLoadedGamelistForListEditor
            ? UiText.Get("Legacy_0570") + _currentGamelistPath
            : UiText.Get("Legacy_0570") + UiText.Get("MainForm_NoGamelistLoaded");
        _localizationPathLabel.Text = currentFileText;
        if (_listPathLabel is not null)
            _listPathLabel.Text = UiText.Format("MainForm_Message_001",
                _hasLoadedGamelistForListEditor ? _currentGamelistPath : UiText.Get("MainForm_NoGamelistLoaded"));
    }

    private async Task ImportGamelistAsync()
    {
        using var dialog = new OpenFileDialog { Filter = UiText.Get("Legacy_0409"), InitialDirectory = Directory.Exists(_currentFolder) ? _currentFolder : AppPaths.GameDataDirectory };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var loaded = await _gamelistImportService.LoadPreservingRuntimeStateAsync(
                dialog.FileName, _games, _romRootFolder);
            _games.Clear();
            _games.AddRange(loaded);
            SetCurrentGamelistPath(dialog.FileName);
            _currentFolder = Path.GetDirectoryName(dialog.FileName) ?? "";
            _originalMetadataValues.Clear();
            _folderLabel.Text = _currentFolder;
            RefreshGameRows();
            Log(UiText.Format("MainForm_Message_044", dialog.FileName, loaded.Count));
            _statusLabel.Text = UiText.Format("MainForm_Message_045", loaded.Count);
            ShowMessage(this, UiText.Format("MainForm_Message_046", loaded.Count), UiText.Get("Legacy_0579"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { ShowMessage(this, ex.Message, UiText.Get("Legacy_0595"), MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task PromptSavePlatformGamelistAsync(
        int scrapedCount, string? details = null, string sourceName = "ScreenScraper")
    {
        if (scrapedCount <= 0) return;
        var hasPerGamePlatformOverrides = PlatformDefinition.All.Any(platform =>
            platform.Id.Equals(_directoryScrapePlatformId, StringComparison.OrdinalIgnoreCase)) &&
            _games.Any(game => PlatformDefinition.All.Any(candidate =>
                candidate.Id.Equals(game.PlatformId, StringComparison.OrdinalIgnoreCase)) &&
                !game.PlatformId.Equals(_directoryScrapePlatformId, StringComparison.OrdinalIgnoreCase));
        if (IsDirectoryPlatformUnknown() || hasPerGamePlatformOverrides)
        {
            var mixedGames = _games.Where(game => game.HasProviderMetadata &&
                !string.IsNullOrWhiteSpace(game.PlatformId) &&
                !string.IsNullOrWhiteSpace(game.Source)).ToArray();
            if (mixedGames.Length == 0)
            {
                ShowMessage(this, UiText.Get("UnknownPlatformBatch_NoPlatformData"),
                    UiText.Get("UnknownPlatformBatch_Title"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var saveFailures = new List<string>();
            await PromptSaveUnknownPlatformGamelistsAsync(mixedGames, saveFailures);
            if (saveFailures.Count > 0)
                ShowMessage(this, string.Join(Environment.NewLine, saveFailures),
                    UiText.Get("UnknownPlatformBatch_Title"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (!_games.Any(game => game.HasProviderMetadata))
        {
            // A provider may return a match/result without usable basic metadata.
            // In that case, show the scrape report instead of presenting it as a
            // gamelist save failure; there is no provider metadata to export.
            Log(UiText.Format("ProviderGamelist_NoMetadata", sourceName));
            var resultTitle = sourceName.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase)
                ? UiText.Get("Legacy_0423")
                : UiText.Format("ExternalScrape_Title", sourceName);
            var resultMessage = string.IsNullOrWhiteSpace(details)
                ? UiText.Format("ProviderGamelist_NoMetadata", sourceName)
                : details;
            ShowMessage(this, resultMessage, resultTitle,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var platformId = _games.Select(GetScrapePlatformId)
            .FirstOrDefault(id => !string.IsNullOrWhiteSpace(id) &&
                !id.Equals("unknown", StringComparison.OrdinalIgnoreCase));
        var path = "";
        if (!string.IsNullOrWhiteSpace(platformId))
        {
            var sourcePath = AppPaths.GetGamelistPath(GetGameDataFolderName(platformId), sourceName);
            var currentPathIsCustom = sourceName.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(_currentGamelistPath) &&
                !PathBoundaryPolicy.IsSameOrDescendant(
                    _currentGamelistPath,
                    AppPaths.GetPlatformDirectory(GetGameDataFolderName(platformId)));
            path = currentPathIsCustom ? _currentGamelistPath : sourcePath;
        }

        var answer = ShowMessage(this,
            UiText.Format("Dialog_ScrapeCompleted_SavePlatform", scrapedCount,
                string.IsNullOrWhiteSpace(path) ? UiText.Get("Dialog_SavePlatformGamelist_PathPending") : path),
            UiText.Get("Dialog_SavePlatformGamelist_Title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button1);
        if (answer != DialogResult.Yes) return;

        if (string.IsNullOrWhiteSpace(path))
        {
            using var dialog = new SaveFileDialog
            {
                Filter = UiText.Get("Legacy_0410"),
                FileName = "gamelist.xml",
                InitialDirectory = Directory.Exists(_currentFolder) ? _currentFolder : AppPaths.GameDataDirectory
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            path = dialog.FileName;
        }

        try
        {
            await _xmlStore.ExportAsync(path, _games, romRootPath: _romRootFolder);
            SetCurrentGamelistPath(path);
            if (sourceName.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase))
                await RefreshMainMetadataWarningsAsync(platformId);
            // The scrape may have created this provider gamelist for the first time.
            // Refresh the list editor now that the file exists and is marked as loaded.
            RefreshGameRows();
            _statusLabel.Text = UiText.Format("MainForm_Message_047", scrapedCount);
            Log(UiText.Format("MainForm_Message_048", path, _games.Count));
        }
        catch (Exception ex)
        {
            _statusLabel.Text = UiText.Get("Dialog_SaveGamelistFailed");
            Log(UiText.Get("Scrape_SaveGamelistFailedPrefix") + ex.Message);
            ShowMessage(this, ex.Message, UiText.Get("Dialog_SaveGamelistFailed"),
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task ExportGamelistAsync()
    {
        if (_games.Count == 0) { ShowMessage(this, UiText.Get("Prompt_ScanRomFolderFirst")); return; }
        if (string.IsNullOrWhiteSpace(_currentGamelistPath))
        {
            using var dialog = new SaveFileDialog
            {
                Filter = UiText.Get("Legacy_0410"),
                FileName = "gamelist.xml",
                InitialDirectory = _currentFolder
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            SetCurrentGamelistPath(dialog.FileName);
        }

        IReadOnlyList<GameMetadata> gamesToExport = _games;
        if (IsProviderGamelistPath(_currentGamelistPath))
        {
            var provider = GetActiveMetadataProvider();
            gamesToExport = _games.Where(game =>
                (string.IsNullOrWhiteSpace(game.Source) ||
                 game.Source.Equals(provider, StringComparison.OrdinalIgnoreCase)) &&
                PathEquals(
                    AppPaths.GetGamelistPath(GetGameDataFolderNameForGame(game), provider),
                    _currentGamelistPath)).ToArray();
            if (!gamesToExport.Any(game => game.HasProviderMetadata))
            {
                ShowMessage(this, UiText.Format("ProviderGamelist_NoMetadata", provider),
                    UiText.Get("Dialog_SaveGamelistFailed"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
        }

        try
        {
            await _xmlStore.ExportAsync(_currentGamelistPath, gamesToExport, romRootPath: _romRootFolder);
            SetCurrentGamelistPath(_currentGamelistPath);
            if (GetActiveMetadataProvider().Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase))
            {
                if (IsDirectoryPlatformUnknown())
                    await RefreshMainMetadataWarningsForGameFoldersAsync();
                else
                    await RefreshMainMetadataWarningsAsync();
            }
            RefreshGameRows();
            _statusLabel.Text = UiText.Format("MainForm_Message_025", gamesToExport.Count);
            Log(UiText.Format("MainForm_Message_049", _currentGamelistPath, gamesToExport.Count));
            ShowMessage(this, UiText.Format("MainForm_Message_050", gamesToExport.Count, _currentGamelistPath),
                UiText.Get("Legacy_0582"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            ShowMessage(this, ex.Message, UiText.Get("Legacy_0596"),
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void RefreshGameRows()
    {
        var selectedId = _gamesList.SelectedItems.Count > 0
            ? (_gamesList.SelectedItems[0].Tag as GameMetadata)?.Id
            : null;
        _gamesList.BeginUpdate();
        try
        {
            _gamesList.Items.Clear();
            if (_hasLoadedGamelistForListEditor)
            {
                foreach (var game in GamelistWorkspaceService.GetGamesInDisplayOrder(_games, _romRootFolder))
                {
                    var item = new ListViewItem(GetGameListDisplayName(game)) { Tag = game };
                    item.SubItems.Add(GamelistWorkspaceService.GetGameRomDisplayPath(game, _romRootFolder));
                    _gamesList.Items.Add(item);
                    if (string.Equals(game.Id, selectedId, StringComparison.Ordinal)) item.Selected = true;
                }
            }
            if (_listPathLabel is not null)
                _listPathLabel.Text = UiText.Format("MainForm_Message_001",
                    _hasLoadedGamelistForListEditor ? _currentGamelistPath : UiText.Get("MainForm_NoGamelistLoaded"));
            if (_listCountLabel is not null)
                _listCountLabel.Text = UiText.Format("MainForm_Message_002", _gamesList.Items.Count);
        }
        finally { _gamesList.EndUpdate(); }
        ShowSelectedGame();
    }

    private GameMetadata? GetSelectedGame() =>
        _gamesList.SelectedItems.Count > 0
            ? _gamesList.SelectedItems[0].Tag as GameMetadata
            : null;

    private void RevealSelectedRom()
    {
        var game = GetSelectedGame();
        if (game is null) return;
        if (!File.Exists(game.RomPath))
        {
            ShowMessage(this, UiText.Get("Legacy_0709") + game.RomPath, UiText.Get("Legacy_0597"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = "/select,\"" + game.RomPath + "\"",
            UseShellExecute = true
        });
    }

    private void OpenSelectedRomFolder()
    {
        var game = GetSelectedGame();
        if (game is null) return;
        var folder = Path.GetDirectoryName(game.RomPath);
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            ShowMessage(this, UiText.Get("Legacy_0710"), UiText.Get("Legacy_0598"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = folder,
            UseShellExecute = true
        });
    }

    private void CopySelectedRomPath()
    {
        var game = GetSelectedGame();
        if (game is null) return;
        Clipboard.SetText(game.RomPath);
        _statusLabel.Text = UiText.Get("Legacy_0149");
    }

    private void RemoveSelectedGame()
    {
        var game = GetSelectedGame();
        if (game is null) return;
        var result = ShowMessage(this,
            UiText.Get("Legacy_0502") + game.Name + UiText.Get("Legacy_0503"),
            UiText.Get("Legacy_0599"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (result != DialogResult.Yes) return;
        _games.Remove(game);
        _metadataEditor.Controls.Clear();
        RefreshGameRows();
        _statusLabel.Text = UiText.Get("Legacy_0600") + game.Name + UiText.Get("Legacy_0711");
    }

    private static string FormatSize(long bytes) => bytes switch
    {
        >= 1_073_741_824 => $"{bytes / 1_073_741_824d:0.##} GB",
        >= 1_048_576 => $"{bytes / 1_048_576d:0.##} MB",
        >= 1024 => $"{bytes / 1024d:0.##} KB",
        _ => $"{bytes} B"
    };
}
