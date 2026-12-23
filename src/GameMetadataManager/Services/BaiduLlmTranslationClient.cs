using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace GameMetadataManager.Services;

/// <summary>
/// Baidu Large Language Model Text Translation API client.
/// Uses Baidu Cloud API Key/Secret Key OAuth credentials and the v2 text
/// translation endpoint (up to 6,000 characters per request, 10 QPS).
/// </summary>
public sealed class BaiduLlmTranslationClient : IDisposable
{
    private const string TokenEndpoint = "https://aip.baidubce.com/oauth/2.0/token";
    private const string TranslationEndpoint = "https://aip.baidubce.com/rpc/2.0/mt/texttrans/v2";
    private const int MaxChunkCharacters = 5800;
    private static readonly TimeSpan MinimumRequestInterval = TimeSpan.FromMilliseconds(110);
    private readonly HttpClient _http;
    private readonly bool _ownsHttpClient;
    private readonly SemaphoreSlim _requestGate = new(1, 1);
    private long _lastRequestTimestamp;
    private string? _accessToken;
    private DateTimeOffset _accessTokenExpiresAt;

    public BaiduLlmTranslationClient(AppSettings settings, HttpClient? httpClient = null)
    {
        _ownsHttpClient = httpClient is null;
        _http = httpClient ?? NetworkHttpClientFactory.Create(settings, TimeSpan.FromMinutes(2));
    }

    public async Task<string> TranslateDescriptionAsync(
        string apiKey, string secret, string description, string targetLanguage,
        CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(secret))
            throw new InvalidOperationException(GameMetadataManager.UiText.Get("BaiduLlm_Error_MissingCredentials"));
        if (string.IsNullOrWhiteSpace(description))
            return string.Empty;

        var targetCode = MapTargetLanguage(targetLanguage);
        var translated = new StringBuilder(description.Length);
        foreach (var chunk in SplitIntoChunks(description, MaxChunkCharacters))
        {
            token.ThrowIfCancellationRequested();
            await _requestGate.WaitAsync(token);
            try
            {
                var accessToken = await GetAccessTokenAsync(apiKey.Trim(), secret, token);
                await WaitForRequestSlotAsync(token);
                translated.Append(await TranslateChunkAsync(accessToken, chunk, targetCode, token));
            }
            finally
            {
                _requestGate.Release();
            }
        }

