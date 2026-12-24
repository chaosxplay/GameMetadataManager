using System.Collections.Concurrent;
using System.Diagnostics;

namespace GameMetadataManager.Services;

/// <summary>
/// Serializes request start times per Gemini model so all clients in this process
/// share the model's RPM budget. Every attempt, including retries, must pass through it.
/// </summary>
internal sealed class GeminiRequestRateLimiter(TimeSpan minimumInterval)
{
    private readonly ConcurrentDictionary<string, RequestState> _states =
        new(StringComparer.OrdinalIgnoreCase);

    public async Task WaitAsync(string quotaKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(quotaKey))
            throw new ArgumentException("A quota key is required.", nameof(quotaKey));
        if (minimumInterval < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(minimumInterval));

        var state = _states.GetOrAdd(quotaKey, static _ => new RequestState());
        await state.Gate.WaitAsync(cancellationToken);
        try
        {
            if (state.LastRequestTimestamp != 0)
            {
                var elapsed = Stopwatch.GetElapsedTime(state.LastRequestTimestamp);
                var remaining = minimumInterval - elapsed;
                if (remaining > TimeSpan.Zero)
                    await Task.Delay(remaining, cancellationToken);
            }

            state.LastRequestTimestamp = Stopwatch.GetTimestamp();
        }
        finally
        {
            state.Gate.Release();
        }
    }

    private sealed class RequestState
    {
        public SemaphoreSlim Gate { get; } = new(1, 1);
        public long LastRequestTimestamp { get; set; }
    }
}
