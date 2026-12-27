using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>IGDB v4 client authenticated with Twitch application credentials.</summary>
public sealed class IgdbClient : IDisposable
{
    private const string ApiBase = "https://api.igdb.com/v4";
    private const string TokenUrl = "https://id.twitch.tv/oauth2/token";
    private static readonly SemaphoreSlim TokenGate = new(1, 1);
    // Match Skyscraper's four IGDB workers while independently enforcing the
    // official maximum of four request starts per second across all client instances.
    private static readonly SemaphoreSlim RequestConcurrencyGate = new(4, 4);
    private static readonly SemaphoreSlim RequestStartGate = new(1, 1);
    private static readonly SemaphoreSlim PlatformGate = new(1, 1);
    private static long _nextAllowedRequestTimestamp;
    private static IReadOnlyList<IgdbPlatform>? _platformCache;
    private static DateTimeOffset _platformCacheTime;
    private readonly HttpClient _http;
    private readonly bool _ownsHttpClient;
    private readonly string _clientId;
    private readonly string _clientSecret;
    private string _accessToken = "";
    private DateTimeOffset _tokenExpiresAt;

    public IgdbClient(AppSettings settings, HttpClient? httpClient = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.ApiCredentials.TryGetValue("IGDB.ClientId", out var clientId) ||
            string.IsNullOrWhiteSpace(clientId) ||
            !settings.ApiCredentials.TryGetValue("IGDB.ClientSecret", out var clientSecret) ||
            string.IsNullOrWhiteSpace(clientSecret))
            throw new InvalidOperationException(GameMetadataManager.UiText.Get("IgdbClient_Message_001"));

