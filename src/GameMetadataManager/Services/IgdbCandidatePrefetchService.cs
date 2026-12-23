using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Runs the IGDB candidate-query phase in parallel while retaining per-game
/// results and errors for the later, sequential selection/application phase.
/// </summary>
public sealed class IgdbCandidatePrefetchService
{
    public async Task<IgdbCandidatePrefetchResult> SearchAsync(
        IReadOnlyList<GameMetadata> games,
        Func<GameMetadata, CancellationToken, Task<IReadOnlyList<IgdbGame>>> searchCandidatesAsync,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(games);
        ArgumentNullException.ThrowIfNull(searchCandidatesAsync);

        var candidatesByGame = new IReadOnlyList<IgdbGame>?[games.Count];
        var searchErrors = new Exception?[games.Count];

        await Parallel.ForEachAsync(
            Enumerable.Range(0, games.Count),
            new ParallelOptions
            {
                MaxDegreeOfParallelism = 4,
                CancellationToken = cancellationToken
            },
            async (index, token) =>
            {
                try
                {
                    candidatesByGame[index] = await searchCandidatesAsync(games[index], token);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    searchErrors[index] = ex;
                }
            });

        return new IgdbCandidatePrefetchResult(candidatesByGame, searchErrors);
    }
}

public sealed record IgdbCandidatePrefetchResult(
    IReadOnlyList<IgdbGame>?[] CandidatesByGame,
    Exception?[] SearchErrors);
