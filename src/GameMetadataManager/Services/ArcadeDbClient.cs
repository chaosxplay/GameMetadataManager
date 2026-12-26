using System.Net;
using System.Text.Json;

namespace GameMetadataManager.Services;

/// <summary>
/// Client for Arcade Italia's Arcade Database (the ArcadeDB scraper used by
/// Skyscraper). This is unrelated to the ArcadeDB graph database product.
/// Arcade lookups use MAME ROM-set names and are serialized per process.
/// </summary>
public sealed class ArcadeDbClient : IDisposable
{
    private const string ApiBase = "https://adb.arcadeitalia.net";
    private static readonly SemaphoreSlim RequestGate = new(1, 1);
    private static DateTimeOffset _lastRequestUtc = DateTimeOffset.MinValue;
    private readonly HttpClient _http;

    public ArcadeDbClient(AppSettings settings)
        : this(CreateHttpClient(settings))
    {
    }

    internal ArcadeDbClient(HttpClient http)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("GameMetadataManager/0.3");
    }

    private static HttpClient CreateHttpClient(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return NetworkHttpClientFactory.Create(settings, TimeSpan.FromMinutes(2));
    }

    public async Task<ArcadeDbGame?> LookupRomSetAsync(
        string platformId, string romFileName, bool includeExtendedMedia = false,
        CancellationToken cancellationToken = default)
    {
        if (!platformId.Equals("arcade", StringComparison.OrdinalIgnoreCase))
            throw new NotSupportedException(
                GameMetadataManager.UiText.Get("ArcadeDbClient_Message_001"));

        var romSet = Path.GetFileNameWithoutExtension(romFileName ?? "").Trim();
        if (string.IsNullOrWhiteSpace(romSet) ||
            romSet.Any(ch => !(char.IsAsciiLetterOrDigit(ch) || ch is '_' or '-')))
            throw new ArgumentException(GameMetadataManager.UiText.Get("Legacy_0757"), nameof(romFileName));

        using var main = await GetResultAsync("query_mame", romSet, cancellationToken);
        if (main is null || main.RootElement.ValueKind == JsonValueKind.Null) return null;

        using var media = includeExtendedMedia
            ? await GetResultAsync("query_mame_media", romSet, cancellationToken)
            : null;
        var merged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        CopyUrl(main.RootElement, merged, "cover", "url_image_flyer", "url_image_title");
        CopyUrl(main.RootElement, merged, "screenshot", "url_image_ingame");
        CopyUrl(main.RootElement, merged, "marquee", "url_image_marquee");
        CopyUrl(main.RootElement, merged, "fanart", "url_image_cabinet");
        CopyUrl(main.RootElement, merged, "video", "url_video_shortplay_hd", "url_video_shortplay");
        if (media is not null)
        {
            // ArcadeDB exposes the current decal URL through query_mame_media.
            // Do not synthesize the legacy /decals/{romset}.png path: that
            // endpoint can return HTTP 403 even when other media are accessible.
            CopyUrl(media.RootElement, merged, "decal", "url_image_decal");
            CopyUrl(media.RootElement, merged, "manual", "url_manual");
            if (!merged.ContainsKey("screenshot"))
                CopyUrl(media.RootElement, merged, "screenshot",
                    "url_image_artwork_preview", "url_image_title");
            CopyUrl(media.RootElement, merged, "fanart", "url_image_artwork_preview");
            if (!merged.ContainsKey("video"))
                CopyUrl(media.RootElement, merged, "video", "url_video_shortplay_hd", "url_video_shortplay");
        }

        var root = main.RootElement;
        var rating = ReadString(root, "rate");
        var normalizedRating = double.TryParse(rating, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var score) && score is > 0 and <= 100
                ? (score / 100d).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                : "";

        return new ArcadeDbGame(
            ReadString(root, "game_name"),
            FirstNonEmpty(ReadString(root, "short_title"), ReadString(root, "title")),
            ReadString(root, "history"),
            ReadString(root, "manufacturer"),
            ReadString(root, "year"),
            ReadString(root, "genre"),
            FirstNonEmpty(ReadString(root, "nplayers"), ReadString(root, "players")),
            normalizedRating,
            FirstNonEmpty(ReadString(root, "history_copyright_short"), ReadString(root, "history_copyright_long")),
            merged);
    }

    private async Task<JsonDocument?> GetResultAsync(
        string action, string romSet, CancellationToken cancellationToken)
    {
        var cachePath = GetCachePath(action, romSet);
        var cached = await TryReadCacheAsync(cachePath, cancellationToken);
        if (cached is not null) return cached;

        await RequestGate.WaitAsync(cancellationToken);
        try
        {
            // Recheck after acquiring the shared gate in case another game/task
            // populated this cache entry while this request was waiting.
            cached = await TryReadCacheAsync(cachePath, cancellationToken);
            if (cached is not null) return cached;

            await WaitForRequestSlotAsync(cancellationToken);
            var query = "ajax=" + Uri.EscapeDataString(action) +
                        "&lang=en&game_name=" + Uri.EscapeDataString(romSet);
            var uri = new Uri(ApiBase + "/service_scraper.php?" + query);
            using var response = await _http.GetAsync(uri,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            _lastRequestUtc = DateTimeOffset.UtcNow;

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                throw new HttpRequestException(
                    GameMetadataManager.UiText.Get("ArcadeDbClient_Message_002"),
                    null, response.StatusCode);
            if (response.StatusCode == HttpStatusCode.ServiceUnavailable)
                throw new HttpRequestException(
                    GameMetadataManager.UiText.Get("ArcadeDbClient_Message_003"), null, response.StatusCode);
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException(
                    GameMetadataManager.UiText.Format("ArcadeDbClient_Message_004", (int)response.StatusCode),
                    null, response.StatusCode);

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(body))
            {
                await WriteCacheAsync(cachePath, "null", cancellationToken);
                return null;
            }

            using var document = JsonDocument.Parse(body);
            var result = FindProperty(document.RootElement, "result");
            var resultJson = result.ValueKind == JsonValueKind.Array && result.GetArrayLength() > 0
                ? result[0].GetRawText()
                : "null";

            // Cache successful matches and definitive no-match responses alike.
            // This prevents repeatedly querying invalid/unknown MAME set names.
            await WriteCacheAsync(cachePath, resultJson, cancellationToken);
            return resultJson == "null" ? null : JsonDocument.Parse(resultJson);
        }
        finally { RequestGate.Release(); }
    }

    private static string GetCachePath(string action, string romSet)
    {
        var safeRomSet = new string(romSet.Select(ch =>
            char.IsAsciiLetterOrDigit(ch) || ch is '_' or '-' ? ch : '_').ToArray());
        return Path.Combine(AppPaths.ConfDirectory, "Cache", "ArcadeDB",
            action + "-" + safeRomSet + ".json");
    }

    private static async Task<JsonDocument?> TryReadCacheAsync(
        string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path)) return null;
        try
        {
            if (DateTime.UtcNow - File.GetLastWriteTimeUtc(path) > TimeSpan.FromDays(30))
            {
                File.Delete(path);
                return null;
            }
            var json = await File.ReadAllTextAsync(path, cancellationToken);
            if (json.Trim().Equals("null", StringComparison.OrdinalIgnoreCase))
                return JsonDocument.Parse("null");
            return JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            try { File.Delete(path); } catch { /* A corrupt cache must not block a fresh lookup. */ }
            return null;
        }
        catch (IOException) { return null; }
    }

    private static async Task WriteCacheAsync(
        string path, string json, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporaryPath = path + ".tmp";
        await File.WriteAllTextAsync(temporaryPath, json, cancellationToken);
        File.Move(temporaryPath, path, overwrite: true);
    }

    private static async Task WaitForRequestSlotAsync(CancellationToken cancellationToken)
    {
        var wait = _lastRequestUtc.AddSeconds(1) - DateTimeOffset.UtcNow;
        if (wait > TimeSpan.Zero)
            await Task.Delay(wait, cancellationToken);
    }

    public async Task<string?> DownloadMediaAsync(
        string url, string destinationDirectory, string fileBaseName, string mediaKey,
        CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https"))
            return null;

        await RequestGate.WaitAsync(cancellationToken);
        try
        {
            await WaitForRequestSlotAsync(cancellationToken);
            using var response = await _http.GetAsync(uri,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            _lastRequestUtc = DateTimeOffset.UtcNow;
            if (!response.IsSuccessStatusCode) return null;

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            if (bytes.Length == 0) return null;

            var extension = Path.GetExtension(uri.AbsolutePath);
            if (string.IsNullOrWhiteSpace(extension))
                extension = response.Content.Headers.ContentType?.MediaType switch
                {
                    "image/jpeg" => ".jpg",
                    "image/png" => ".png",
                    "video/mp4" => ".mp4",
                    "application/pdf" => ".pdf",
                    _ => ".bin"
                };

            Directory.CreateDirectory(destinationDirectory);
            var safeName = Sanitize(fileBaseName);
            var safeKey = Sanitize(mediaKey);
            var path = Path.Combine(destinationDirectory, safeName + "-" + safeKey + extension);
            await File.WriteAllBytesAsync(path, bytes, cancellationToken);
            return path;
        }
        finally { RequestGate.Release(); }
    }

    private static void CopyUrl(JsonElement source, IDictionary<string, string> target,
        string destinationKey, params string[] sourceKeys)
    {
        foreach (var key in sourceKeys)
        {
            var value = ReadString(source, key);
            if (!string.IsNullOrWhiteSpace(value))
            {
                target[destinationKey] = value;
                return;
            }
        }
    }

    private static JsonElement FindProperty(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object) return default;
        foreach (var property in element.EnumerateObject())
            if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                return property.Value;
        return default;
    }

    private static string ReadString(JsonElement element, string name)
    {
        var value = FindProperty(element, name);
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? "",
            JsonValueKind.Number => value.ToString(),
            _ => ""
        };
    }

    private static string FirstNonEmpty(params string[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? "";

    private static string Sanitize(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var safe = new string(value.Select(ch =>
            invalid.Contains(ch) || ch is '/' or '\\' ? '_' : ch).ToArray()).Trim();
        return string.IsNullOrWhiteSpace(safe) ? "game" : safe;
    }

    public void Dispose() => _http.Dispose();
}

public sealed record ArcadeDbGame(
    string RomSet, string Title, string Description, string Manufacturer,
    string ReleaseYear, string Genre, string Players, string Rating,
    string CopyrightNotice, IReadOnlyDictionary<string, string> MediaUrls);