        return translated.ToString();
    }

    private async Task<string> GetAccessTokenAsync(string apiKey, string secret, CancellationToken token)
    {
        if (!string.IsNullOrWhiteSpace(_accessToken) &&
            _accessTokenExpiresAt > DateTimeOffset.UtcNow.AddMinutes(1))
            return _accessToken;

        var url = TokenEndpoint +
            "?grant_type=client_credentials&client_id=" + Uri.EscapeDataString(apiKey) +
            "&client_secret=" + Uri.EscapeDataString(secret);
        using var response = await _http.GetAsync(url, token);
        var body = await response.Content.ReadAsStringAsync(token);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(GameMetadataManager.UiText.Format(
                "BaiduLlm_Error_Http", (int)response.StatusCode, body));

        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        if (root.TryGetProperty("error", out var error))
        {
            var errorDescription = root.TryGetProperty("error_description", out var description)
                ? description.GetString() ?? "" : "";
            throw new InvalidOperationException(GameMetadataManager.UiText.Format(
                "BaiduLlm_Error_Token", error.GetString() ?? error.ToString(), errorDescription));
        }

        if (!root.TryGetProperty("access_token", out var tokenElement) ||
            string.IsNullOrWhiteSpace(tokenElement.GetString()))
            throw new InvalidOperationException(GameMetadataManager.UiText.Get("BaiduLlm_Error_EmptyToken"));

        var expiresIn = root.TryGetProperty("expires_in", out var expiresElement) &&
            expiresElement.TryGetInt64(out var seconds) ? seconds : 0;
        if (expiresIn <= 0)
            throw new InvalidOperationException(GameMetadataManager.UiText.Get("BaiduLlm_Error_EmptyToken"));

        _accessToken = tokenElement.GetString();
        _accessTokenExpiresAt = DateTimeOffset.UtcNow.AddSeconds(expiresIn);
        return _accessToken!;
    }

    private async Task<string> TranslateChunkAsync(
        string accessToken, string text, string targetCode, CancellationToken token)
    {
        const int maxAttempts = 3;
        for (var attempt = 0; ; attempt++)
        {
            token.ThrowIfCancellationRequested();
            using var request = new HttpRequestMessage(HttpMethod.Post,
                TranslationEndpoint + "?access_token=" + Uri.EscapeDataString(accessToken))
            {
                Content = new StringContent(JsonSerializer.Serialize(new
                {
                    from = "auto",
                    to = targetCode,
                    q = text
                }), Encoding.UTF8, "application/json")
            };

            using var response = await _http.SendAsync(request, token);
            var body = await response.Content.ReadAsStringAsync(token);
            if (!response.IsSuccessStatusCode)
            {
                if (IsTransientStatus(response.StatusCode) && attempt + 1 < maxAttempts)
                {
                    await Task.Delay(TimeSpan.FromSeconds(attempt + 2), token);
                    continue;
                }
                throw new InvalidOperationException(GameMetadataManager.UiText.Format(
                    "BaiduLlm_Error_Http", (int)response.StatusCode, body));
            }

            using var json = JsonDocument.Parse(body);
            var root = json.RootElement;
            if (root.TryGetProperty("error_code", out var errorCode))
            {
                var code = errorCode.ValueKind == JsonValueKind.String
                    ? errorCode.GetString() ?? "" : errorCode.ToString();
                var message = root.TryGetProperty("error_msg", out var errorMessage)
                    ? errorMessage.GetString() ?? "" : "";
                if (code is "2" or "4" or "18" or "31101" or "31102" && attempt + 1 < maxAttempts)
                {
                    await Task.Delay(TimeSpan.FromSeconds(attempt + 2), token);
                    continue;
                }
                throw new InvalidOperationException(GameMetadataManager.UiText.Format(
                    "BaiduLlm_Error_Api", code, message));
            }

            if (!root.TryGetProperty("result", out var resultObject) ||
                !resultObject.TryGetProperty("trans_result", out var results) ||
                results.ValueKind != JsonValueKind.Array || results.GetArrayLength() == 0)
                throw new InvalidOperationException(GameMetadataManager.UiText.Get("BaiduLlm_Error_EmptyResponse"));

            var translated = new StringBuilder();
            foreach (var item in results.EnumerateArray())
            {
                if (item.TryGetProperty("dst", out var destination))
                    translated.Append(destination.GetString());
            }
            if (translated.Length == 0)
                throw new InvalidOperationException(GameMetadataManager.UiText.Get("BaiduLlm_Error_EmptyResponse"));
            return translated.ToString();
        }
    }

    private async Task WaitForRequestSlotAsync(CancellationToken token)
    {
        var previous = Interlocked.Read(ref _lastRequestTimestamp);
        if (previous != 0)
        {
            var elapsedTicks = Stopwatch.GetTimestamp() - previous;
            var elapsed = TimeSpan.FromSeconds((double)elapsedTicks / Stopwatch.Frequency);
            var remaining = MinimumRequestInterval - elapsed;
            if (remaining > TimeSpan.Zero)
                await Task.Delay(remaining, token);
        }
        Interlocked.Exchange(ref _lastRequestTimestamp, Stopwatch.GetTimestamp());
    }

    private static bool IsTransientStatus(HttpStatusCode status) =>
        status is HttpStatusCode.TooManyRequests or HttpStatusCode.InternalServerError or
            HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout;

    private static string MapTargetLanguage(string targetLanguage) => targetLanguage switch
    {
        "zh-CN" => "zh",
        "zh-TW" => "cht",
        "en" => "en",
        "ja" => "jp",
        "ko" => "kor",
        "es" => "spa",
        "fr" => "fra",
        "de" => "de",
        "pt" => "pt",
        "ru" => "ru",
        "ar" => "ara",
        "hi" => "hi",
        "th" => "th",
        "vi" => "vie",
        "id" => "id",
        "tr" => "tr",
        "it" => "it",
        "nl" => "nl",
        "pl" => "pl",
        "uk" => "uk",
        "sv" => "swe",
        "el" => "el",
        "he" => "he",
        _ => throw new ArgumentOutOfRangeException(nameof(targetLanguage), targetLanguage,
            GameMetadataManager.UiText.Get("Baidu_Error_UnsupportedLanguage"))
    };

    private static IReadOnlyList<string> SplitIntoChunks(string value, int maxCharacters)
    {
        var chunks = new List<string>();
        var remaining = value;
        const string sentenceBreaks = ".!?;:。！？；：，,";
        while (remaining.Length > 0)
        {
            if (new StringInfo(remaining).LengthInTextElements <= maxCharacters)
            {
                chunks.Add(remaining);
                break;
            }

            var enumerator = StringInfo.GetTextElementEnumerator(remaining);
            var characterCount = 0;
            var maxSafeCut = 0;
            var sentenceSafeCut = 0;
            while (enumerator.MoveNext())
            {
                var element = enumerator.GetTextElement();
                if (characterCount >= maxCharacters)
                    break;

                var elementStart = enumerator.ElementIndex;
                characterCount++;
                maxSafeCut = elementStart + element.Length;
                if (element.Any(char.IsWhiteSpace) || sentenceBreaks.Contains(element[^1]))
                    sentenceSafeCut = maxSafeCut;
            }

            var cut = sentenceSafeCut > 0 ? sentenceSafeCut : maxSafeCut;
            if (cut <= 0)
                throw new InvalidOperationException(GameMetadataManager.UiText.Get("Baidu_Error_Chunking"));
            chunks.Add(remaining[..cut]);
            remaining = remaining[cut..];
        }
        return chunks;
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
            _http.Dispose();
        _requestGate.Dispose();
    }
}
