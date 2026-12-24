using System.Net;
using System.Net.Http.Json;
using GameMetadataManager.Domain;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GameMetadataManager.Services;

public sealed class GeminiTranslationClient : IDisposable
{
    private static readonly GeminiRequestRateLimiter SharedRateLimiter =
        new(TimeSpan.FromSeconds(5));

    private readonly HttpClient _http;
    private readonly bool _ownsHttpClient;
    private readonly GeminiRequestRateLimiter _rateLimiter;

    public GeminiTranslationClient(AppSettings settings, HttpClient? httpClient = null)
        : this(settings, httpClient, SharedRateLimiter)
    {
    }

    internal GeminiTranslationClient(
        AppSettings settings,
        HttpClient? httpClient,
        GeminiRequestRateLimiter rateLimiter)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _ownsHttpClient = httpClient is null;
        _http = httpClient ?? NetworkHttpClientFactory.Create(settings, TimeSpan.FromMinutes(5));
        _rateLimiter = rateLimiter ?? throw new ArgumentNullException(nameof(rateLimiter));
    }

    public async Task<string> TranslateDescriptionAsync(string apiKey, string model, string title,
        string description, string targetLanguage, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException(GameMetadataManager.UiText.Get("Legacy_0813"));

        // Use the model selected by the settings/service layer. Silent model fallback
        // consumes quota from other models and can make the configured RPM limit ineffective.
        var candidateModel = string.IsNullOrWhiteSpace(model)
            ? "gemini-3.5-flash-lite"
            : model.Trim();
        var promptPrefix = GameMetadataManager.UiText.FormatInvariant("Gemini_Prompt_TranslateDescription", targetLanguage);
        var prompt = promptPrefix + GameMetadataManager.UiText.GetInvariant("Gemini_Prompt_SourceLabel") + description;
        int[] retryDelaysSeconds = [5, 10, 20];
        string? lastResponseError = null;
        string? lastAvailabilityError = null;
        var transientRetries = 0;

        while (true)
        {
            token.ThrowIfCancellationRequested();
            await _rateLimiter.WaitAsync(candidateModel, token);

            var url = $"https://generativelanguage.googleapis.com/v1beta/models/{candidateModel}:generateContent?key=" +
                      Uri.EscapeDataString(apiKey);
            var payload = new
            {
                contents = new[] { new { parts = new[] { new { text = prompt } } } },
                generationConfig = new { temperature = 0.1, maxOutputTokens = 8192 }
            };
            using var response = await _http.PostAsJsonAsync(url, payload, token);
            var responseBody = await response.Content.ReadAsStringAsync(token);
            if (response.IsSuccessStatusCode)
            {
                using var json = JsonDocument.Parse(responseBody);
                if (!json.RootElement.TryGetProperty("candidates", out var candidates) ||
                    candidates.ValueKind != JsonValueKind.Array || candidates.GetArrayLength() == 0)
                {
                    lastResponseError = GameMetadataManager.UiText.Format("Gemini_Error_NoCandidate", candidateModel);
                    break;
                }

                var candidate = candidates[0];
                var translated = candidate.GetProperty("content").GetProperty("parts")[0]
                    .GetProperty("text").GetString()?.Trim() ?? "";
                var finishReason = candidate.TryGetProperty("finishReason", out var finish)
                    ? finish.GetString() : null;
                if (string.IsNullOrWhiteSpace(translated) || finishReason == "MAX_TOKENS")
                {
                    lastResponseError = GameMetadataManager.UiText.Format(
                        "Gemini_Error_EmptyOrTruncated", candidateModel, finishReason ?? "unknown");
                    break;
                }

                return NormalizeTranslatedDescription(translated);
            }

            var status = (int)response.StatusCode;
            var transient = status is 429 or 500 or 502 or 503 or 504;
            if (!transient)
                throw new InvalidOperationException(
                    GameMetadataManager.UiText.Format("Gemini_Error_Api", candidateModel, status, responseBody));

            if (transientRetries >= retryDelaysSeconds.Length)
            {
                lastAvailabilityError = GameMetadataManager.UiText.Format("Gemini_Error_Http", candidateModel, status);
                break;
            }

            var delay = GetRetryDelay(response, retryDelaysSeconds[transientRetries]);
            transientRetries++;
            await Task.Delay(delay, token);
        }

        var details = string.Join(" ", new[] { lastResponseError, lastAvailabilityError }
            .Where(value => !string.IsNullOrWhiteSpace(value)));
        throw new InvalidOperationException(GameMetadataManager.UiText.Get("Legacy_0812") +
            (details.Length > 0 ? details : ""));
    }

    private static TimeSpan GetRetryDelay(HttpResponseMessage response, int fallbackSeconds)
    {
        var fallback = TimeSpan.FromSeconds(fallbackSeconds);
        var retryAfter = response.Headers.RetryAfter;
        if (retryAfter?.Delta is { } delta && delta > fallback)
            return delta;
        if (retryAfter?.Date is { } date)
        {
            var untilRetry = date - DateTimeOffset.UtcNow;
            if (untilRetry > fallback)
                return untilRetry;
        }

        return fallback;
    }

    private static string NormalizeTranslatedDescription(string value)
    {
        // Preserve translated text exactly; do not apply CJK/Latin spacing or wrapping rules.
        return value ?? "";
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
            _http.Dispose();
    }
}