        _clientId = clientId.Trim();
        _clientSecret = clientSecret.Trim();
        _ownsHttpClient = httpClient is null;
        _http = httpClient ?? NetworkHttpClientFactory.Create(settings, TimeSpan.FromMinutes(2));
    }

    public async Task<string> TestConnectionAsync(CancellationToken cancellationToken = default)
    {
        await EnsureTokenAsync(cancellationToken);
        using var response = await SendIgdbQueryAsync("games", "fields id; limit 1;", cancellationToken);
        return GameMetadataManager.UiText.Get("Legacy_0820");
    }

    public async Task<IReadOnlyList<IgdbGame>> SearchGamesAsync(
        string searchName, string? gmmPlatformId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(searchName))
            throw new ArgumentException(GameMetadataManager.UiText.Get("IgdbClient_Message_002"), nameof(searchName));

        var platform = string.IsNullOrWhiteSpace(gmmPlatformId)
            ? null
            : PlatformDefinition.All.FirstOrDefault(item =>
                item.Id.Equals(gmmPlatformId, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(gmmPlatformId) && platform is null)
            throw new InvalidOperationException(GameMetadataManager.UiText.Format("IgdbClient_Message_003", gmmPlatformId));

        var escaped = EscapeApicalypse(searchName);
        var platformId = platform is null ? "" : await ResolvePlatformIdAsync(platform, cancellationToken);
        var where = string.IsNullOrWhiteSpace(platformId)
            ? "version_parent = null"
            : "version_parent = null & platforms = " + platformId;
        var body = "fields id,name,summary,storyline,first_release_date,rating," +
                   "genres.name,platforms.id,platforms.name,release_dates.date,release_dates.platform," +
                   "cover.image_id,screenshots.image_id,artworks.image_id,alternative_names.name," +
                   "involved_companies.company.name,involved_companies.developer,involved_companies.publisher;" +
                   $"search \"{escaped}\"; where {where}; limit 25;";
        using var response = await SendIgdbQueryAsync("games", body, cancellationToken);
        var games = ParseGames(response.RootElement);
        if (platform is null) return games;

        var aliases = ProviderPlatformMappings.GetAliases("IGDB", platform.Id, platform.DisplayName)
            .Select(ProviderPlatformMappings.NormalizeName).ToHashSet(StringComparer.Ordinal);
        return games.Where(game => game.Platforms.Any(name =>
                aliases.Contains(ProviderPlatformMappings.NormalizeName(name))))
            .Select(game =>
            {
                var platformDate = game.PlatformReleaseDates
                    .FirstOrDefault(item => aliases.Contains(ProviderPlatformMappings.NormalizeName(item.Key))).Value;
                return string.IsNullOrWhiteSpace(platformDate)
                    ? game : game with { ReleaseDate = platformDate };
            })
            .ToArray();
    }

    /// <summary>Retrieves a previously selected IGDB game using its stable numeric ID.</summary>
    public async Task<IgdbGame?> GetGameByIdAsync(
        string gameId, CancellationToken cancellationToken = default)
    {
        if (!long.TryParse(gameId, NumberStyles.None, CultureInfo.InvariantCulture, out var numericId) ||
            numericId <= 0)
            throw new ArgumentException("A valid IGDB game ID is required.", nameof(gameId));

        var body = "fields id,name,summary,storyline,first_release_date,rating," +
                   "genres.name,platforms.id,platforms.name,release_dates.date,release_dates.platform," +
                   "cover.image_id,screenshots.image_id,artworks.image_id,alternative_names.name," +
                   "involved_companies.company.name,involved_companies.developer,involved_companies.publisher;" +
                   $"where id = {numericId}; limit 1;";
        using var response = await SendIgdbQueryAsync("games", body, cancellationToken);
        return ParseGames(response.RootElement)
            .FirstOrDefault(game => game.Id == numericId.ToString(CultureInfo.InvariantCulture));
    }

    private async Task<string> ResolvePlatformIdAsync(
        PlatformDefinition platform, CancellationToken cancellationToken)
    {
        var platforms = await GetPlatformsAsync(cancellationToken);
        var exact = platforms.Where(item =>
            ProviderPlatformMappings.NormalizeName(item.Name) == ProviderPlatformMappings.NormalizeName(platform.DisplayName))
            .Select(item => item.Id).Distinct(StringComparer.Ordinal).ToArray();
        if (exact.Length == 1) return exact[0];
        if (exact.Length > 1)
            throw new InvalidOperationException(
                GameMetadataManager.UiText.Format("IgdbClient_Message_004", platform.DisplayName));

        var aliases = ProviderPlatformMappings.GetAliases("IGDB", platform.Id, platform.DisplayName)
            .Select(ProviderPlatformMappings.NormalizeName).ToHashSet(StringComparer.Ordinal);
        var matches = platforms.Where(item => aliases.Contains(ProviderPlatformMappings.NormalizeName(item.Name)))
            .Select(item => item.Id).Distinct(StringComparer.Ordinal).ToArray();
        if (matches.Length == 1) return matches[0];
        if (matches.Length > 1)
            throw new InvalidOperationException(
                GameMetadataManager.UiText.Format("IgdbClient_Message_005", platform.DisplayName));
        throw new InvalidOperationException(
            GameMetadataManager.UiText.Format("IgdbClient_Message_006", platform.DisplayName, platform.Id));
    }

    private async Task<IReadOnlyList<IgdbPlatform>> GetPlatformsAsync(
        CancellationToken cancellationToken)
    {
        if (_platformCache is not null &&
            DateTimeOffset.UtcNow - _platformCacheTime < TimeSpan.FromHours(12))
            return _platformCache;

        await PlatformGate.WaitAsync(cancellationToken);
        try
        {
            if (_platformCache is not null &&
                DateTimeOffset.UtcNow - _platformCacheTime < TimeSpan.FromHours(12))
                return _platformCache;

            using var document = await SendIgdbQueryAsync("platforms",
                "fields id,name; limit 500;", cancellationToken);
            var parsed = Enumerate(document.RootElement)
                .Select(item => new IgdbPlatform(
                    ReadString(item, "id"), ReadString(item, "name")))
                .Where(item => item.Id.Length > 0 && item.Name.Length > 0)
                .ToArray();
            if (parsed.Length == 0)
                throw new InvalidOperationException(GameMetadataManager.UiText.Get("Legacy_0823"));

            _platformCache = parsed;
            _platformCacheTime = DateTimeOffset.UtcNow;
            return parsed;
        }
        finally { PlatformGate.Release(); }
    }

    private async Task EnsureTokenAsync(CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(_accessToken) &&
            DateTimeOffset.UtcNow < _tokenExpiresAt - TimeSpan.FromMinutes(2))
            return;

        await TokenGate.WaitAsync(cancellationToken);
        try
        {
            if (!string.IsNullOrWhiteSpace(_accessToken) &&
                DateTimeOffset.UtcNow < _tokenExpiresAt - TimeSpan.FromMinutes(2))
                return;

            var form = new Dictionary<string, string>
            {
                ["client_id"] = _clientId,
                ["client_secret"] = _clientSecret,
                ["grant_type"] = "client_credentials"
            };
            using var response = await _http.PostAsync(TokenUrl,
                new FormUrlEncodedContent(form), cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException(
                    GameMetadataManager.UiText.Format("IgdbClient_Message_007", (int)response.StatusCode),
                    null, response.StatusCode);

            using var document = JsonDocument.Parse(body);
            _accessToken = ReadString(document.RootElement, "access_token");
            var expiresIn = ReadInt(document.RootElement, "expires_in");
            if (string.IsNullOrWhiteSpace(_accessToken) || expiresIn <= 0)
                throw new InvalidOperationException(GameMetadataManager.UiText.Get("Legacy_0825"));
            _tokenExpiresAt = DateTimeOffset.UtcNow.AddSeconds(expiresIn);
        }
        finally { TokenGate.Release(); }
    }

    private async Task<JsonDocument> SendIgdbQueryAsync(
        string endpoint, string query, CancellationToken cancellationToken)
    {
        await EnsureTokenAsync(cancellationToken);
        await RequestConcurrencyGate.WaitAsync(cancellationToken);
        try
        {
            // Worker concurrency and request frequency are separate controls:
            // allow up to four in-flight requests, but start no faster than 260 ms apart.
            await RequestStartGate.WaitAsync(cancellationToken);
            try
            {
                var remainingTicks = _nextAllowedRequestTimestamp - System.Diagnostics.Stopwatch.GetTimestamp();
                if (remainingTicks > 0)
                {
                    var remaining = TimeSpan.FromSeconds(
                        (double)remainingTicks / System.Diagnostics.Stopwatch.Frequency);
                    await Task.Delay(remaining, cancellationToken);
                }
                _nextAllowedRequestTimestamp = System.Diagnostics.Stopwatch.GetTimestamp() +
                    (long)(TimeSpan.FromMilliseconds(260).TotalSeconds *
                        System.Diagnostics.Stopwatch.Frequency);
            }
            finally
            {
                RequestStartGate.Release();
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, ApiBase + "/" + endpoint);
            request.Headers.TryAddWithoutValidation("Client-ID", _clientId);
            request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + _accessToken);
            request.Content = new StringContent(query, Encoding.UTF8, "text/plain");
            using var response = await _http.SendAsync(request,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                throw new HttpRequestException(
                    GameMetadataManager.UiText.Get("IgdbClient_Message_008"),
                    null, response.StatusCode);
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException(
                    GameMetadataManager.UiText.Format("IgdbClient_Message_009", (int)response.StatusCode, TrimError(body)),
                    null, response.StatusCode);
            return JsonDocument.Parse(body);
        }
        finally { RequestConcurrencyGate.Release(); }
    }

    private static IReadOnlyList<IgdbGame> ParseGames(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Array) return [];
        var results = new List<IgdbGame>();
        foreach (var item in root.EnumerateArray())
        {
            var involved = FindProperty(item, "involved_companies");
            var developers = new List<string>();
            var publishers = new List<string>();
            foreach (var company in Enumerate(involved))
            {
                var name = ReadString(FindProperty(company, "company"), "name");
                if (string.IsNullOrWhiteSpace(name)) continue;
                if (ReadBool(company, "developer")) developers.Add(name);
                if (ReadBool(company, "publisher")) publishers.Add(name);
            }

            var releaseDate = "";
            var unix = ReadLong(item, "first_release_date");
            if (unix > 0)
            {
                try { releaseDate = DateTimeOffset.FromUnixTimeSeconds(unix).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
                catch (ArgumentOutOfRangeException) { }
            }
            var platformNames = Enumerate(FindProperty(item, "platforms"))
                .Select(x => (Id: ReadString(x, "id"), Name: ReadString(x, "name")))
                .Where(x => x.Id.Length > 0 && x.Name.Length > 0).ToArray();
            var platformReleaseDates = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var release in Enumerate(FindProperty(item, "release_dates")))
            {
                var platformId = ReadString(release, "platform");
                var releaseUnix = ReadLong(release, "date");
                var platformName = platformNames.FirstOrDefault(x => x.Id == platformId).Name;
                if (string.IsNullOrWhiteSpace(platformName) || releaseUnix <= 0) continue;
                try
                {
                    platformReleaseDates[platformName] =
                        DateTimeOffset.FromUnixTimeSeconds(releaseUnix).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                }
                catch (ArgumentOutOfRangeException) { }
            }

            var alternateNames = Enumerate(FindProperty(item, "alternative_names"))
                .Select(value => ReadString(value, "name"))
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            var score = ReadDouble(item, "rating");
            var rating = score > 0 && score <= 100
                ? (score / 100d).ToString("0.0", CultureInfo.InvariantCulture) : "";
            var coverId = ReadString(FindProperty(item, "cover"), "image_id");
            var media = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(coverId))
                media["image"] = BuildImageUrl(coverId, "cover_big");
            var screenshots = Enumerate(FindProperty(item, "screenshots"))
                .Select(x => ReadString(x, "image_id")).Where(x => x.Length > 0).ToArray();
            if (screenshots.Length > 0)
                media["screenshot"] = BuildImageUrl(screenshots[0], "screenshot_huge");
            var artworks = Enumerate(FindProperty(item, "artworks"))
                .Select(x => ReadString(x, "image_id")).Where(x => x.Length > 0).ToArray();
            if (artworks.Length > 0)
                media["fanart"] = BuildImageUrl(artworks[0], "1080p");

            var description = FirstNonEmpty(ReadString(item, "summary"), ReadString(item, "storyline"));
            if (!string.IsNullOrWhiteSpace(description))
                description += Environment.NewLine + Environment.NewLine + "Data by IGDB.com";

            results.Add(new IgdbGame(
                ReadString(item, "id"),
                ReadString(item, "name"),
                description,
                "",
                releaseDate,
                JoinNames(FindProperty(item, "genres")),
                string.Join(", ", developers.Distinct(StringComparer.OrdinalIgnoreCase)),
                string.Join(", ", publishers.Distinct(StringComparer.OrdinalIgnoreCase)),
                rating,
                platformNames.Select(x => x.Name).ToArray(),
                platformReleaseDates,
                media,
                alternateNames));
        }
        return results;
    }

    private static string FirstNonEmpty(params string[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? "";

    private static string BuildImageUrl(string imageId, string size) =>
        "https://images.igdb.com/igdb/image/upload/t_" + size + "/" +
        Uri.EscapeDataString(imageId) + ".jpg";

    private static IEnumerable<JsonElement> Enumerate(JsonElement element) =>
        element.ValueKind == JsonValueKind.Array ? element.EnumerateArray().ToArray() : [];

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

    private static int ReadInt(JsonElement element, string name) =>
        int.TryParse(ReadString(element, name), out var value) ? value : 0;
    private static long ReadLong(JsonElement element, string name) =>
        long.TryParse(ReadString(element, name), out var value) ? value : 0;
    private static double ReadDouble(JsonElement element, string name) =>
        double.TryParse(ReadString(element, name), NumberStyles.Float,
            CultureInfo.InvariantCulture, out var value) ? value : 0;
    private static bool ReadBool(JsonElement element, string name) =>
        FindProperty(element, name).ValueKind == JsonValueKind.True;
    private static string JoinNames(JsonElement element) =>
        string.Join(", ", Enumerate(element).Select(x => ReadString(x, "name"))
            .Where(x => x.Length > 0));
    private static string EscapeApicalypse(string value) =>
        value.Replace("\\", "\\\\").Replace("\"", "\\\"")
            .Replace("\r", " ").Replace("\n", " ").Trim();
    private static string TrimError(string value) =>
        value.Length > 500 ? value[..500] : value;

    public void Dispose()
    {
        if (_ownsHttpClient)
            _http.Dispose();
    }
}

public sealed record IgdbPlatform(string Id, string Name);

public sealed record IgdbGame(
    string Id, string Name, string Summary, string Storyline, string ReleaseDate,
    string Genres, string Developers, string Publishers, string Rating,
    IReadOnlyList<string> Platforms,
    IReadOnlyDictionary<string, string> PlatformReleaseDates,
    IReadOnlyDictionary<string, string> MediaUrls,
    IReadOnlyList<string>? AlternateNames = null);
