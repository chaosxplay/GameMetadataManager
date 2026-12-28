using GameMetadataManager.Domain;
using GameMetadataManager.Services;

namespace GameMetadataManager;

public sealed partial class MainForm
{
    private readonly ScreenScraperBatchService _screenScraperBatchService;
    private readonly ScreenScraperLibraryLookupService _screenScraperLibraryLookupService = new();
    private readonly ProviderCandidateMatchingService _providerCandidateMatchingService;
    private readonly CatalogProviderLookupService _catalogProviderLookupService;
    private readonly ExternalProviderLookupService _externalProviderLookupService;
    private readonly PcStoreLookupService _pcStoreLookupService;
    private readonly LaunchBoxLookupService _launchBoxLookupService = new();
    private readonly ArtworkSourceLookupService _artworkSourceLookupService = new();
    private readonly TheGamesDbCandidateSearchService _theGamesDbCandidateSearchService;
    private readonly TheGamesDbLookupService _theGamesDbLookupService;
    private readonly SupplementalCandidateSearchService _supplementalCandidateSearchService;
    private readonly SupplementalCandidatePreviewService _supplementalCandidatePreviewService;
    private readonly Dictionary<string, string> _manualReviewSelections = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _manualReviewSearchTerms = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _manualReviewApplied = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _batchLookupCancellation;
    private CancellationTokenSource? _selectedScrapeCancellation;
    private Button? _cancelScrapeButton;
    private Button? _fuzzySearchButton;
    private readonly ComboBox _scrapeProviderBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
    private readonly ExternalProviderBatchService _externalProviderBatchService = new();
    private readonly IgdbCandidatePrefetchService _igdbCandidatePrefetchService = new();

    private static ScreenScraperGame MergeScreenScraperCandidateDetails(
        ScreenScraperGame details, ScreenScraperGame candidate) =>
        details with
        {
            Name = string.IsNullOrWhiteSpace(details.Name) ? candidate.Name : details.Name,
            Developer = string.IsNullOrWhiteSpace(details.Developer) ? candidate.Developer : details.Developer,
            Publisher = string.IsNullOrWhiteSpace(details.Publisher) ? candidate.Publisher : details.Publisher,
            Players = string.IsNullOrWhiteSpace(details.Players) ? candidate.Players : details.Players,
            Rating = string.IsNullOrWhiteSpace(details.Rating) ? candidate.Rating : details.Rating,
            Synopsis = string.IsNullOrWhiteSpace(details.Synopsis) ? candidate.Synopsis : details.Synopsis,
            ReleaseDate = string.IsNullOrWhiteSpace(details.ReleaseDate) ? candidate.ReleaseDate : details.ReleaseDate,
            Genre = string.IsNullOrWhiteSpace(details.Genre) ? candidate.Genre : details.Genre,
            AlternateNames = details.AlternateNames.Any() ? details.AlternateNames : candidate.AlternateNames,
            MediaAssets = details.MediaAssets.Any() ? details.MediaAssets : candidate.MediaAssets,
            CountryVersion = string.IsNullOrWhiteSpace(details.CountryVersion) ? candidate.CountryVersion : details.CountryVersion,
            LanguageVersion = string.IsNullOrWhiteSpace(details.LanguageVersion) ? candidate.LanguageVersion : details.LanguageVersion,
            MatchMethod = candidate.MatchMethod,
            MatchedTitle = candidate.MatchedTitle,
            MatchScore = candidate.MatchScore,
            RunnerUpScore = candidate.RunnerUpScore
        };

    private void ApplyScreenScraperResult(
        GameMetadata game, ScreenScraperGame result, string systemId, AppSettings settings,
        bool overwriteExisting = false)
    {
        var outcome = ScreenScraperResultApplicationService.Apply(
            game, result, systemId, settings, overwriteExisting);
        if (outcome.NamePreserved)
            Log(UiText.Format("MainForm_Message_057", game.Name));
        if (outcome.DescriptionPreserved)
            Log(UiText.Format("MainForm_Message_058", game.Name));
    }

