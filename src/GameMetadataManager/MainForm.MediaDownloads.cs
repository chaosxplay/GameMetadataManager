using GameMetadataManager.Domain;
using GameMetadataManager.Services;

namespace GameMetadataManager;

public sealed partial class MainForm
{
    private async Task DownloadAllMatchedMediaAsync()
    {
        var matchedGames = _games.Where(game =>
            !string.IsNullOrWhiteSpace(game.ScreenScraperGameId) &&
            !string.IsNullOrWhiteSpace(game.ScreenScraperSystemId)).ToList();
        if (matchedGames.Count == 0)
        {
            ShowMessage(this, UiText.Get("Legacy_0074"),
                UiText.Get("Legacy_0075"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var mediaPreferences = await _settingsStore.LoadAsync();
        var defaultCategories = mediaPreferences.SourceMediaCategories.TryGetValue("ScreenScraper", out var savedCategories)
            ? savedCategories : null;
        using var selection = new MediaSelectionForm(defaultCategories);
        if (selection.ShowDialog(this) != DialogResult.OK) return;
        var selectedMedia = selection.SelectedMedia;
        if (selectedMedia.Count == 0)
        {
            ShowMessage(this, UiText.Get("Legacy_0076"), UiText.Get("Legacy_0077"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        mediaPreferences.SourceMediaCategories["ScreenScraper"] = selectedMedia.Select(media => media.Key).ToList();
        await _settingsStore.SaveAsync(mediaPreferences);
        Log(UiText.Format("MainForm_Message_116", string.Join(", ", selectedMedia.Select(media => media.Key))));

        var totalOperations = matchedGames.Count * selectedMedia.Count;
        if (ShowMessage(this,
            UiText.Format("MainForm_Message_117", matchedGames.Count, selectedMedia.Count, totalOperations) +
            UiText.Get("Legacy_0496"),
            UiText.Get("Legacy_0158"), MessageBoxButtons.YesNo, MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        using var batchCancellation = new CancellationTokenSource();
        _batchLookupCancellation = batchCancellation;

        var downloaded = 0;
        var skipped = 0;        var failed = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var stoppedByQuota = false;
        var completed = 0;
        var delayMilliseconds = 6000;
        var downloadConcurrency = 1;

        SetBusy(true, UiText.Get("Legacy_0159"));
        _progressBar.Style = ProgressBarStyle.Blocks;
        _progressBar.Minimum = 0;
        _progressBar.Maximum = Math.Max(1, totalOperations);
        _progressBar.Value = 0;

        try
        {
            var settings = await _settingsStore.LoadAsync();
            if (string.IsNullOrWhiteSpace(settings.OutputFolder))
            {
                settings.OutputFolder = AppPaths.GameDataDirectory;
                await _settingsStore.SaveAsync(settings);
            }

            using var client = new ScreenScraperClient(settings);
            ScreenScraperQuota? quota = null;
            if (HasScreenScraperMemberAccount(settings))
            {
                quota = await client.GetUserQuotaAsync(settings.ApiCredentials, batchCancellation.Token);
                if (quota.MaxRequestsPerDay > 0 && quota.RequestsToday >= quota.MaxRequestsPerDay)
                    throw new InvalidOperationException(
                        UiText.Format("MainForm_Message_060", quota.RequestsToday, quota.MaxRequestsPerDay));
                if (quota.MaxRequestsPerMinute > 0)
                    delayMilliseconds = Math.Max(1200,
                        (int)Math.Ceiling(60000d / quota.MaxRequestsPerMinute) + 250);
            }
            else
            {
                client.ConfigureRequestRate(0);
                Log(UiText.Get("Legacy_0473"));
            }

            // Use the member account's authorized worker count when available; otherwise stay single-threaded.
            downloadConcurrency = quota is { MaxThreads: > 0 }
                ? Math.Clamp(quota.MaxThreads, 1, 8)
                : 1;
            Log(UiText.Format("MainForm_Message_118", quota?.MaxThreads ?? 1, downloadConcurrency));

            var operations = matchedGames
                .SelectMany(game => selectedMedia.Select(media => (Game: game, Media: media)))
                .ToArray();
            using var workerCancellation = CancellationTokenSource.CreateLinkedTokenSource(batchCancellation.Token);
            using var requestStartGate = new SemaphoreSlim(1, 1);
            var lastRequestStart = DateTimeOffset.MinValue;
            var mediaStateLock = new object();

            try
            {
                await Parallel.ForEachAsync(
                    operations,
                    new ParallelOptions
                    {
                        MaxDegreeOfParallelism = downloadConcurrency,
                        CancellationToken = workerCancellation.Token
                    },
                    async (operation, token) =>
                    {
                        var game = operation.Game;
                        var media = operation.Media;
                        var current = Interlocked.Increment(ref completed);
                        if (!IsDisposed && IsHandleCreated)
                            BeginInvoke(new Action(() =>
                            {
                                _statusLabel.Text = UiText.Format("MainForm_Message_119", current, totalOperations, game.Name, media.Key);
                                _progressBar.Value = Math.Min(_progressBar.Maximum, current);
                            }));

                        try
                        {
                            token.ThrowIfCancellationRequested();
                            var platformFolder = Path.Combine(settings.OutputFolder, GetGameDataFolderName(GetScrapePlatformId(game)), "ScreenScraper");
                            var mediaFolder = AppPaths.AppendRomRelativeDirectory(
                                Path.Combine(platformFolder, AppPaths.GetMediaSubdirectory(media.Key)),
                                GamelistWorkspaceService.GetGameRomRelativeDirectory(game, _romRootFolder));
                            Directory.CreateDirectory(mediaFolder);
                            var existingPath = game.Media.TryGetValue(media.Key, out var savedPath)
                                ? MediaDownloadService.FindStoredMediaFile(mediaFolder, savedPath)
                                : null;
                            existingPath ??= MediaDownloadService.FindExistingMediaFile(mediaFolder,
                                string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName,
                                media.Key);
                            if (existingPath is not null)
                            {
                                lock (mediaStateLock) game.Media[media.Key] = existingPath;
                            }

                            if (!selection.OverwriteExisting && existingPath is not null)
                            {
                                Interlocked.Increment(ref skipped);
                                return;
                            }

                            // Space request starts according to the account's per-minute quota,
                            // but release the gate before downloading so transfers can overlap.
                            await requestStartGate.WaitAsync(token);
                            try
                            {
                                var wait = TimeSpan.FromMilliseconds(delayMilliseconds) -
                                    (DateTimeOffset.UtcNow - lastRequestStart);
                                if (lastRequestStart != DateTimeOffset.MinValue && wait > TimeSpan.Zero)
                                    await Task.Delay(wait, token);
                                lastRequestStart = DateTimeOffset.UtcNow;
                            }
                            finally
                            {
                                requestStartGate.Release();
                            }

                            var fileBaseName = Path.GetFileNameWithoutExtension(
                                string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);
                            var result = await client.DownloadMediaAsync(
                                media,
                                mediaFolder,
                                fileBaseName,
                                game.ScreenScraperMediaAssets,
                                token,
                                selection.OverwriteExisting);
                            if (result.Downloaded)
                            {
                                lock (mediaStateLock) game.Media[media.Key] = result.FilePath;
                                Interlocked.Increment(ref downloaded);
                            }
                            else if (result.Message.Contains("CRCOK", StringComparison.OrdinalIgnoreCase) ||
                                     result.Message.Contains("MD5OK", StringComparison.OrdinalIgnoreCase) ||
                                     result.Message.Contains("SHA1OK", StringComparison.OrdinalIgnoreCase))
                            {
                                Interlocked.Increment(ref skipped);
                            }
                            else
                            {
                                Interlocked.Increment(ref skipped);
                                if (result.Message.Contains("NOMEDIA", StringComparison.OrdinalIgnoreCase))
                                    failed.Enqueue(UiText.Format("MainForm_Message_120", game.Name, media.Key));
                            }
                        }
                        catch (OperationCanceledException)
                        {
                            throw;
                        }
                        catch (ScreenScraperQuotaException ex)
                        {
                            failed.Enqueue($"{game.Name} / {media.Key}：{ex.Message}");
                            stoppedByQuota = true;
                            workerCancellation.Cancel();
                        }
                        catch (HttpRequestException ex) when (ex.StatusCode is
                            System.Net.HttpStatusCode.TooManyRequests or
                            (System.Net.HttpStatusCode)430 or
                            (System.Net.HttpStatusCode)431)
                        {
                            failed.Enqueue($"{game.Name} / {media.Key}：{ex.Message}");
                            stoppedByQuota = true;
                            workerCancellation.Cancel();
                        }
                        catch (Exception ex)
                        {
                            failed.Enqueue($"{game.Name} / {media.Key}：{ex.Message}");
                        }
                    });
            }
            catch (OperationCanceledException) when (stoppedByQuota)
            {
                // A quota response cancels pending work; already completed files are retained.
            }
        }
        catch (OperationCanceledException)
        {
            failed.Enqueue(UiText.Get("Legacy_0162"));
        }
        catch (Exception ex)
        {
            failed.Enqueue(UiText.Get("Legacy_0428") + ex.Message);
        }
        finally
        {
            _batchLookupCancellation = null;
            RefreshGameRows();
            SetBusy(false);
        }

        var summary = UiText.Format("MainForm_Message_121", downloaded, skipped, failed.Count);
        if (stoppedByQuota)
            summary += UiText.Get("Legacy_0506");
        if (failed.Count > 0)
            summary += UiText.Get("Legacy_0497") + string.Join("\r\n", failed.Take(30)) +
                (failed.Count > 30 ? UiText.Format("MainForm_Message_066", failed.Count - 30) : "");
        summary += UiText.Get("Legacy_0498");
        _statusLabel.Text = UiText.Format("MainForm_Message_122", downloaded, skipped, failed.Count);
        ShowMessage(this, summary, UiText.Get("Legacy_0610"), MessageBoxButtons.OK,
            stoppedByQuota || failed.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
    }

    private async Task DownloadSelectedMediaAsync()
    {
        var game = GetSelectedGame();
        if (game is null) return;

        var mediaPreferences = await _settingsStore.LoadAsync();
        var defaultCategories = mediaPreferences.SourceMediaCategories.TryGetValue("ScreenScraper", out var savedCategories)
            ? savedCategories : null;
        using var selection = new MediaSelectionForm(defaultCategories);
        if (selection.ShowDialog(this) != DialogResult.OK) return;
        var selectedMedia = selection.SelectedMedia;
        if (selectedMedia.Count == 0)
        {
            ShowMessage(this, UiText.Get("Legacy_0076"), UiText.Get("Legacy_0077"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        mediaPreferences.SourceMediaCategories["ScreenScraper"] = selectedMedia.Select(media => media.Key).ToList();
        await _settingsStore.SaveAsync(mediaPreferences);
        Log(UiText.Format("MainForm_Message_116", string.Join(", ", selectedMedia.Select(media => media.Key))));

        SetBusy(true, UiText.Get("Legacy_0163"));
        try
        {
            var settings = await _settingsStore.LoadAsync();
            if (string.IsNullOrWhiteSpace(game.ScreenScraperGameId) ||
                string.IsNullOrWhiteSpace(game.ScreenScraperSystemId))
                throw new InvalidOperationException(UiText.Get("Legacy_0164"));

            if (string.IsNullOrWhiteSpace(settings.OutputFolder))
            {
                settings.OutputFolder = AppPaths.GameDataDirectory;
                await _settingsStore.SaveAsync(settings);
            }

            var platformFolder = Path.Combine(settings.OutputFolder, GetGameDataFolderName(GetScrapePlatformId(game)), "ScreenScraper");
            Directory.CreateDirectory(platformFolder);
            var fileBaseName = Path.GetFileNameWithoutExtension(
                string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);
            using var client = new ScreenScraperClient(settings);
            var results = new List<ScreenScraperMediaResult>();
            var completed = 0;

            foreach (var media in selectedMedia)
            {
                completed++;
                _statusLabel.Text = UiText.Format("MainForm_Message_123", completed, selectedMedia.Count, media.Key);
                var mediaFolder = AppPaths.AppendRomRelativeDirectory(
                    Path.Combine(platformFolder, AppPaths.GetMediaSubdirectory(media.Key)),
                    GamelistWorkspaceService.GetGameRomRelativeDirectory(game, _romRootFolder));
                Directory.CreateDirectory(mediaFolder);
                var existingMediaPath = game.Media.TryGetValue(media.Key, out var savedMediaPath)
                    ? MediaDownloadService.FindStoredMediaFile(mediaFolder, savedMediaPath)
                    : null;
                existingMediaPath ??= MediaDownloadService.FindExistingMediaFile(mediaFolder,
                    string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName,
                    media.Key);
                if (existingMediaPath is not null)
                    game.Media[media.Key] = existingMediaPath;

                if (!selection.OverwriteExisting && existingMediaPath is not null)
                {
                    results.Add(new ScreenScraperMediaResult(
                        media.Key, false, UiText.Get("Legacy_0165"), existingMediaPath));
                    continue;
                }

                var result = await client.DownloadMediaAsync(
                    media,
                    mediaFolder,
                    fileBaseName,
                    game.ScreenScraperMediaAssets,
                    overwriteExisting: selection.OverwriteExisting);
                results.Add(result);
                if (result.Downloaded)
                    game.Media[media.Key] = result.FilePath;
            }

            RefreshGameRows();
            var downloaded = results.Count(result => result.Downloaded);
            var report = string.Join(Environment.NewLine,
                results.Select(result => $"{result.Key}：{result.Message}"));
            _statusLabel.Text = UiText.Format("MainForm_Message_124", downloaded, results.Count);
            ShowMessage(this,
                UiText.Format("MainForm_Message_125", downloaded, results.Count - downloaded, report, platformFolder),
                UiText.Get("Legacy_0611"), MessageBoxButtons.OK,
                downloaded > 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            _statusLabel.Text = UiText.Get("Legacy_0612");
            ShowMessage(this, ex.Message, UiText.Get("Legacy_0612"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { SetBusy(false); }
    }
}
