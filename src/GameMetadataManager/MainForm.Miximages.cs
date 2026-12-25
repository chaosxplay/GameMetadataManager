using GameMetadataManager.Domain;
using GameMetadataManager.Services;

namespace GameMetadataManager;

public sealed partial class MainForm
{
    private async Task OpenMiximageGeneratorAsync()
    {
        if (_games.Count == 0)
        {
            ShowMessage(this, UiText.Get("Miximage_NoGames"), UiText.Get("Miximage_Title"),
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
        await GenerateMiximagesForCurrentGamesAsync(settings.Miximage);
    }

    private async Task GenerateMiximagesForCurrentGamesAsync(
        MiximageOptions options,
        IReadOnlyList<GameMetadata>? gamesToProcess = null,
        string? providerOverride = null,
        bool showSummary = true)
    {
        var games = (gamesToProcess ?? _games).ToArray();
        if (games.Length == 0) return;

        var provider = providerOverride ?? _scrapeProviderBox.SelectedItem?.ToString();
        if (string.IsNullOrWhiteSpace(provider)) provider = "ScreenScraper";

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
        var exported = 0;
        var exportSkipped = 0;
        var exportFailed = 0;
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
                        platformFolder, provider, romFileName, relativeDirectory,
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

                    if (options.ExportToEsDeMediaRoot &&
                        result.Status is MiximageGenerationStatus.Generated or MiximageGenerationStatus.SkippedExisting)
                    {
                        var exportResult = await _miximageExportService.ExportAsync(
                            result.OutputPath, options.EsDeMediaRoot, platformFolder,
                            relativeDirectory, options.OverwriteExisting, cancellation.Token);
                        switch (exportResult.Status)
                        {
                            case MiximageExportStatus.Exported:
                            case MiximageExportStatus.AlreadyInDestination:
                                exported++;
                                Log(UiText.Format("Miximage_LogExported", game.Name, exportResult.DestinationPath));
                                break;
                            case MiximageExportStatus.SkippedExisting:
                                exportSkipped++;
                                Log(UiText.Format("Miximage_LogExportSkipped", game.Name, exportResult.DestinationPath));
                                break;
                            default:
                                exportFailed++;
                                Log(UiText.Format("Miximage_LogExportFailed", game.Name, exportResult.Message));
                                break;
                        }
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
            generated, skipped, missingScreenshot, failed, exported, exportSkipped, exportFailed);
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
        if (games.Count == 0 || IsDisposed || _miximageGenerationCts is not null) return;

        try
        {
            var settings = await _settingsStore.LoadAsync();
            if (!settings.Miximage.GenerateAfterScrape) return;

            Log(UiText.Format("Miximage_AutoStarted", games.Count));
            await GenerateMiximagesForCurrentGamesAsync(
                settings.Miximage, games, providerOverride: provider, showSummary: false);
        }
        catch (Exception ex)
        {
            // Miximage generation is optional and must never change the scrape result.
            Log(UiText.Format("Miximage_AutoFailed", ex.Message));
        }
    }

}
