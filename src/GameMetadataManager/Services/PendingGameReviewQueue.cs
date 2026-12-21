using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>A provider-neutral candidate retained for explicit second-stage review.</summary>
public sealed record PendingGameReviewCandidate(
    string Id,
    string Name,
    string Developer,
    string Publisher,
    string Players,
    string Rating,
    string Description,
    string ReleaseDate,
    string Genre,
    string Region,
    string Language,
    IReadOnlyList<string> AlternateNames,
    IReadOnlyDictionary<string, string> MediaUrls,
    double MatchScore,
    string MatchedTitle);

/// <summary>
/// A game/provider pair whose first-stage search did not produce one safe exact match.
/// The original GameMetadata instance is retained so the review can be applied to the
/// currently loaded ROM list without losing its relative ROM path or source metadata.
/// </summary>
public sealed record PendingGameReviewItem(
    string ReviewId,
    GameMetadata Game,
    string Provider,
    string SearchTerm,
    string PlatformId,
    DateTimeOffset CreatedAt,
    IReadOnlyList<PendingGameReviewCandidate> Candidates);

/// <summary>
/// Thread-safe, in-memory queue for second-stage matching. Repeated searches for the
/// same ROM and provider replace the older entry instead of creating duplicates.
/// </summary>
public sealed class PendingGameReviewQueue
{
    private readonly object _sync = new();
    private readonly Dictionary<string, PendingGameReviewItem> _items =
        new(StringComparer.OrdinalIgnoreCase);

    public int Count
    {
        get { lock (_sync) return _items.Count; }
    }

    public IReadOnlyList<PendingGameReviewItem> Snapshot()
    {
        lock (_sync)
            return _items.Values
                .OrderBy(item => item.CreatedAt)
                .ToArray();
    }

    public PendingGameReviewItem? Enqueue(
        GameMetadata game,
        string provider,
        string searchTerm,
        string platformId,
        IEnumerable<PendingGameReviewCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(candidates);
        if (string.IsNullOrWhiteSpace(game.Id) ||
            string.IsNullOrWhiteSpace(provider) ||
            string.IsNullOrWhiteSpace(searchTerm))
            return null;

        var validCandidates = candidates
            .Where(candidate => candidate is not null &&
                !string.IsNullOrWhiteSpace(candidate.Id) &&
                !string.IsNullOrWhiteSpace(candidate.Name))
            .GroupBy(candidate => candidate.Id, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToArray();

        var key = BuildKey(game.Id, provider);
        var item = new PendingGameReviewItem(
            Guid.NewGuid().ToString("N"), game, provider.Trim(), searchTerm.Trim(),
            platformId?.Trim() ?? "", DateTimeOffset.UtcNow, validCandidates);

        lock (_sync)
        {
            _items[key] = item;
            return item;
        }
    }

    public bool UpdateCandidates(
        string reviewId, IEnumerable<PendingGameReviewCandidate> candidates,
        string? searchTerm = null)
    {
        if (string.IsNullOrWhiteSpace(reviewId)) return false;
        ArgumentNullException.ThrowIfNull(candidates);
        var validCandidates = candidates
            .Where(candidate => candidate is not null &&
                !string.IsNullOrWhiteSpace(candidate.Id) &&
                !string.IsNullOrWhiteSpace(candidate.Name))
            .GroupBy(candidate => candidate.Id, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToArray();

        lock (_sync)
        {
            var pair = _items.FirstOrDefault(entry =>
                entry.Value.ReviewId.Equals(reviewId, StringComparison.OrdinalIgnoreCase));
            if (pair.Key is null) return false;
            _items[pair.Key] = pair.Value with
            {
                Candidates = validCandidates,
                SearchTerm = string.IsNullOrWhiteSpace(searchTerm)
                    ? pair.Value.SearchTerm : searchTerm.Trim()
            };
            return true;
        }
    }

    public bool TryGet(string reviewId, out PendingGameReviewItem? item)
    {
        lock (_sync)
        {
            item = _items.Values.FirstOrDefault(candidate =>
                candidate.ReviewId.Equals(reviewId, StringComparison.OrdinalIgnoreCase));
            return item is not null;
        }
    }

    public bool Remove(string reviewId)
    {
        if (string.IsNullOrWhiteSpace(reviewId)) return false;
        lock (_sync)
        {
            var key = _items.FirstOrDefault(pair =>
                pair.Value.ReviewId.Equals(reviewId, StringComparison.OrdinalIgnoreCase)).Key;
            return key is not null && _items.Remove(key);
        }
    }

    public bool MoveToEnd(string reviewId)
    {
        if (string.IsNullOrWhiteSpace(reviewId)) return false;
        lock (_sync)
        {
            var pair = _items.FirstOrDefault(entry =>
                entry.Value.ReviewId.Equals(reviewId, StringComparison.OrdinalIgnoreCase));
            if (pair.Key is null) return false;
            _items[pair.Key] = pair.Value with { CreatedAt = DateTimeOffset.UtcNow };
            return true;
        }
    }

    public int Clear()
    {
        lock (_sync)
        {
            var count = _items.Count;
            _items.Clear();
            return count;
        }
    }

    public int RemoveForGame(string gameId)
    {
        if (string.IsNullOrWhiteSpace(gameId)) return 0;
        lock (_sync)
        {
            var keys = _items.Where(pair =>
                    pair.Value.Game.Id.Equals(gameId, StringComparison.OrdinalIgnoreCase))
                .Select(pair => pair.Key)
                .ToArray();
            foreach (var key in keys) _items.Remove(key);
            return keys.Length;
        }
    }

    private static string BuildKey(string gameId, string provider) =>
        gameId.Trim() + "\u001f" + provider.Trim();
}
