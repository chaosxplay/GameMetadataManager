using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Executes the per-game portion of an external-provider batch. Provider lookup,
/// metadata application, media downloads, and UI presentation are supplied by
/// the owning application layer.
/// </summary>
public sealed class ExternalProviderBatchService
{
    public async Task<ExternalProviderBatchResult> ExecuteAsync(
        IReadOnlyList<GameMetadata> selectedGames,
        string provider,
        Func<GameMetadata, int, CancellationToken, Task<ExternalProviderLookupOutcome>> lookupGameAsync,
        Func<GameMetadata, ExternalScrapeResult, CancellationToken, Task> applyResultAsync,
        Action<GameMetadata, int, int> reportGameStatus,
        Action<int> reportProgress,
        Action<string> log,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(selectedGames);
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentNullException.ThrowIfNull(lookupGameAsync);
        ArgumentNullException.ThrowIfNull(applyResultAsync);
        ArgumentNullException.ThrowIfNull(reportGameStatus);
        ArgumentNullException.ThrowIfNull(reportProgress);
        ArgumentNullException.ThrowIfNull(log);

        var succeeded = 0;
        var notFound = 0;
        var failures = new List<string>();
        var cancelled = false;

        try
        {
            for (var index = 0; index < selectedGames.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var game = selectedGames[index];
                var stopAfterFailure = false;
                try
                {
                    reportGameStatus(game, index + 1, selectedGames.Count);
                    var outcome = await lookupGameAsync(game, index, cancellationToken);
                    if (outcome.Result is null)
                    {
                        notFound++;
                        log(UiText.Format("MainForm_Message_088", provider, game.Name, outcome.SearchTerm));
                    }
                    else
                    {
                        await applyResultAsync(game, outcome.Result, cancellationToken);
                        succeeded++;
                        log(UiText.Format("MainForm_Message_089", provider, outcome.Result.Name, outcome.Result.Id));
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    failures.Add(UiText.Format(
                        "ExternalScrape_Detail_Game", game.Name, UiText.Normalize(ex.Message)));
                    log(UiText.Format("MainForm_Message_090", provider, game.Name, ex.Message));
                    stopAfterFailure = ex is HttpRequestException http &&
                        http.StatusCode is System.Net.HttpStatusCode.Unauthorized or
                            System.Net.HttpStatusCode.Forbidden or
                            System.Net.HttpStatusCode.TooManyRequests or
                            System.Net.HttpStatusCode.ServiceUnavailable;
                }
                finally
                {
                    reportProgress(index + 1);
                }

                if (stopAfterFailure) break;
                if (index + 1 < selectedGames.Count && provider != "MobyGames")
                    await Task.Delay(provider == "TheGamesDB" ? 1200 : 500, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
        }

        return new ExternalProviderBatchResult(succeeded, notFound, failures, cancelled);
    }
}

public sealed record ExternalProviderLookupOutcome(
    string SearchTerm,
    ExternalScrapeResult? Result);

public sealed record ExternalProviderBatchResult(
    int Succeeded,
    int NotFound,
    IReadOnlyList<string> Failures,
    bool Cancelled);
