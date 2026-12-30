using System.Drawing;
using System.Windows.Forms;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;

namespace GameMetadataManager;

public sealed partial class MainForm
{
    private readonly RomLibraryScanService _romLibraryScanService;
    private HashSet<string> _mainMetadataMissingRomPaths = new(StringComparer.OrdinalIgnoreCase);

    private async Task ChooseFolderAndScanAsync()
    {
        using var dialog = new FolderBrowserDialog { Description = UiText.Get("Legacy_0040"), UseDescriptionForTitle = true };
        if (Directory.Exists(_currentFolder)) dialog.SelectedPath = _currentFolder;
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        _currentFolder = Path.GetFullPath(dialog.SelectedPath);
        _romRootFolder = _currentFolder;
        // Persist the folder immediately, before scanning. This prevents a failed,
        // cancelled, or interrupted scan from losing the user's latest selection.
        try
        {
            await _settingsStore.SaveLastRomFolderAsync(_currentFolder);
        }
        catch (Exception ex)
        {
            Log(UiText.Format("Runtime_SaveLastRomFolderFailed", ex.Message));
            ShowMessage(this, UiText.Format("Runtime_SaveLastRomFolderFailed", ex.Message),
                UiText.Get("Runtime_SaveSettingsFailedTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        _directoryScrapePlatformId = "";
        _platformBox.SelectedIndex = 0;
        SetCurrentGamelistPath("");
        _folderLabel.Text = _currentFolder;
        Log(UiText.Get("Dialog_SelectRomFolderTitle") + _currentFolder);
        await ScanAsync();
    }

    private async Task ScanAsync()
    {
        if (string.IsNullOrWhiteSpace(_currentFolder)) return;
        SetBusy(true, UiText.Get("Legacy_0693"));
        // Scrape operations reuse this ToolStripProgressBar with task-specific maxima.
        // ROM scanning reports a percentage (0-100), so restore its full range before
        // receiving progress updates from the scan service.
        _progressBar.Style = ProgressBarStyle.Blocks;
        _progressBar.Minimum = 0;
        _progressBar.Maximum = 100;
        _progressBar.Value = 0;
        _games.Clear();
        _gamesList.Items.Clear();
        _romFilesList.Items.Clear();
        try
        {
            var progress = new Progress<int>(value =>
                _progressBar.Value = Math.Clamp(value, _progressBar.Minimum, _progressBar.Maximum));
            var result = await _romLibraryScanService.ScanAsync(
                _currentFolder,
                _platformBox.Text,
                _directoryScrapePlatformId,
                _romRootFolder,
                GetActiveMetadataProvider(),
                UiText.Normalize(UiText.Get("Legacy_0533")),
                progress);

            _directoryScrapePlatformId = result.DirectoryPlatformId;
            _mainMetadataMissingRomPaths = result.MainMetadataMissingRomPaths.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var hasDetectedPlatform = PlatformDefinition.All.Any(platform =>
                platform.Id.Equals(_directoryScrapePlatformId, StringComparison.OrdinalIgnoreCase));
            var selectionMatchesScan = _platformBox.SelectedItem is PlatformListItem currentPlatform &&
                (hasDetectedPlatform
                    ? currentPlatform.Id.Equals(_directoryScrapePlatformId, StringComparison.OrdinalIgnoreCase)
                    : currentPlatform.IsUnrecognized);
            if (result.IsArcadeRomFolder || !selectionMatchesScan)
            {
                var detectedChoice = hasDetectedPlatform
                    ? _platformBox.Items.Cast<PlatformListItem>().FirstOrDefault(choice =>
                        choice.Id.Equals(_directoryScrapePlatformId, StringComparison.OrdinalIgnoreCase))
                    : _platformBox.Items.Cast<PlatformListItem>().FirstOrDefault(choice =>
                        choice.IsUnrecognized);
                _platformBox.SelectedItem = detectedChoice ?? _platformBox.Items[0];
            }

            Log(UiText.Get("Legacy_0572") +
                (string.IsNullOrWhiteSpace(_directoryScrapePlatformId)
                    ? UiText.Get("Runtime_PlatformUndetermined")
                    : _directoryScrapePlatformId));
            _games.AddRange(result.Games);

            // Keep the localization page bound to the same scanned game set and
            // restore its platform choice even when the selected item did not change.
            if (!SetLocalizationPlatform(_directoryScrapePlatformId))
                ApplyLocalizationPlatformSelection();
            SetCurrentGamelistPath(result.GamelistPath);

            if (result.ImportedExistingGamelist)
            {
                Log(UiText.Format("MainForm_Message_008", result.ImportedCount));
                LogUnmatchedGamelistRomPaths("startup import", result.UnmatchedRomPaths);
            }
            else if (result.MissingProviderGamelist)
            {
                var provider = GetActiveMetadataProvider();
                // Restoring a ROM folder at startup should not interrupt the user
                // with an informational dialog when this provider has no gamelist yet.
                // Keep the explanation in the runtime log and show the empty-file state in the UI.
                Log(UiText.Format("MainForm_Message_086", provider));
            }

            // Unknown/mixed directories can have a valid shared provider gamelist
            // and media workspace too. Refresh the editor and selected-game preview
            // regardless of whether the directory itself has one platform ID.
            RefreshGameRows();

            foreach (var game in GamelistWorkspaceService.GetGamesInDisplayOrder(_games, _romRootFolder))
            {
                _romFilesList.Items.Add(CreateRomFileListItem(game));
            }

            Log(UiText.Get("Legacy_0694") + _games.Count + UiText.Get("Legacy_0695") +
                (string.IsNullOrWhiteSpace(_currentGamelistPath)
                    ? UiText.Get("Legacy_0573")
                    : _currentGamelistPath));
            if (string.IsNullOrWhiteSpace(_directoryScrapePlatformId) && _games.Count > 0)
            {
                _statusLabel.Text = UiText.Get("Runtime_UnknownPlatformFuzzyOnly");
                Log(_statusLabel.Text);
            }

            _statusLabel.Text = string.IsNullOrWhiteSpace(_directoryScrapePlatformId) && _games.Count > 0
                ? UiText.Get("Runtime_UnknownPlatformFuzzyOnly")
                : UiText.Format("MainForm_Message_009", _games.Count);
            try
            {
                await _settingsStore.SaveLastRomFolderAsync(_currentFolder, _directoryScrapePlatformId);
            }
            catch (Exception ex)
            {
                Log(UiText.Format("Runtime_SaveLastRomFolderFailed", ex.Message));
            }
        }
        catch (Exception ex)
        {
            ShowMessage(this, ex.Message, UiText.Get("Legacy_0575"),
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            _statusLabel.Text = UiText.Get("Legacy_0575");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private ListViewItem CreateRomFileListItem(GameMetadata game)
    {
        var item = new ListViewItem(GamelistWorkspaceService.GetGameRomDisplayPath(game, _romRootFolder))
            { Tag = game, Checked = true };
        ApplyMainMetadataWarning(item, game);
        return item;
    }

    private void ApplyMainMetadataWarning(ListViewItem item, GameMetadata game)
    {
        _romFilesList.ShowItemToolTips = true;
        var path = NormalizeRomListPath(game.RomPath);
        var missing = path.Length > 0 && _mainMetadataMissingRomPaths.Contains(path);
        item.BackColor = missing ? Color.FromArgb(255, 255, 0) : Color.Empty;
        item.ToolTipText = missing ? UiText.Get("RomList_MainMetadataMissing") : "";
    }

    private async Task RefreshMainMetadataWarningsAsync(string? platformId = null)
    {
        var targetPlatformId = string.IsNullOrWhiteSpace(platformId)
            ? _directoryScrapePlatformId
            : platformId;
        if (string.IsNullOrWhiteSpace(targetPlatformId) || string.IsNullOrWhiteSpace(_romRootFolder))
            _mainMetadataMissingRomPaths.Clear();
        else
        {
            var missing = await _romLibraryScanService.GetMainMetadataMissingRomPathsAsync(
                _games, targetPlatformId, _romRootFolder);
            _mainMetadataMissingRomPaths = missing.ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        foreach (ListViewItem item in _romFilesList.Items)
            if (item.Tag is GameMetadata game)
                ApplyMainMetadataWarning(item, game);
    }

    private async Task RefreshMainMetadataWarningsForGameFoldersAsync()
    {
        if (string.IsNullOrWhiteSpace(_romRootFolder))
        {
            _mainMetadataMissingRomPaths.Clear();
        }
        else
        {
            var missingPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var groups = _games.GroupBy(
                game => GetGameDataFolderNameForGame(game),
                StringComparer.OrdinalIgnoreCase);

            foreach (var group in groups)
            {
                var missing = await _romLibraryScanService
                    .GetMainMetadataMissingRomPathsForStorageFolderAsync(
                        group.ToArray(), _romRootFolder, group.Key);
                foreach (var path in missing)
                    missingPaths.Add(NormalizeRomListPath(path));
            }

            _mainMetadataMissingRomPaths = missingPaths;
        }

        foreach (ListViewItem item in _romFilesList.Items)
            if (item.Tag is GameMetadata game)
                ApplyMainMetadataWarning(item, game);
    }

    private static string NormalizeRomListPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        try
        {
            return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            return "";
        }
    }

    private void LogUnmatchedGamelistRomPaths(string operation, IReadOnlyCollection<string> unmatchedRomPaths)
    {
        if (unmatchedRomPaths.Count == 0) return;

        Log($"Gamelist path diagnostics ({operation}): ROM root='{_romRootFolder}', " +
            $"unmatched XML records={unmatchedRomPaths.Count}: {string.Join(" | ", unmatchedRomPaths.Take(30))}" +
            (unmatchedRomPaths.Count > 30 ? $" | ... and {unmatchedRomPaths.Count - 30} more" : ""));
    }
}
