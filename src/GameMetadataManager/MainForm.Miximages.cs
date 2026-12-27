using GameMetadataManager.Domain;
using GameMetadataManager.Services;

namespace GameMetadataManager;

public sealed partial class MainForm
{
    private void UpdateMiximageButtonAvailability()
    {
        if (_generateMiximageButton is null || _generateMiximageButton.IsDisposed) return;
        _generateMiximageButton.Enabled = GetActiveMetadataProvider().Equals(
            "ScreenScraper", StringComparison.OrdinalIgnoreCase);
    }

    private async Task OpenMiximageGeneratorAsync()
    {
        if (!GetActiveMetadataProvider().Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase))
            return;
    {
        if (_games.Count == 0)
        {
            ShowMessage(this, UiText.Get("Miximage_NoGames"), UiText.Get("Miximage_Title"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        // Checked ROM entries are the selection authority on the Game Selection page.
        var selectedGames = _romFilesList.CheckedItems.Cast<ListViewItem>()
            .Select(item => item.Tag as GameMetadata)
            .Where(game => game is not null)
            .Cast<GameMetadata>()
            .Distinct()
            .ToList();
        if (selectedGames.Count == 0)
        {
            ShowMessage(this, UiText.Get("Miximage_SelectGames"), UiText.Get("Miximage_Title"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (_selectedScrapeCancellation is { IsCancellationRequested: false })
        {
            ShowMessage(this, UiText.Get("Miximage_ScrapeInProgress"), UiText.Get("Miximage_Title"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (_miximageGenerationCts is not null) return;

        var settings = await _settingsStore.LoadAsync();
        using var dialog = new MiximageGeneratorForm(settings.Miximage);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        settings.Miximage = dialog.Options;
        await _settingsStore.SaveAsync(settings);
        await GenerateMiximagesForCurrentGamesAsync(settings.Miximage, selectedGames);
    }

    private async Task GenerateMiximagesForCurrentGamesAsync(
        MiximageOptions options,
        IReadOnlyList<GameMetadata> gamesToProcess,
        bool showSummary = true)
    {
        var games = gamesToProcess.ToArray();
        if (games.Length == 0) return;

        using var cancellation = new CancellationTokenSource();
        _miximageGenerationCts = cancellation;
        SetBusy(true, UiText.Format("Miximage_Started", games.Length));
        _progressBar.Style = ProgressBarStyle.Blocks;
        _progressBar.Value = 0;
        _progressBar.Minimum = 0;
        _progressBar.Maximum = Math.Max(1, games.Length);

        var generated = 0;
        var skipped = 0;
        var missingScreenshot = 0;
        var failed = 0;
        var cancelled = false;

        try
        {
            for (var index = 0; index < games.Length; index++)
            {
                cancellation.Token.ThrowIfCancellationRequested();
                var game = games[index];
                try
                {
                    var platformId = GetScrapePlatformId(game);
                    if (string.IsNullOrWhiteSpace(platformId))
                        platformId = ResolvePlatformId(_platformBox.Text) ?? _directoryScrapePlatformId;
                    if (string.IsNullOrWhiteSpace(platformId))
                        throw new InvalidOperationException(UiText.Get("Miximage_InvalidGamePath"));
                    var platformFolder = GetGameDataFolderName(platformId);
                    var romFileName = string.IsNullOrWhiteSpace(game.FileName)
                        ? Path.GetFileName(game.RomPath)
                        : game.FileName;
                    if (string.IsNullOrWhiteSpace(romFileName))
                        throw new InvalidOperationException(UiText.Get("Miximage_InvalidGamePath"));
                    var relativeDirectory = GamelistWorkspaceService.GetGameRomRelativeDirectory(game, _romRootFolder);

                    var result = await _miximageGeneratorService.GenerateForGameAsync(
                        platformFolder, romFileName, relativeDirectory,
                        options, cancellation.Token);
                    switch (result.Status)
                    {
                        case MiximageGenerationStatus.Generated:
                            generated++;
                            Log(UiText.Format("Miximage_LogGenerated", game.Name, result.OutputPath));
                            break;
                        case MiximageGenerationStatus.SkippedExisting:
                            skipped++;
                            Log(UiText.Format("Miximage_LogSkipped", game.Name));
                            break;
                        case MiximageGenerationStatus.MissingScreenshot:
                            missingScreenshot++;
                            Log(UiText.Format("Miximage_LogMissingScreenshot", game.Name));
                            break;
                        default:
                            failed++;
                            Log(UiText.Format("Miximage_LogFailed", game.Name, result.Message));
                            break;
                    }

                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    failed++;
                    Log(UiText.Format("Miximage_LogFailed", game.Name, ex.Message));
                }

                _progressBar.Value = Math.Min(index + 1, _progressBar.Maximum);
                _statusLabel.Text = UiText.Format("Miximage_Progress", index + 1, games.Length);
            }
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
        }
        finally
        {
            _miximageGenerationCts = null;
            if (!IsDisposed)
            {
                SetBusy(false);
                _progressBar.Value = 0;
            }
        }

        var summary = UiText.Format(
            cancelled ? "Miximage_Cancelled" : "Miximage_Summary",
            generated, skipped, missingScreenshot, failed);
        if (IsDisposed) return;
        Log(summary);
        _statusLabel.Text = summary;
        if (showSummary)
            ShowMessage(this, summary, UiText.Get("Miximage_Title"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);

        if (_romFilesList.SelectedItems.Count > 0 &&
            _romFilesList.SelectedItems[0].Tag is GameMetadata selectedGame)
            RefreshScrapeResultPreview(selectedGame);
    }
    private async Task TryGenerateMiximagesAfterScrapeAsync(
        IReadOnlyList<GameMetadata> games, string provider)
    {
        if (games.Count == 0 || IsDisposed || _miximageGenerationCts is not null ||
            !provider.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase)) return;

        try
        {
            var settings = await _settingsStore.LoadAsync();
            if (!settings.Miximage.GenerateAfterScrape) return;

            Log(UiText.Format("Miximage_AutoStarted", games.Count));
            await GenerateMiximagesForCurrentGamesAsync(
                settings.Miximage, games, showSummary: false);
        }
        catch (Exception ex)
        {
            // Miximage generation is optional and must never change the scrape result.
            Log(UiText.Format("Miximage_AutoFailed", ex.Message));
        }
    }

}
