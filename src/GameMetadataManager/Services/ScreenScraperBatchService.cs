using System.Collections.Concurrent;
using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Executes the multi-selection ScreenScraper workflow, including quota-aware
/// concurrency, per-platform system-ID caching, lookup, and configured media
/// download. UI progress, logging presentation, and metadata application are
/// supplied by the caller.
/// </summary>
public sealed class ScreenScraperBatchService
{
    private readonly MediaDownloadService _mediaDownloadService;
    private readonly Func<AppSettings, ScreenScraperClient> _clientFactory;

    public ScreenScraperBatchService(MediaDownloadService mediaDownloadService)
        : this(mediaDownloadService, settings => new ScreenScraperClient(settings)) { }

    internal ScreenScraperBatchService(
        MediaDownloadService mediaDownloadService,
        Func<AppSettings, ScreenScraperClient> clientFactory)
    {
        _mediaDownloadService = mediaDownloadService ??
            throw new ArgumentNullException(nameof(mediaDownloadService));
        _clientFactory = clientFactory ?? throw new ArgumentNullException(nameof(clientFactory));
    }

    public async Task<ScreenScraperBatchResult> LookupSelectedAsync(
        IReadOnlyList<GameMetadata> games,
        AppSettings settings,
        Func<GameMetadata, string> getPlatformId,
        Action<GameMetadata, ScreenScraperGame, string, AppSettings> applyResult,
        Action<int, int, string> reportProgress,
        Action<string> log,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(games);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(getPlatformId);
        ArgumentNullException.ThrowIfNull(applyResult);
        ArgumentNullException.ThrowIfNull(reportProgress);
        ArgumentNullException.ThrowIfNull(log);

        var succeeded = 0;
        var matched = 0;
        var notFound = 0;
        var cancelled = false;
        var stoppedByQuota = 0;
        var failures = new ConcurrentQueue<string>();
        var completed = 0;

        try
        {
            using var client = _clientFactory(settings);
            ScreenScraperQuota? quota = null;
            if (HasMemberAccount(settings))
            {
                quota = await client.GetUserQuotaAsync(settings.ApiCredentials, cancellationToken);
                client.ConfigureRequestRate(quota.MaxRequestsPerMinute);
                if (quota.MaxRequestsPerDay > 0 && quota.RequestsToday >= quota.MaxRequestsPerDay)
                    throw new InvalidOperationException(
                        UiText.Format("MainForm_Message_060", quota.RequestsToday, quota.MaxRequestsPerDay));
                if (quota.MaxFailedRequestsPerDay > 0 &&
                    quota.FailedRequestsToday >= quota.MaxFailedRequestsPerDay)
                    throw new InvalidOperationException(
                        UiText.Format("MainForm_Message_061", quota.FailedRequestsToday, quota.MaxFailedRequestsPerDay));
            }
            else
            {
                client.ConfigureRequestRate(0);
                log(UiText.Get("Legacy_0425"));
            }

            // Use the member account's authorized thread count when available; otherwise stay single-threaded.
            var workerCount = quota is { MaxThreads: > 0 }
                ? Math.Clamp(quota.MaxThreads, 1, 8)
                : 1;
            log(UiText.Format("MainForm_Message_071", quota?.MaxThreads ?? 1, workerCount));

            var systemIds = new ConcurrentDictionary<string, Lazy<Task<string>>>(
                StringComparer.OrdinalIgnoreCase);
            using var workerCancellation =
                CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            try
            {
                await Parallel.ForEachAsync(
                    games,
                    new ParallelOptions
                    {
                        MaxDegreeOfParallelism = workerCount,
                        CancellationToken = workerCancellation.Token
                    },
                    async (game, token) =>
                    {
                        var current = Interlocked.Increment(ref completed);
                        reportProgress(current, games.Count, game.Name);

                        try
                        {
                            token.ThrowIfCancellationRequested();
                            if (!File.Exists(game.RomPath))
                                throw new FileNotFoundException(UiText.Get("Error_RomFileNotFound"), game.RomPath);

                            var platformId = getPlatformId(game);
                            var systemTask = systemIds.GetOrAdd(platformId, _ =>
                                new Lazy<Task<string>>(() => client.ResolveSystemIdAsync(
                                    platformId, settings.ApiCredentials, token))).Value;
                            var systemId = await systemTask;
                            var lookup = await client.LookupGameDetailedAsync(
                                settings.ApiCredentials, game, systemId, token);
                            var result = lookup.Game;
                            if (result is null)
                            {
                                Interlocked.Increment(ref notFound);
                                failures.Enqueue(UiText.Format("BatchScrape_Detail_Unmatched", game.Name));
                                log(UiText.Format("MainForm_Message_063", game.Name, platformId));
                                return;
                            }

                            log(UiText.Format("MainForm_Message_064", game.Name, platformId,
                                result.MatchMethod, result.MatchedTitle, result.Name,
                                result.MatchScore, result.RunnerUpScore));
                            applyResult(game, result, systemId, settings);
                            Interlocked.Increment(ref matched);
                            await _mediaDownloadService.DownloadConfiguredMediaAsync(
                                game, settings, client, token);
                            Interlocked.Increment(ref succeeded);
                            log(UiText.Format("MainForm_Message_072", game.Name));
                        }
                        catch (OperationCanceledException) { throw; }
                        catch (ScreenScraperQuotaException ex)
                        {
                            failures.Enqueue(UiText.Format("BatchScrape_Detail_GameFailed", game.Name, ex.Message));
                            Interlocked.Exchange(ref stoppedByQuota, 1);
                            workerCancellation.Cancel();
                        }
                        catch (HttpRequestException ex) when (ex.StatusCode is
                            System.Net.HttpStatusCode.TooManyRequests or
                            (System.Net.HttpStatusCode)430 or
                            (System.Net.HttpStatusCode)431)
                        {
                            failures.Enqueue(UiText.Format("BatchScrape_Detail_GameFailed", game.Name, ex.Message));
                            Interlocked.Exchange(ref stoppedByQuota, 1);
                            workerCancellation.Cancel();
                        }
                        catch (Exception ex)
                        {
                            failures.Enqueue(UiText.Format("BatchScrape_Detail_GameFailed", game.Name, ex.Message));
                            var quotaError =
                                (ex.Message.Contains(UiText.Get("Legacy_0479"), StringComparison.OrdinalIgnoreCase) ||
                                 ex.Message.Contains(UiText.GetInvariant("Legacy_0479"), StringComparison.OrdinalIgnoreCase)) ||
                                (ex.Message.Contains(UiText.Get("Legacy_0480"), StringComparison.OrdinalIgnoreCase) ||
                                 ex.Message.Contains(UiText.GetInvariant("Legacy_0480"), StringComparison.OrdinalIgnoreCase)) ||
                                (ex.Message.Contains(UiText.Get("Legacy_0481"), StringComparison.OrdinalIgnoreCase) ||
                                 ex.Message.Contains(UiText.GetInvariant("Legacy_0481"), StringComparison.OrdinalIgnoreCase)) ||
                                ex.Message.Contains("HTTP 429", StringComparison.OrdinalIgnoreCase) ||
                                ex.Message.Contains("HTTP 430", StringComparison.OrdinalIgnoreCase) ||
                                ex.Message.Contains("HTTP 431", StringComparison.OrdinalIgnoreCase);
                            if (quotaError)
                            {
                                Interlocked.Exchange(ref stoppedByQuota, 1);
                                workerCancellation.Cancel();
                                log(UiText.Format("MainForm_Message_073", ex.Message));
                            }
                            else
                            {
                                log(UiText.Format("MainForm_Message_074", game.Name, ex.Message));
                            }
                        }
                    });
            }
            catch (OperationCanceledException) when (stoppedByQuota != 0)
            {
                // A rate/quota response cancels pending workers; completed results are retained.
            }
        }
        catch (OperationCanceledException)
        {
            cancelled = stoppedByQuota == 0;
            if (cancelled)
                log(UiText.Format("MainForm_Message_075", matched, succeeded));
        }
        catch (Exception ex)
        {
            failures.Enqueue(UiText.Format("BatchScrape_Detail_BatchTask", ex.Message));
            log(UiText.Format("BatchScrape_Log_Failed", ex.Message));
        }

        return new ScreenScraperBatchResult(
            succeeded, matched, notFound, cancelled, stoppedByQuota != 0, failures.ToArray());
    }

    private static bool HasMemberAccount(AppSettings settings)
    {
        var hasUserName = settings.ApiCredentials.TryGetValue("ScreenScraper.UserName", out var userName) &&
            !string.IsNullOrWhiteSpace(userName);
        var hasPassword = settings.ApiCredentials.TryGetValue("ScreenScraper.UserPassword", out var userPassword) &&
            !string.IsNullOrWhiteSpace(userPassword);
        if (hasUserName != hasPassword)
            throw new InvalidOperationException(UiText.Get("Legacy_0388"));
        return hasUserName && hasPassword;
    }
}

public sealed record ScreenScraperBatchResult(
    int Succeeded,
    int Matched,
    int NotFound,
    bool Cancelled,
    bool StoppedByQuota,
    IReadOnlyList<string> Failures);
