using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Executes the sequential all-games ScreenScraper lookup workflow.
/// Confirmation, UI progress presentation, metadata application, and save prompts
/// remain with MainForm.
/// </summary>
public sealed class ScreenScraperLibraryLookupService
{
    public async Task<ScreenScraperLibraryLookupResult> LookupAllAsync(
        IReadOnlyList<GameMetadata> games,
        AppSettings settings,
        Func<GameMetadata, string> getPlatformId,
        Action<GameMetadata, ScreenScraperGame, string, AppSettings> applyResult,
        Action<int, int, string> reportStatus,
        Action<int, int> reportCompleted,
        Action<string> log,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(games);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(getPlatformId);
        ArgumentNullException.ThrowIfNull(applyResult);
        ArgumentNullException.ThrowIfNull(reportStatus);
        ArgumentNullException.ThrowIfNull(reportCompleted);
        ArgumentNullException.ThrowIfNull(log);

        var systemIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var platformResolutionErrors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var delayMilliseconds = 6000;
        var succeeded = 0;
        var notFound = 0;
        var failed = new List<string>();
        var stoppedByQuota = false;

        try
        {
            using var client = new ScreenScraperClient(settings);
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
                if (quota.MaxRequestsPerMinute > 0)
                    delayMilliseconds = Math.Max(1200,
                        (int)Math.Ceiling(60000d / quota.MaxRequestsPerMinute) + 250);
            }
            else
            {
                client.ConfigureRequestRate(0);
                log(UiText.Get("Legacy_0425"));
            }

            for (var index = 0; index < games.Count; index++)
            {
                var game = games[index];
                try
                {
                    if (!File.Exists(game.RomPath))
                        throw new FileNotFoundException(UiText.Get("Error_RomFileNotFound"), game.RomPath);

                    var platformId = getPlatformId(game);
                    if (!systemIds.TryGetValue(platformId, out var systemId))
                    {
                        if (platformResolutionErrors.TryGetValue(platformId, out var previousError))
                            throw new InvalidOperationException(previousError);

                        try
                        {
                            systemId = await client.ResolveSystemIdAsync(
                                platformId, settings.ApiCredentials, cancellationToken);
                            systemIds.Add(platformId, systemId);
                        }
                        catch (Exception ex) when (ex is not OperationCanceledException)
                        {
                            platformResolutionErrors[platformId] = ex.Message;
                            throw;
                        }
                    }

                    reportStatus(index + 1, games.Count, game.Name);
                    var lookup = await client.LookupGameDetailedAsync(
                        settings.ApiCredentials, game, systemId, cancellationToken);
                    var result = lookup.Game;
                    if (result is null)
                    {
                        notFound++;
                        log(UiText.Format("MainForm_Message_063", game.Name, platformId));
                    }
                    else
                    {
                        log(UiText.Format("MainForm_Message_064", game.Name, platformId,
                            result.MatchMethod, result.MatchedTitle, result.Name,
                            result.MatchScore, result.RunnerUpScore));
                        applyResult(game, result, systemId, settings);
                        succeeded++;
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (ScreenScraperQuotaException ex)
                {
                    failed.Add($"{game.Name}：{ex.Message}");
                    stoppedByQuota = true;
                    break;
                }
                catch (HttpRequestException ex) when (ex.StatusCode is
                    System.Net.HttpStatusCode.TooManyRequests or
                    (System.Net.HttpStatusCode)430 or
                    (System.Net.HttpStatusCode)431)
                {
                    failed.Add($"{game.Name}：{ex.Message}");
                    stoppedByQuota = true;
                    break;
                }
                catch (Exception ex)
                {
                    failed.Add($"{game.Name}：{ex.Message}");
                }
                finally
                {
                    reportCompleted(index + 1, games.Count);
                }

                if (index + 1 < games.Count)
                    await Task.Delay(TimeSpan.FromMilliseconds(delayMilliseconds), cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            failed.Add(UiText.Get("Legacy_0426"));
        }
        catch (Exception ex)
        {
            failed.Add(UiText.Get("Legacy_0427") + ex.Message);
        }

        return new ScreenScraperLibraryLookupResult(
            succeeded, notFound, failed, stoppedByQuota);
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

public sealed record ScreenScraperLibraryLookupResult(
    int Succeeded,
    int NotFound,
    IReadOnlyList<string> Failures,
    bool StoppedByQuota);