    private async Task LookupAllWithScreenScraperAsync()
    {
        if (_games.Count == 0)
        {
            ShowMessage(this, UiText.Get("Legacy_0041"), UiText.Get("Legacy_0576"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var pending = _games.Where(game =>
            string.IsNullOrWhiteSpace(game.ScreenScraperGameId) ||
            string.IsNullOrWhiteSpace(game.ScreenScraperSystemId)).ToList();
        if (!EnsureScrapePlatformSelected(pending)) return;
        if (pending.Count == 0)
        {
            ShowMessage(this, UiText.Get("Legacy_0152"), UiText.Get("Legacy_0421"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var invalidPlatforms = pending
            .Where(game => string.IsNullOrWhiteSpace(GetScrapePlatformId(game)) ||
                GetScrapePlatformId(game).Equals("unknown", StringComparison.OrdinalIgnoreCase) ||
                !PlatformDefinition.All.Any(platform =>
                    platform.Id.Equals(GetScrapePlatformId(game), StringComparison.OrdinalIgnoreCase)))
            .Select(GetScrapePlatformId)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (invalidPlatforms.Length > 0)
        {
            ShowMessage(this,
                UiText.Get("Legacy_0469") +
                string.Join("、", invalidPlatforms) +
                UiText.Get("Legacy_0470"),
                UiText.Get("Legacy_0154"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var confirm = ShowMessage(this,
            UiText.Format("MainForm_Message_059", pending.Count) +
            UiText.Get("Legacy_0471") +
            UiText.Get("Legacy_0472"),
            UiText.Get("Legacy_0155"), MessageBoxButtons.YesNo, MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);
        if (confirm != DialogResult.Yes) return;

        using var batchCancellation = new CancellationTokenSource();
        _batchLookupCancellation = batchCancellation;

        var succeeded = 0;
        var notFound = 0;
        var failed = new List<string>();
        var stoppedByQuota = false;

        SetBusy(true, UiText.Get("Legacy_0424"));
        _progressBar.Style = ProgressBarStyle.Blocks;
        _progressBar.Minimum = 0;
        _progressBar.Maximum = pending.Count;
        _progressBar.Value = 0;

        try
        {
            var settings = await _settingsStore.LoadAsync();
            var result = await _screenScraperLibraryLookupService.LookupAllAsync(
                pending,
                settings,
                GetScrapePlatformId,
                (game, scrapeResult, systemId, currentSettings) =>
                    ApplyScreenScraperResult(game, scrapeResult, systemId, currentSettings),
                (index, total, gameName) =>
                    _statusLabel.Text = UiText.Format("MainForm_Message_062", index, total, gameName),
                (index, total) =>
                    _progressBar.Value = Math.Min(_progressBar.Maximum, index),
                Log,
                batchCancellation.Token);
            succeeded = result.Succeeded;
            notFound = result.NotFound;
            failed.AddRange(result.Failures);
            stoppedByQuota = result.StoppedByQuota;
        }
        catch (Exception ex)
        {
            failed.Add(UiText.Get("Legacy_0427") + ex.Message);
        }
        finally
        {
            _batchLookupCancellation = null;
            RefreshGameRows();
            SetBusy(false);
        }

        var processed = succeeded + notFound + failed.Count;
        var summary = UiText.Format("MainForm_Message_065", succeeded, notFound, failed.Count, processed, pending.Count);
        if (stoppedByQuota)
            summary += UiText.Get("Legacy_0474");
        if (failed.Count > 0)
            summary += UiText.Get("Legacy_0411") + string.Join("\r\n", failed.Take(25)) +
                (failed.Count > 25 ? UiText.Format("MainForm_Message_066", failed.Count - 25) : "");
        summary += UiText.Get("Legacy_0475");
        _statusLabel.Text = UiText.Format("MainForm_Message_067", succeeded, pending.Count);
        if (succeeded > 0)
            await PromptSavePlatformGamelistAsync(succeeded, summary);
        else
            ShowMessage(this, summary, UiText.Get("Legacy_0423"), MessageBoxButtons.OK,
                stoppedByQuota || failed.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
    }

    private async Task LookupSelectedGamesAsync()
    {
        // The ROM checklist is the selection authority on the Game Selection page.
        // Do not read _gamesList.SelectedItems here: that list belongs to another tab
        // and its highlighted rows can be out of sync with the checked ROM entries.
        var selectedGames = _romFilesList.CheckedItems.Cast<ListViewItem>()            .Select(item => item.Tag as GameMetadata)
            .Where(game => game is not null)
            .Cast<GameMetadata>()
            .Distinct()
            .ToList();
        if (selectedGames.Count == 0)
        {
            ShowMessage(this, UiText.Get("Legacy_0137"), UiText.Get("Legacy_0601"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (IsDirectoryPlatformUnknown())
        {
            await SaveSourceSettingsAsync();
            var initialProvider = GetActiveMetadataProvider();
            // The current source is only the dialog's initial preference. If it
            // does not support fuzzy search (for example GameTDB or GitHub Raw),
            // ManualGameSearchForm selects the first available fuzzy-search source
            // and still lets the user choose any other supported source.
            await LookupUnknownPlatformGamesAsync(selectedGames, initialProvider);
            return;
        }

        if (!EnsureScrapePlatformSelected(selectedGames)) return;

        await SaveSourceSettingsAsync();
        var activeProvider = _scrapeProviderBox.SelectedItem?.ToString() ?? "ScreenScraper";
        if (!SourceProviderCatalog.IsAvailable(activeProvider))
        {
            ShowMessage(this, UiText.Format("MainForm_Message_068", activeProvider),
                UiText.Get("Legacy_0422"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (!activeProvider.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase))
        {

            // Skyscraper enforces a 35-ROM batch limit for MobyGames.
            // Keep the same limit and never silently omit selected games.
            if (activeProvider.Equals("MobyGames", StringComparison.OrdinalIgnoreCase) &&
                selectedGames.Count > 35)
            {
                var processFirstBatch = ShowMessage(this,
                    UiText.Get("Legacy_0476") +
                    UiText.Format("MainForm_Message_069", selectedGames.Count) +
                    UiText.Get("Legacy_0477"),
                    UiText.Get("Legacy_0478"), MessageBoxButtons.YesNo, MessageBoxIcon.Information,
                    MessageBoxDefaultButton.Button2);
                if (processFirstBatch != DialogResult.Yes) return;
                selectedGames = selectedGames.Take(35).ToList();
            }

            if (!await PrepareProviderWorkspaceAsync(activeProvider)) return;
            using var externalCancellation = new CancellationTokenSource();
            _selectedScrapeCancellation = externalCancellation;
            await LookupSelectedWithExternalProviderAsync(
                selectedGames, activeProvider, externalCancellation.Token);
            return;
        }

        if (!await PrepareProviderWorkspaceAsync("ScreenScraper")) return;
        using var selectedScrapeCancellation = new CancellationTokenSource();
        _selectedScrapeCancellation = selectedScrapeCancellation;
        var cancellationToken = selectedScrapeCancellation.Token;
        if (selectedGames.Count == 1)
        {
            await LookupSelectedWithScreenScraperAsync(selectedGames[0], cancellationToken);
            return;
        }

        SetBusy(true, UiText.Format("MainForm_Message_070", selectedGames.Count));
        var succeeded = 0;
        var matched = 0;
        var notFound = 0;
        var cancelled = false;
        var stoppedByQuota = 0;
        var failures = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var successfullyMatchedGames = new System.Collections.Concurrent.ConcurrentBag<GameMetadata>();
        _progressBar.Style = ProgressBarStyle.Blocks;
        _progressBar.Minimum = 0;
        _progressBar.Maximum = selectedGames.Count;
        _progressBar.Value = 0;
        try
        {
            var settings = await _settingsStore.LoadAsync();
            var result = await _screenScraperBatchService.LookupSelectedAsync(
                selectedGames,
                settings,
                GetScrapePlatformId,
                (game, scrapeResult, systemId, currentSettings) =>
                {
                    ApplyScreenScraperResult(game, scrapeResult, systemId, currentSettings);
                    successfullyMatchedGames.Add(game);
                },
                (current, total, gameName) =>
                {
                    if (!IsDisposed && IsHandleCreated)
                        BeginInvoke(new Action(() =>
                        {
                            _statusLabel.Text = UiText.Format(
                                "BatchScrape_Status_Progress", current, total, gameName);
                            _progressBar.Value = Math.Min(_progressBar.Maximum, current);
                        }));
                },
                Log,
                cancellationToken);

            succeeded = result.Succeeded;
            matched = result.Matched;
            notFound = result.NotFound;
            cancelled = result.Cancelled;
            stoppedByQuota = result.StoppedByQuota ? 1 : 0;
            foreach (var failure in result.Failures)
                failures.Enqueue(failure);
        }
        catch (Exception ex)
        {
            failures.Enqueue(UiText.Format("BatchScrape_Detail_BatchTask", ex.Message));
            Log(UiText.Format("BatchScrape_Log_Failed", ex.Message));
        }
        finally
        {
            _selectedScrapeCancellation = null;
            RefreshGameRows();
            SetBusy(false);
        }

        _statusLabel.Text = stoppedByQuota != 0
            ? UiText.Format("BatchScrape_Status_QuotaStopped", matched, selectedGames.Count)
            : cancelled
                ? UiText.Format("BatchScrape_Status_Cancelled", matched, selectedGames.Count)
                : UiText.Format("BatchScrape_Status_Completed", succeeded, notFound, failures.Count);
        var report = stoppedByQuota != 0
            ? UiText.Format("BatchScrape_Report_QuotaStopped", matched, succeeded, notFound, failures.Count)
            : cancelled
                ? UiText.Format("BatchScrape_Report_Cancelled", matched, succeeded, notFound, failures.Count)
                : UiText.Format("BatchScrape_Report_Completed", succeeded, notFound, failures.Count);
        if (!failures.IsEmpty)
            report += Environment.NewLine + Environment.NewLine +
                UiText.Get("BatchScrape_Report_Details") + Environment.NewLine +
                string.Join(Environment.NewLine, failures.Take(20));
        if (matched > 0)
            await PromptSavePlatformGamelistAsync(matched, report);
        else
            ShowMessage(this, report, stoppedByQuota != 0 ? UiText.Get("BatchScrape_Title_QuotaStopped") : cancelled ? UiText.Get("BatchScrape_Title_Cancelled") : UiText.Get("BatchScrape_Title_Results"),
                MessageBoxButtons.OK, stoppedByQuota != 0 || cancelled || !failures.IsEmpty
                    ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        if (matched > 0)
            await TryGenerateMiximagesAfterScrapeAsync(successfullyMatchedGames.ToArray(), "ScreenScraper");
    }

    private async Task LookupUnknownPlatformGamesAsync(
        IReadOnlyList<GameMetadata> selectedGames, string initialProvider)
    {
        using var cancellation = new CancellationTokenSource();
        _selectedScrapeCancellation = cancellation;
        var successfulGames = new List<GameMetadata>();
        var failures = new List<string>();
        var skipped = 0;
        var cancelled = false;

        _progressBar.Style = ProgressBarStyle.Blocks;
        _progressBar.Minimum = 0;
        _progressBar.Maximum = Math.Max(1, selectedGames.Count);
        _progressBar.Value = 0;
        _progressBar.Visible = true;

        try
        {
            for (var index = 0; index < selectedGames.Count; index++)
            {
                if (cancellation.IsCancellationRequested)
                {
                    cancelled = true;
                    break;
                }

                var game = selectedGames[index];
                var provider = index == 0 ? initialProvider : GetActiveMetadataProvider();
                var searchTerm = GetExternalSearchTerm(game);
                if (string.IsNullOrWhiteSpace(searchTerm))
                    searchTerm = Path.GetFileNameWithoutExtension(
                        string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);

                _statusLabel.Text = UiText.Format(
                    "UnknownPlatformBatch_Progress", index + 1, selectedGames.Count, game.Name);
                Log(_statusLabel.Text);

                try
                {
                    var request = new SupplementalScrapeRequest(game, provider, searchTerm, "", []);
                    var applied = await SupplementalScrapeGameAsync(
                        request, cancellation.Token, isolatedWorkspace: true, deferSave: true,
                        cancelBatch: cancellation.Cancel);
                    if (applied && game.HasProviderMetadata &&
                        !string.IsNullOrWhiteSpace(game.PlatformId))
                    {
                        successfulGames.Add(game);
                    }
                    else
                    {
                        skipped++;
                    }
                }
                catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                {
                    cancelled = true;
                    break;
                }
                catch (Exception ex)
                {
                    failures.Add(UiText.Format(
                        "BatchScrape_Detail_GameFailed", game.Name, UiText.Normalize(ex.Message)));
                    Log(UiText.Format("BatchScrape_Log_Failed", ex));
                }

                if (cancellation.IsCancellationRequested)
                {
                    cancelled = true;
                    break;
                }

                _progressBar.Style = ProgressBarStyle.Blocks;
                _progressBar.Visible = true;
                _progressBar.Value = Math.Min(_progressBar.Maximum, index + 1);
            }
        }
        finally
        {
            _selectedScrapeCancellation = null;
            _progressBar.Visible = false;
            SetBusy(false);
            RefreshGameRows();
        }

        var savedCount = successfulGames.Count > 0
            ? await PromptSaveUnknownPlatformGamelistsAsync(successfulGames, failures)
            : 0;
        if (successfulGames.Count == 0)
            await RefreshMainMetadataWarningsForGameFoldersAsync();

        foreach (var providerGroup in successfulGames
                     .GroupBy(game => game.Source, StringComparer.OrdinalIgnoreCase)
                     .Where(group => !string.IsNullOrWhiteSpace(group.Key)))
        {
            try
            {
                await TryGenerateMiximagesAfterScrapeAsync(providerGroup.ToArray(), providerGroup.Key);
            }
            catch (Exception ex)
            {
                failures.Add(UiText.Format(
                    "BatchScrape_Detail_GameFailed", providerGroup.Key, UiText.Normalize(ex.Message)));
                Log(UiText.Format("BatchScrape_Log_Failed", ex));
            }
        }

        var report = UiText.Format(
            "UnknownPlatformBatch_Report",
            successfulGames.Count, skipped, failures.Count, selectedGames.Count,
            cancelled ? UiText.Get("UnknownPlatformBatch_CancelledSuffix") : "");
        if (savedCount > 0)
            report += Environment.NewLine + UiText.Format("UnknownPlatformBatch_SavedCount", savedCount);
        else if (successfulGames.Count > 0)
            report += Environment.NewLine + UiText.Get("UnknownPlatformBatch_NotSavedSuffix");
        if (failures.Count > 0)
            report += Environment.NewLine + Environment.NewLine +
                UiText.Get("BatchScrape_Report_Details") + Environment.NewLine +
                string.Join(Environment.NewLine, failures.Take(20));
        _statusLabel.Text = UiText.Format(
            "UnknownPlatformBatch_Status", successfulGames.Count, skipped, failures.Count);
        ShowMessage(this, report, UiText.Get("UnknownPlatformBatch_Title"),
            MessageBoxButtons.OK, cancelled || failures.Count > 0
                ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
    }

    private async Task<int> PromptSaveUnknownPlatformGamelistsAsync(
        IReadOnlyList<GameMetadata> games, ICollection<string> failures)
    {
        var groups = games
            .Where(game => game.HasProviderMetadata &&
                !string.IsNullOrWhiteSpace(game.PlatformId) &&
                !string.IsNullOrWhiteSpace(game.Source))
            .GroupBy(game => (
                Provider: game.Source,
                GameDataFolderName: GetGameDataFolderNameForGame(game)))
            .ToArray();
        if (groups.Length == 0) return 0;

        var targets = groups.Select(group =>
        {
            return new
            {
                Group = group,
                Path = AppPaths.GetGamelistPath(
                    group.Key.GameDataFolderName, group.Key.Provider)
            };
        }).ToArray();
        var targetList = string.Join(Environment.NewLine,
            targets.Select(target =>
                $"{target.Group.Key.Provider} " +
                $"[{target.Group.Key.GameDataFolderName}]: {target.Path}"));
        var prompt = UiText.Format(
            "UnknownPlatformBatch_SavePrompt", games.Count, targets.Length, targetList);
        if (ShowMessage(this, prompt, UiText.Get("UnknownPlatformBatch_SaveTitle"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button1) != DialogResult.Yes)
            return 0;

        var saved = 0;
        foreach (var target in targets)
        {
            try
            {
                var groupGames = target.Group.ToArray();
                await _xmlStore.UpsertGamesAsync(
                    target.Path, groupGames, romRootPath: _romRootFolder);
                saved += groupGames.Length;
                _isSwitchingScrapeProvider = true;
                try
                {
                    _scrapeProviderBox.SelectedItem = target.Group.Key.Provider;
                    SetCurrentGamelistPath(target.Path);
                }
                finally { _isSwitchingScrapeProvider = false; }
                Log(UiText.Format(
                    "UnknownPlatformBatch_Log_Saved", groupGames.Length, target.Path));
            }
            catch (Exception ex)
            {
                failures.Add(UiText.Format(
                    "UnknownPlatformBatch_SaveFailed", target.Group.Key.Provider,
                    string.Join(", ", target.Group.Select(game => game.PlatformId)
                        .Distinct(StringComparer.OrdinalIgnoreCase)),
                    UiText.Normalize(ex.Message)));
                Log(UiText.Get("Scrape_SaveGamelistFailedPrefix") + ex);
            }
        }

        await RefreshMainMetadataWarningsForGameFoldersAsync();

        RefreshGameRows();
        if (saved > 0)
            _statusLabel.Text = UiText.Format("UnknownPlatformBatch_SavedCount", saved);
        return saved;
    }

    private sealed class ProviderPlatformGroupComparer :
        IEqualityComparer<(string Provider, string PlatformId, string GameDataFolderName)>
    {
        public bool Equals(
            (string Provider, string PlatformId, string GameDataFolderName) x,
            (string Provider, string PlatformId, string GameDataFolderName) y) =>
            x.Provider.Equals(y.Provider, StringComparison.OrdinalIgnoreCase) &&
            x.PlatformId.Equals(y.PlatformId, StringComparison.OrdinalIgnoreCase) &&
            x.GameDataFolderName.Equals(y.GameDataFolderName, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode(
            (string Provider, string PlatformId, string GameDataFolderName) value) =>
            HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(value.Provider),
                StringComparer.OrdinalIgnoreCase.GetHashCode(value.PlatformId),
                StringComparer.OrdinalIgnoreCase.GetHashCode(value.GameDataFolderName));
    }

    private async Task LookupSelectedWithScreenScraperAsync(GameMetadata game, CancellationToken cancellationToken)
    {
        SetBusy(true, UiText.Get("Legacy_0141"));
        var metadataApplied = false;
        try
        {
            var settings = await _settingsStore.LoadAsync();
            using var client = new ScreenScraperClient(settings);
            var systemId = await client.ResolveSystemIdAsync(
                GetScrapePlatformId(game), settings.ApiCredentials, cancellationToken);
            var lookup = await client.LookupGameDetailedAsync(
                settings.ApiCredentials, game, systemId, cancellationToken);
            var result = lookup.Game;
            if (result is not null)
                Log(UiText.Format("MainForm_Message_064", game.Name, GetScrapePlatformId(game), result.MatchMethod, result.MatchedTitle, result.Name, result.MatchScore, result.RunnerUpScore));
            if (result is null)
            {
                _statusLabel.Text = UiText.Get("Legacy_0486");
                Log(UiText.Format("MainForm_Message_107", "ScreenScraper"));
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();
            ApplyScreenScraperResult(game, result, systemId, settings);
            metadataApplied = true;
            await _mediaDownloadService.DownloadConfiguredMediaAsync(game, settings, client, cancellationToken);
            RefreshGameRows();
            _statusLabel.Text = UiText.Get("Legacy_0146");
            ShowMessage(this, UiText.Format("MainForm_Message_081", game.Name, result.Id),
                UiText.Get("Legacy_0606"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            await PromptSavePlatformGamelistAsync(1);
        }
        catch (OperationCanceledException)
        {
            RefreshGameRows();
            _statusLabel.Text = UiText.Get("Legacy_0603");
            Log(UiText.Format("MainForm_Message_082", game.Name));
            ShowMessage(this,
                metadataApplied
                    ? UiText.Format("MainForm_Message_083", game.Name)
                    : UiText.Format("MainForm_Message_084", game.Name),
                UiText.Get("Legacy_0603"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            if (metadataApplied)
                await PromptSavePlatformGamelistAsync(1);
        }
        catch (Exception ex)
        {
            _statusLabel.Text = UiText.Get("Legacy_0487");
            ShowMessage(this, ex.Message, UiText.Get("Legacy_0487"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _selectedScrapeCancellation = null;
            SetBusy(false);
        }
        if (metadataApplied)
            await TryGenerateMiximagesAfterScrapeAsync([game], "ScreenScraper");
    }

    private bool IsProviderGamelistPath(string? path) =>
        ProviderGamelistPathPolicy.IsProviderGamelistPath(
            path,
            PlatformDefinition.All.Select(platform => platform.Id),
            GetGameDataFolderName(),
            _games.Select(GetGameDataFolderNameForGame));

    private async Task<bool> PrepareProviderWorkspaceForGameAsync(
        GameMetadata game, string provider)
    {
        var gameDataFolderName = GetGameDataFolderNameForGame(game);
        var result = await _providerWorkspaceService.PrepareAsync(
            [game], provider, "", _romRootFolder,
            gameDataFolderNameOverride: gameDataFolderName);
        if (result is null) return false;

        var targetPath = AppPaths.GetGamelistPath(gameDataFolderName, provider);
        SetCurrentGamelistPath(targetPath);
        RefreshGameRows();
        return true;
    }

    private async Task<bool> PrepareProviderWorkspaceAsync(string provider)
    {
        var result = await _providerWorkspaceService.PrepareAsync(
            _games, provider, _currentGamelistPath, _romRootFolder,
            gameDataFolderNameOverride: GetGameDataFolderName());
        if (result is null) return false;
        if (!result.WasAlreadyActive)
        {
            SetCurrentGamelistPath(result.CurrentGamelistPath);
            RefreshGameRows();
        }
        return true;
    }

    private async Task LookupSelectedWithExternalProviderAsync(
        IReadOnlyList<GameMetadata> selectedGames, string provider, CancellationToken cancellationToken,
        bool deferSave = false, ICollection<string>? deferredFailures = null)
    {
        var succeeded = 0;
        var notFound = 0;
        var successfulGames = new List<GameMetadata>();
        var failures = new List<string>();
        SetBusy(true, UiText.Format("ExternalScrape_Status_Starting", provider, selectedGames.Count));
        _progressBar.Style = ProgressBarStyle.Blocks;
        _progressBar.Minimum = 0;
        _progressBar.Maximum = selectedGames.Count;
        _progressBar.Value = 0;

        try
        {
            var settings = await _settingsStore.LoadAsync();
            using var providerClients = new ExternalProviderClientSession(provider, settings);
            var mediaHttp = providerClients.MediaHttp;
            var tgdb = providerClients.TheGamesDb;
            var arcade = providerClients.ArcadeDb;
            var igdb = providerClients.Igdb;
            var moby = providerClients.MobyGames;
            var pcStore = providerClients.PcStore;
            var launchBox = providerClients.LaunchBox;

            if (provider == "SteamGridDB" &&
                (!settings.ApiCredentials.TryGetValue("SteamGridDB.ApiKey", out var steamGridKey) ||
                 string.IsNullOrWhiteSpace(steamGridKey)))
            {
                var keyMessage = UiText.Get("PcStore_SteamGridDB_ApiKeyRequired");
                Log(keyMessage);
                ShowMessage(this, keyMessage, UiText.Get("Legacy_0491"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (provider == "LaunchBox")
            {
                _statusLabel.Text = UiText.Get("Legacy_0528");
                var databasePath = await launchBox!.EnsureDatabaseAsync(mediaHttp, cancellationToken);
                Log(UiText.Get("Legacy_0493") + databasePath);
            }

            IgdbCandidatePrefetchResult? igdbPrefetch = null;
            var igdbPrefetchIndices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var igdbGamesToPrefetch = provider == "IGDB"
                ? selectedGames.Where(game => !_manualReviewSelections.ContainsKey(
                    BuildManualReviewKey(game.Id, provider))).ToArray()
                : Array.Empty<GameMetadata>();
            for (var index = 0; index < igdbGamesToPrefetch.Length; index++)
                igdbPrefetchIndices[igdbGamesToPrefetch[index].Id] = index;

            if (igdbGamesToPrefetch.Length > 0)
            {
                // Candidate searches run with the same four-worker limit. The
                // service retains results by original game index so selection
                // and metadata application remain sequential on the UI thread.
                igdbPrefetch = await _igdbCandidatePrefetchService.SearchAsync(
                    igdbGamesToPrefetch,
                    async (game, token) =>
                    {
                        var platformId = GetScrapePlatformId(game);
                        var searchTerm = GetExternalSearchTerm(game);
                        return await SearchProviderCandidatesAsync(
                            game, searchTerm, platformId,
                            (term, ct) => providerClients.Igdb!.SearchGamesAsync(term, platformId, ct),
                            candidate => candidate.Id, candidate => candidate.Name, token);
                    },
                    cancellationToken);
            }

            var batchResult = await _externalProviderBatchService.ExecuteAsync(
                selectedGames,
                provider,
                async (game, index, token) =>
                {
                    var platformId = GetScrapePlatformId(game);
                    var searchTerm = _manualReviewSearchTerms.TryGetValue(
                        BuildManualReviewKey(game.Id, provider), out var manualTerm)
                        ? manualTerm
                        : GetExternalSearchTerm(game);

                    ExternalScrapeResult? result;
                    if (provider == "IGDB" &&
                        igdbPrefetchIndices.TryGetValue(game.Id, out var prefetchIndex))
                    {
                        if (igdbPrefetch?.SearchErrors[prefetchIndex] is Exception searchError)
                            throw searchError;
                        result = _catalogProviderLookupService.CreateIgdbResult(
                            igdbPrefetch?.CandidatesByGame[prefetchIndex] ?? Array.Empty<IgdbGame>(),
                            searchTerm, game, platformId, SelectExternalCandidate);
                    }
                    else
                    {
                        result = await LookupExternalProviderGameAsync(
                            provider, platformId, searchTerm, game, settings,
                            tgdb, arcade, igdb, moby, pcStore, launchBox, mediaHttp, token);
                    }

                    return new ExternalProviderLookupOutcome(searchTerm, result);
                },
                async (game, result, token) =>
                {
                    var overwriteExisting = _manualReviewSelections.ContainsKey(
                        BuildManualReviewKey(game.Id, provider));
                    ApplyExternalProviderResult(game, provider, result, settings, overwriteExisting);
                    successfulGames.Add(game);
                    await _mediaDownloadService.DownloadExternalProviderMediaAsync(
                        game, provider, result.MediaUrls, settings, mediaHttp,
                        token, overwriteExisting);
                },
                (game, current, total) =>
                    _statusLabel.Text = UiText.Format(
                        "ExternalScrape_Status_Game", provider, current, total, game.Name),
                value => _progressBar.Value = Math.Min(_progressBar.Maximum, value),
                Log,
                cancellationToken);

            succeeded = batchResult.Succeeded;
            notFound = batchResult.NotFound;
            failures.AddRange(batchResult.Failures);
            if (batchResult.Cancelled)
                Log(UiText.Format("MainForm_Message_091", provider));
        }
        catch (OperationCanceledException)
        {
            Log(UiText.Format("MainForm_Message_091", provider));
        }
        catch (Exception ex)
        {
            failures.Add(UiText.Format("ExternalScrape_Detail_TaskInitializationFailed", UiText.Normalize(ex.Message)));
            // Keep the concise message in the result dialog, but write the full
            // exception (including stack and inner exceptions) to the run log.
            Log(UiText.Format("MainForm_Message_092", provider, ex));

        }
        finally
        {
            if (!deferSave)
                _selectedScrapeCancellation = null;
            RefreshGameRows();
            SetBusy(false);
        }

        if (deferredFailures is not null)
            foreach (var failure in failures)
                deferredFailures.Add(failure);
        var summary = UiText.Format("ExternalScrape_Report", provider, succeeded, notFound, failures.Count);
        if (failures.Count > 0)
            summary += UiText.Format("ExternalScrape_Report_Details", string.Join(Environment.NewLine, failures.Take(20)));
        if (deferSave)
        {
            Log(summary);
        }
        else if (succeeded > 0)
            await PromptSavePlatformGamelistAsync(succeeded, summary, provider);
        else
            ShowMessage(this, summary, UiText.Format("ExternalScrape_Title", provider),
                MessageBoxButtons.OK, failures.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        if (!deferSave && successfulGames.Count > 0)
            await TryGenerateMiximagesAfterScrapeAsync(successfulGames, provider);
    }

    private Task<ExternalScrapeResult?> LookupExternalProviderGameAsync(
        string provider, string platformId, string searchTerm, GameMetadata original,
        AppSettings settings, TheGamesDbClient? tgdb, ArcadeDbClient? arcade,
        IgdbClient? igdb, MobyGamesClient? moby, PcStoreClient? pcStore,
        LaunchBoxClient? launchBox, HttpClient mediaHttp,
        CancellationToken cancellationToken)
    {
        var reviewKey = BuildManualReviewKey(original.Id, provider);
        var hasManualSearchTerm = _manualReviewSearchTerms.TryGetValue(
            reviewKey, out var manualSearchTerm);
        var hasManualSelection = _manualReviewSelections.TryGetValue(
            reviewKey, out var selectedCandidateId);

        return _externalProviderLookupService.LookupAsync(
            provider, platformId, searchTerm, original, settings,
            tgdb, arcade, igdb, moby, pcStore, launchBox, mediaHttp,
            hasManualSearchTerm, manualSearchTerm, hasManualSelection, selectedCandidateId,
            SelectExternalCandidate, Log, cancellationToken);
    }

    private ScreenScraperGame? SelectExternalCandidate(
        IReadOnlyList<ScreenScraperGame> candidates, string searchTerm, string provider,
        IReadOnlyList<string>? searchTerms = null, GameMetadata? original = null) =>
        _providerCandidateMatchingService.SelectCandidate(
            candidates, searchTerm, provider, searchTerms, original);

    private static string BuildManualReviewKey(string gameId, string provider) =>
        gameId + "\u001f" + provider;

    private static bool SupportsSupplementalSearch(string provider) => provider is
        "ScreenScraper" or "TheGamesDB" or "IGDB" or "MobyGames" or
        "Steam" or "GOG" or "SteamGridDB" or "ArcadeDB" or "LaunchBox";

    private async Task StartSupplementalScrapeForSelectedGameAsync()
    {
        if (_busyControlStates.Count > 0) return;
        if (_romFilesList.SelectedItems.Count != 1 ||
            _romFilesList.SelectedItems[0].Tag is not GameMetadata game)
            return;

        if (!_games.Contains(game)) return;

        var provider = GetActiveMetadataProvider();
        if (!SupportsSupplementalSearch(provider))
        {
            ShowMessage(this, UiText.Format("SupplementalScrape_ProviderUnsupported", provider),
                UiText.Get("Legacy_0422"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (!SourceProviderCatalog.IsAvailable(provider))
        {
            ShowMessage(this, UiText.Format("PendingReview_ProviderUnavailable", provider),
                UiText.Get("Legacy_0422"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var searchTerm = GetExternalSearchTerm(game);
        if (string.IsNullOrWhiteSpace(searchTerm))
            searchTerm = Path.GetFileNameWithoutExtension(
                string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);

        var request = new SupplementalScrapeRequest(
            game, provider, searchTerm, "", []);
        using var supplementalCancellation = new CancellationTokenSource();
        _selectedScrapeCancellation = supplementalCancellation;
        try
        {
            var applied = await SupplementalScrapeGameAsync(
                request, supplementalCancellation.Token,
                isolatedWorkspace: true, deferSave: true);
            if (applied && !string.IsNullOrWhiteSpace(game.PlatformId))
            {
                if (game.HasProviderMetadata)
                {
                    var saveFailures = new List<string>();
                    await PromptSaveUnknownPlatformGamelistsAsync([game], saveFailures);
                    if (!string.IsNullOrWhiteSpace(game.Source))
                        await TryGenerateMiximagesAfterScrapeAsync([game], game.Source);
                    if (saveFailures.Count > 0)
                        ShowMessage(this, string.Join(Environment.NewLine, saveFailures),
                            UiText.Get("UnknownPlatformBatch_Title"),
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                else
                {
                    await RefreshMainMetadataWarningsForGameFoldersAsync();
                }
            }
        }
        catch (OperationCanceledException) when (supplementalCancellation.IsCancellationRequested)
        {
            Log(UiText.Get("Legacy_0426"));
            _statusLabel.Text = UiText.Get("Legacy_0603");
        }
        catch (Exception ex)
        {
            Log(UiText.Format("MainForm_Message_092", provider, ex));
            ShowMessage(this, UiText.Normalize(ex.Message),
                UiText.Format("PendingReview_Search_Title", provider),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _selectedScrapeCancellation = null;
        }
    }

    private async Task<bool> SupplementalScrapeGameAsync(
        SupplementalScrapeRequest pending, CancellationToken cancellationToken,
        bool isolatedWorkspace = false, bool deferSave = false, Action? cancelBatch = null)
    {
        var reviewSettings = await _settingsStore.LoadAsync();
        var manualSearchTerm = pending.SearchTerm;
        ScreenScraperGame selectedCandidate;
        SupplementalScrapeCandidate? sourceCandidate;

        while (true)
        {
            if (pending.Candidates.Count == 0)
            {
                IReadOnlyList<ScreenScraperGame> manualCandidates;
                while (true)
                {
                    var enabledProviders = SourceProviderCatalog.Available
                        .Select(source => source.Name)
                        .Where(name => SupportsSupplementalSearch(name))
                        .ToArray();
                    using var searchForm = new ManualGameSearchForm(
                        enabledProviders, pending.Provider, manualSearchTerm, pending.PlatformId,
                        allowBatchCancellation: cancelBatch is not null);
                    var searchDialogResult = searchForm.ShowDialog(this);
                    if (searchForm.BatchCancellationRequested)
                    {
                        cancelBatch?.Invoke();
                        return false;
                    }
                    if (searchDialogResult != DialogResult.OK) return false;
                    manualSearchTerm = searchForm.SearchTerm;
                    pending = pending with
                    {
                        Provider = searchForm.SelectedProvider,
                        PlatformId = searchForm.SelectedPlatformId,
                        SearchTerm = manualSearchTerm,
                        Candidates = []
                    };
                    var previousSearchStatus = _statusLabel.Text;
                    try
                    {
                        SetBusy(true, UiText.Format("PendingReview_Status_Searching", pending.Provider));
                        manualCandidates = await _supplementalCandidateSearchService.SearchAsync(
                            pending, manualSearchTerm, reviewSettings, cancellationToken);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        if (deferSave) throw;
                        ShowMessage(this, UiText.Normalize(ex.Message),
                            UiText.Format("PendingReview_Search_Title", pending.Provider),
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return false;
                    }
                    finally
                    {
                        SetBusy(false);
                        _statusLabel.Text = previousSearchStatus;
                    }

                    manualCandidates = manualCandidates
                        .Where(candidate => !string.IsNullOrWhiteSpace(candidate.Id) &&
                                            !string.IsNullOrWhiteSpace(candidate.Name))
                        .Select(candidate => candidate with
                        {
                            Id = candidate.Id.Trim(),
                            Name = candidate.Name.Trim()
                        })
                        .GroupBy(candidate => candidate.Id, StringComparer.OrdinalIgnoreCase)
                        .Select(group => group.First())
                        .ToArray();

                    if (manualCandidates.Count > 0) break;
                    ShowMessage(this, UiText.Format("PendingReview_Search_NoResults", pending.Provider),
                        UiText.Get("Legacy_0422"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                }

                pending = pending with
                {
                    SearchTerm = manualSearchTerm,
                    Candidates = manualCandidates.Select(SupplementalCandidatePreviewService.ToCandidate).ToArray()
                };
            }

            var previousStatus = _statusLabel.Text;
            try
            {
                SetBusy(true, UiText.Format("PendingReview_Status_LoadingPreviews", pending.Provider));
                pending = await _supplementalCandidatePreviewService.EnrichAsync(
                    pending, reviewSettings, cancellationToken);
            }
            finally
            {
                SetBusy(false);
                _statusLabel.Text = previousStatus;
            }

            var candidates = pending.Candidates.Select(candidate => new ScreenScraperGame(
                candidate.Id, candidate.Name, candidate.Developer, candidate.Publisher,
                candidate.Players, candidate.Rating, candidate.Description, candidate.ReleaseDate,
                candidate.Genre, candidate.AlternateNames.ToArray(),
                candidate.MediaUrls.Select(pair => new ScreenScraperMediaAsset(
                    pair.Key.Equals("screenshot", StringComparison.OrdinalIgnoreCase) ? "ss" : pair.Key,
                    pair.Value, "", "", "")).ToArray(),
                candidate.Region, candidate.Language, "", candidate.MatchedTitle, candidate.MatchScore,
                SourcePlatformId: candidate.SourcePlatformId,
                SourcePlatformName: candidate.SourcePlatformName)).ToArray();

            using var screenshotCache = new CandidateScreenshotCache();
            using var screenshotHttp = NetworkHttpClientFactory.Create(reviewSettings, TimeSpan.FromSeconds(20));
            var cacheStatus = _statusLabel.Text;
            try
            {
                SetBusy(true, UiText.Format("PendingReview_Status_LoadingPreviews", pending.Provider));
                candidates = (await screenshotCache.CacheAsync(
                    candidates, screenshotHttp, cancellationToken)).ToArray();
            }
            finally
            {
                SetBusy(false);
                _statusLabel.Text = cacheStatus;
            }

            var platformName = PlatformDefinition.All.FirstOrDefault(platform =>
                platform.Id.Equals(pending.PlatformId, StringComparison.OrdinalIgnoreCase))?.DisplayName
                ?? pending.PlatformId;
            using var picker = new GameMatchSelectionForm(
                candidates, pending.SearchTerm, pending.Provider, platformName,
                allowBatchCancellation: cancelBatch is not null);
            var pickerResult = picker.ShowDialog(this);
            if (picker.BatchCancellationRequested)
            {
                cancelBatch?.Invoke();
                return false;
            }
            if (picker.RefineSearchRequested)
            {
                // Keep the current query as the starting point and let the user
                // refine it just as in ES-DE's REFINE SEARCH flow.
                manualSearchTerm = pending.SearchTerm;
                pending = pending with { Candidates = [] };
                continue;
            }

            if (pickerResult != DialogResult.OK || picker.SelectedGame is null) return false;
            selectedCandidate = picker.SelectedGame;
            sourceCandidate = pending.Candidates.FirstOrDefault(candidate =>
                candidate.Id.Equals(selectedCandidate.Id, StringComparison.OrdinalIgnoreCase)) ??
                pending.Candidates.FirstOrDefault(candidate =>
                    candidate.Name.Equals(selectedCandidate.Name, StringComparison.OrdinalIgnoreCase) &&
                    candidate.Region.Equals(selectedCandidate.CountryVersion, StringComparison.OrdinalIgnoreCase) &&
                    candidate.Language.Equals(selectedCandidate.LanguageVersion, StringComparison.OrdinalIgnoreCase));
            break;
        }

        var selectedGameForScrape = selectedCandidate with
        {
            MediaAssets = sourceCandidate is not null
                ? sourceCandidate.MediaUrls.Select(pair => new ScreenScraperMediaAsset(
                    pair.Key.Equals("screenshot", StringComparison.OrdinalIgnoreCase) ? "ss" : pair.Key,
                    pair.Value, "", "", "")).ToArray()
                : selectedCandidate.MediaAssets.Where(asset => !File.Exists(asset.Url)).ToArray()
        };
        if (!_games.Contains(pending.Game)) return false;
        if (!_scrapeProviderBox.Items.Cast<object>().Any(value =>
                value.ToString()?.Equals(pending.Provider, StringComparison.OrdinalIgnoreCase) == true))
        {
            ShowMessage(this, UiText.Format("PendingReview_ProviderUnavailable", pending.Provider),
                UiText.Get("Legacy_0422"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        var existingPlatformId = GetScrapePlatformId(pending.Game);
        var platformWasUnresolved = string.IsNullOrWhiteSpace(existingPlatformId) ||
            !PlatformDefinition.All.Any(platform =>
                platform.Id.Equals(existingPlatformId, StringComparison.OrdinalIgnoreCase));
        var resolvedPlatformId = !string.IsNullOrWhiteSpace(pending.PlatformId)
            ? pending.PlatformId
            : !platformWasUnresolved
                ? existingPlatformId
                : ResolveCandidatePlatformId(pending.Provider, selectedGameForScrape);
        if (isolatedWorkspace && string.IsNullOrWhiteSpace(resolvedPlatformId))
        {
            ShowMessage(this, UiText.Get("PendingReview_Search_PlatformCannotResolve"),
                UiText.Format("PendingReview_Search_Title", pending.Provider),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }
        if (!string.IsNullOrWhiteSpace(resolvedPlatformId))
            pending.Game.PlatformId = resolvedPlatformId;

        if (pending.Provider.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase))
        {
            _isSwitchingScrapeProvider = true;
            try
            {
                _scrapeProviderBox.SelectedItem = "ScreenScraper";
                var prepared = isolatedWorkspace
                    ? await PrepareProviderWorkspaceForGameAsync(pending.Game, "ScreenScraper")
                    : await PrepareProviderWorkspaceAsync("ScreenScraper");
                if (!prepared) return false;
            }
            finally { _isSwitchingScrapeProvider = false; }

            SetBusy(true, UiText.Format("PendingReview_Status_Applying", pending.Game.Name));
            var metadataApplied = false;
            try
            {
                using var client = new ScreenScraperClient(reviewSettings);
                var systemId = platformWasUnresolved &&
                    string.IsNullOrWhiteSpace(pending.PlatformId) &&
                    !string.IsNullOrWhiteSpace(selectedGameForScrape.SourcePlatformId)
                    ? selectedGameForScrape.SourcePlatformId
                    : await client.ResolveSystemIdAsync(
                        GetScrapePlatformId(pending.Game),
                        reviewSettings.ApiCredentials, cancellationToken);
                if (string.IsNullOrWhiteSpace(systemId))
                    throw new InvalidOperationException(UiText.Get("PendingReview_Search_PlatformRequired"));
                var detailedCandidate = await client.GetGameByIdAsync(
                    reviewSettings.ApiCredentials, selectedGameForScrape.Id, systemId, cancellationToken);
                var candidateForApplication = detailedCandidate is null
                    ? selectedGameForScrape
                    : MergeScreenScraperCandidateDetails(detailedCandidate, selectedGameForScrape);
                ApplyScreenScraperResult(pending.Game, candidateForApplication,
                    systemId, reviewSettings, overwriteExisting: true);
                metadataApplied = true;
                await _mediaDownloadService.DownloadConfiguredMediaAsync(
                    pending.Game, reviewSettings, client, cancellationToken, overwriteExisting: true);
                RefreshGameRows();
                if (!deferSave)
                    await PromptSavePlatformGamelistAsync(1);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                RefreshGameRows();
                if (metadataApplied && !deferSave)
                    await PromptSavePlatformGamelistAsync(1);
                if (metadataApplied && deferSave)
                    return true;
                throw;
            }
            catch (Exception ex) when (metadataApplied && deferSave)
            {
                Log(UiText.Format("MainForm_Message_092", pending.Provider, ex));
                RefreshGameRows();
                return true;
            }
            finally
            {
                SetBusy(false);
            }
            return metadataApplied;
        }

        var reviewKey = BuildManualReviewKey(pending.Game.Id, pending.Provider);
        try
        {
            _isSwitchingScrapeProvider = true;
            try
            {
                _scrapeProviderBox.SelectedItem = _scrapeProviderBox.Items.Cast<object>()
                    .First(value => value.ToString()?.Equals(pending.Provider, StringComparison.OrdinalIgnoreCase) == true);
                var prepared = isolatedWorkspace
                    ? await PrepareProviderWorkspaceForGameAsync(pending.Game, pending.Provider)
                    : await PrepareProviderWorkspaceAsync(pending.Provider);
                if (!prepared) return false;
            }
            finally { _isSwitchingScrapeProvider = false; }

            _manualReviewApplied.Remove(reviewKey);
            _manualReviewSelections[reviewKey] = selectedCandidate.Id;
            _manualReviewSearchTerms[reviewKey] = pending.Provider.Equals(
                "SteamGridDB", StringComparison.OrdinalIgnoreCase)
                ? selectedCandidate.Name
                : pending.SearchTerm;
            var deferredFailures = deferSave ? new List<string>() : null;
            await LookupSelectedWithExternalProviderAsync(
                [pending.Game], pending.Provider, cancellationToken, deferSave, deferredFailures);
            var applied = _manualReviewApplied.Contains(reviewKey);
            _manualReviewApplied.Remove(reviewKey);
            if (!applied && deferredFailures is { Count: > 0 })
                throw new InvalidOperationException(string.Join(Environment.NewLine, deferredFailures));
            return applied;
        }
        finally
        {
            _manualReviewSelections.Remove(reviewKey);
            _manualReviewSearchTerms.Remove(reviewKey);
            _manualReviewApplied.Remove(reviewKey);
        }
    }


    private static string ResolveCandidatePlatformId(
        string provider, ScreenScraperGame candidate)
    {
        foreach (var platform in PlatformDefinition.All)
        {
            if (provider.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(candidate.SourcePlatformId) &&
                ProviderPlatformMappings.TryGetScreenScraperId(platform.Id, out var screenScraperId) &&
                screenScraperId.Equals(candidate.SourcePlatformId, StringComparison.Ordinal))
                return platform.Id;

            if (provider.Equals("TheGamesDB", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(candidate.SourcePlatformId) &&
                ProviderPlatformMappings.GetTheGamesDbIds(platform.Id).Contains(
                    candidate.SourcePlatformId, StringComparer.Ordinal))
                return platform.Id;

            if (string.IsNullOrWhiteSpace(candidate.SourcePlatformName)) continue;
            var normalizedName = ProviderPlatformMappings.NormalizeName(candidate.SourcePlatformName);
            if (ProviderPlatformMappings.GetAliases(provider, platform.Id, platform.DisplayName)
                .Any(alias => ProviderPlatformMappings.NormalizeName(alias) == normalizedName))
                return platform.Id;
        }

        return "";
    }

    private Task<IReadOnlyList<T>> SearchProviderCandidatesAsync<T>(
        GameMetadata game, string fallbackSearchTerm, string platformId,
        Func<string, CancellationToken, Task<IReadOnlyList<T>>> search,
        Func<T, string> getId, Func<T, string> getTitle,
        CancellationToken cancellationToken)
        where T : class =>
        _providerCandidateMatchingService.SearchCandidatesAsync(
            game, fallbackSearchTerm, platformId, search, getId, getTitle, cancellationToken);

    private void ApplyExternalProviderResult(
        GameMetadata game, string provider, ExternalScrapeResult result, AppSettings settings,
        bool overwriteExisting = false)
    {
        var outcome = ProviderResultApplicationService.Apply(
            game, provider, result, settings, overwriteExisting);
        if (outcome.NamePreserved)
            Log(UiText.Format("MainForm_Message_057", game.Name));
        if (outcome.DescriptionPreserved)
            Log(UiText.Format("MainForm_Message_058", game.Name));

        var reviewKey = BuildManualReviewKey(game.Id, provider);
        if (_manualReviewSelections.ContainsKey(reviewKey))
            _manualReviewApplied.Add(reviewKey);
    }

    private static bool ContainsCjkText(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Any(ch =>
            (ch >= '\u3400' && ch <= '\u4DBF') ||
            (ch >= '\u4E00' && ch <= '\u9FFF') ||
            (ch >= '\uF900' && ch <= '\uFAFF'));

    private static string GetExternalSearchTerm(GameMetadata game)
    {
        var raw = Path.GetFileNameWithoutExtension(
            string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);
        var terms = GameNameMatcher.BuildSearchTerms(game, raw, game.PlatformId);
        return terms.FirstOrDefault() ?? raw.Trim();
    }

    private static string FirstNonEmpty(params string[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? "";
}
