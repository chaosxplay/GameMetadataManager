using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GameMetadataManager.Services;

/// <summary>
/// Baidu General Text Translation API client.
/// Requests stay below the Standard edition's 1,000-character limit and
/// are throttled to its 1 QPS limit.
/// </summary>
public sealed class BaiduTranslationClient : IDisposable
{
    private const string Endpoint = "https://fanyi-api.baidu.com/api/trans/vip/translate";
    private const int MaxChunkCharacters = 900;
    private const int MaxChunkUtf8Bytes = 6000;
    private static readonly TimeSpan MinimumRequestInterval = TimeSpan.FromMilliseconds(1050);
    private readonly HttpClient _http;
    private readonly bool _ownsHttpClient;
    private readonly SemaphoreSlim _requestGate = new(1, 1);
    private long _lastRequestTimestamp;

    public BaiduTranslationClient(AppSettings settings, HttpClient? httpClient = null)
    {
        _ownsHttpClient = httpClient is null;
        _http = httpClient ?? NetworkHttpClientFactory.Create(settings, TimeSpan.FromMinutes(2));
    }

    public async Task<string> TranslateDescriptionAsync(
        string appId, string secret, string description, string targetLanguage,
        CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(secret))
            throw new InvalidOperationException(GameMetadataManager.UiText.Get("Baidu_Error_MissingCredentials"));
        if (string.IsNullOrWhiteSpace(description))
            return string.Empty;

        var targetCode = MapTargetLanguage(targetLanguage);
        var chunks = SplitIntoChunks(description, MaxChunkCharacters, MaxChunkUtf8Bytes);
        var translated = new StringBuilder(description.Length);
        foreach (var chunk in chunks)
        {
            token.ThrowIfCancellationRequested();
            await _requestGate.WaitAsync(token);
            try
            {
                await WaitForRequestSlotAsync(token);
                translated.Append(await TranslateChunkAsync(appId.Trim(), secret, chunk, targetCode, token));
            }
            finally
            {
                _requestGate.Release();
            }
        }

        return translated.ToString();
    }

    private async Task<string> TranslateChunkAsync(
        string appId, string secret, string text, string targetCode, CancellationToken token)
    {
        const int maxAttempts = 3;
        for (var attempt = 0; ; attempt++)
        {
            token.ThrowIfCancellationRequested();
            var salt = RandomNumberGenerator.GetInt32(1, int.MaxValue).ToString(CultureInfo.InvariantCulture);
            var signInput = appId + text + salt + secret;
            var sign = Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(signInput))).ToLowerInvariant();
            using var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["q"] = text,
                ["from"] = "auto",
                ["to"] = targetCode,
                ["appid"] = appId,
                ["salt"] = salt,
                ["sign"] = sign
            });

            HttpResponseMessage response;
            try
            {
                response = await _http.PostAsync(Endpoint, content, token);
            }
            catch (HttpRequestException) when (attempt + 1 < maxAttempts)
            {
                await Task.Delay(TimeSpan.FromSeconds(attempt + 2), token);
                continue;
            }

            using (response)
            {
                var body = await response.Content.ReadAsStringAsync(token);
                if (!response.IsSuccessStatusCode)
                {
                    if (IsTransientStatus(response.StatusCode) && attempt + 1 < maxAttempts)
                    {
                        await Task.Delay(TimeSpan.FromSeconds(attempt + 2), token);
                        continue;
                    }
                    throw new InvalidOperationException(GameMetadataManager.UiText.Format(
                        "Baidu_Error_Http", (int)response.StatusCode, body));
                }

                using var json = JsonDocument.Parse(body);
                var root = json.RootElement;
                if (root.TryGetProperty("error_code", out var errorCode))
                {
                    var code = errorCode.ValueKind == JsonValueKind.String
                        ? errorCode.GetString() ?? "" : errorCode.ToString();
                    var message = root.TryGetProperty("error_msg", out var errorMessage)
                        ? errorMessage.GetString() ?? "" : "";
                    if (ShouldRetryApiError(code) && attempt + 1 < maxAttempts)
                    {
                        await Task.Delay(GetApiRetryDelay(code, attempt), token);
                        continue;
                    }
                    throw new InvalidOperationException(GameMetadataManager.UiText.Format(
                        "Baidu_Error_Api", code, message));
                }

                if (!root.TryGetProperty("trans_result", out var results) ||
                    results.ValueKind != JsonValueKind.Array || results.GetArrayLength() == 0)
                    throw new InvalidOperationException(GameMetadataManager.UiText.Get("Baidu_Error_EmptyResponse"));

                var result = new StringBuilder();
                foreach (var item in results.EnumerateArray())
                {
                    if (item.TryGetProperty("dst", out var destination))
                        result.Append(destination.GetString());
                }
                if (result.Length == 0)
                    throw new InvalidOperationException(GameMetadataManager.UiText.Get("Baidu_Error_EmptyResponse"));
                return result.ToString();
            }
        }
    }

    private static bool ShouldRetryApiError(string code) =>
        code is "52001" or "52002" or "54003" or "54005";

    private static TimeSpan GetApiRetryDelay(string code, int attempt) =>
        code == "54005" ? TimeSpan.FromSeconds(3) : TimeSpan.FromSeconds(attempt + 2);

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
        "uk" => "ukr",
        "sv" => "swe",
        "el" => "el",
        "he" => "heb",
        _ => throw new ArgumentOutOfRangeException(nameof(targetLanguage), targetLanguage,
            GameMetadataManager.UiText.Get("Baidu_Error_UnsupportedLanguage"))
    };

    private static IReadOnlyList<string> SplitIntoChunks(
        string value, int maxCharacters, int maxUtf8Bytes)
    {
        var chunks = new List<string>();
        var remaining = value;
        const string sentenceBreaks = ".!?;:。！？；：，,";
        while (remaining.Length > 0)
        {
            if (new StringInfo(remaining).LengthInTextElements <= maxCharacters &&
                Encoding.UTF8.GetByteCount(remaining) <= maxUtf8Bytes)
            {
                chunks.Add(remaining);
                break;
            }

            var enumerator = StringInfo.GetTextElementEnumerator(remaining);
            var characterCount = 0;
            var utf8ByteCount = 0;
            var maxSafeCut = 0;
            var sentenceSafeCut = 0;
            while (enumerator.MoveNext())
            {
                var element = enumerator.GetTextElement();
                var elementBytes = Encoding.UTF8.GetByteCount(element);
                if (characterCount >= maxCharacters || utf8ByteCount + elementBytes > maxUtf8Bytes)
                    break;

                var elementStart = enumerator.ElementIndex;
                characterCount++;
                utf8ByteCount += elementBytes;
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
    }
}
