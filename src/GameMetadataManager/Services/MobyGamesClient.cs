using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>MobyGames API v2 client. Hobbyist API calls are paced at 5 seconds.</summary>
public sealed class MobyGamesClient : IDisposable
{
    private const string ApiBase = "https://api.mobygames.com/v2";
    private static readonly SemaphoreSlim RequestGate = new(1, 1);
    private readonly SemaphoreSlim _platformCatalogGate = new(1, 1);
    private static DateTimeOffset _lastRequestUtc = DateTimeOffset.MinValue;
    private IReadOnlyList<MobyGamesPlatform>? _platformCatalog;
    private DateTimeOffset _platformCatalogTime;
    private readonly HttpClient _http;
    private readonly bool _ownsHttpClient;
    private readonly string _apiKey;

    public MobyGamesClient(AppSettings settings, HttpClient? httpClient = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.ApiCredentials.TryGetValue("MobyGames.ApiKey", out var apiKey) ||
            string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException(GameMetadataManager.UiText.Get("MobyGamesClient_Message_001"));
        _apiKey = apiKey.Trim();
        _ownsHttpClient = httpClient is null;
        _http = httpClient ?? NetworkHttpClientFactory.Create(settings, TimeSpan.FromMinutes(3));
    }

    public async Task<string> TestConnectionAsync(CancellationToken cancellationToken = default)
    {
        using var document = await GetJsonAsync("games",
            new Dictionary<string, string>
            {
                ["title"] = "Pac-Man",
                ["fuzzy"] = "true",
                ["include"] = "platforms,release_date",
                ["limit"] = "1"
            }, cancellationToken);
        var games = FindProperty(document.RootElement, "games");
        return games.ValueKind == JsonValueKind.Array
            ? GameMetadataManager.UiText.Get("Legacy_0834")
            : GameMetadataManager.UiText.Get("Legacy_0835");
    }

    public async Task<IReadOnlyList<MobyGamesGame>> SearchGamesAsync(
        string searchName, string? gmmPlatformId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(searchName))
            throw new ArgumentException(GameMetadataManager.UiText.Get("MobyGamesClient_Message_002"), nameof(searchName));

        var platform = string.IsNullOrWhiteSpace(gmmPlatformId)
            ? null
            : PlatformDefinition.All.FirstOrDefault(item =>
                item.Id.Equals(gmmPlatformId, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(gmmPlatformId) && platform is null)
            throw new InvalidOperationException(GameMetadataManager.UiText.Format("MobyGamesClient_Message_003", gmmPlatformId));

        var query = new Dictionary<string, string>
        {
            ["title"] = searchName.Trim(),
            ["fuzzy"] = "true",
            ["include"] = "platforms,release_date",
            ["limit"] = "100"
        };
        if (platform is not null)
            query["platform"] = await ResolveMobyGamesPlatformIdAsync(platform, cancellationToken);

        using var document = await GetJsonAsync("games", query, cancellationToken);
        var games = Enumerate(FindProperty(document.RootElement, "games"))
            .Select(ParseSearchGame).Where(game => !string.IsNullOrWhiteSpace(game.Id))
            .ToArray();

        if (platform is null) return games;
        var aliases = ProviderPlatformMappings.GetAliases("MobyGames", platform.Id, platform.DisplayName)
            .Select(ProviderPlatformMappings.NormalizeName).ToHashSet(StringComparer.Ordinal);
        return games.Select(game => game with
            {
                Platforms = game.Platforms.Where(p =>
                    aliases.Contains(ProviderPlatformMappings.NormalizeName(p.Name))).ToArray()
            })
            .Where(game => game.Platforms.Count > 0)
            .ToArray();
    }

    private async Task<string> ResolveMobyGamesPlatformIdAsync(
        PlatformDefinition platform, CancellationToken cancellationToken)
    {
        var catalog = await GetPlatformsAsync(cancellationToken);
        var aliases = ProviderPlatformMappings.GetAliases(
                "MobyGames", platform.Id, platform.DisplayName)
            .Select(ProviderPlatformMappings.NormalizeName)
            .Where(value => value.Length > 0)
            .ToHashSet(StringComparer.Ordinal);

        var matches = catalog
            .Where(item => aliases.Contains(ProviderPlatformMappings.NormalizeName(item.Name)))
            .GroupBy(item => item.Id, StringComparer.Ordinal)
            .Select(group => group.First())
            .ToArray();

        if (matches.Length == 1)
            return matches[0].Id;

        // Static mappings are source-specific IDs maintained from the
        // provider mapping catalogue. Use them only when the live MobyGames
        // catalogue confirms that the ID still exists; never pass a GMM ID or
        // silently omit the server-side platform filter.
        if (ProviderPlatformMappings.TryGetMobyGamesId(platform.Id, out var knownId) &&
            catalog.Any(item => item.Id.Equals(knownId, StringComparison.Ordinal)))
            return knownId;

        if (matches.Length > 1)
            throw new InvalidOperationException(
                GameMetadataManager.UiText.Format("MobyGamesClient_Message_005", platform.DisplayName));

        throw new NotSupportedException(
            GameMetadataManager.UiText.Format("MobyGamesClient_Message_006", platform.DisplayName, platform.Id));
    }

    private async Task<IReadOnlyList<MobyGamesPlatform>> GetPlatformsAsync(
        CancellationToken cancellationToken)
    {
        if (_platformCatalog is not null &&
            DateTimeOffset.UtcNow - _platformCatalogTime < TimeSpan.FromHours(24))
            return _platformCatalog;

        await _platformCatalogGate.WaitAsync(cancellationToken);
        try
        {
            if (_platformCatalog is not null &&
                DateTimeOffset.UtcNow - _platformCatalogTime < TimeSpan.FromHours(24))
                return _platformCatalog;

            using var document = await GetJsonAsync(
                "platforms", new Dictionary<string, string>(), cancellationToken);
            var platforms = Enumerate(FindProperty(document.RootElement, "platforms"))
                .Select(item => new MobyGamesPlatform(
                    ReadString(item, "platform_id"),
                    FirstNonEmpty(ReadString(item, "platform_name"), ReadString(item, "name")),
                    ""))
                .Where(item => !string.IsNullOrWhiteSpace(item.Id) &&
                               !string.IsNullOrWhiteSpace(item.Name))
                .GroupBy(item => item.Id, StringComparer.Ordinal)
                .Select(group => group.First())
                .ToArray();

            if (platforms.Length == 0)
                throw new InvalidOperationException(
                    GameMetadataManager.UiText.Get("MobyGamesClient_Message_007"));

            _platformCatalog = platforms;
            _platformCatalogTime = DateTimeOffset.UtcNow;
            return platforms;
        }
        finally
        {
            _platformCatalogGate.Release();
        }
    }

    /// <summary>
    /// Retrieves a confirmed candidate by its MobyGames ID while resolving the
    /// source-specific platform needed to select platform-specific artwork.
    /// </summary>
    public async Task<MobyGamesGame?> GetGameByIdAsync(
        string gameId, string gmmPlatformId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameId);
        var platform = PlatformDefinition.All.FirstOrDefault(item =>
            item.Id.Equals(gmmPlatformId, StringComparison.OrdinalIgnoreCase));
        if (platform is null)
            throw new InvalidOperationException(
                GameMetadataManager.UiText.Format("MobyGamesClient_Message_003", gmmPlatformId));

        var platformId = await ResolveMobyGamesPlatformIdAsync(platform, cancellationToken);
        var catalog = await GetPlatformsAsync(cancellationToken);
        var platformName = catalog.FirstOrDefault(item =>
            item.Id.Equals(platformId, StringComparison.Ordinal))?.Name ?? platform.DisplayName;
        return await GetGameAsync(gameId.Trim(), platformId, platformName, cancellationToken);
    }

    public async Task<MobyGamesGame?> GetGameAsync(
        string gameId, string platformId, string platformName,
        CancellationToken cancellationToken = default)
    {
        var query = new Dictionary<string, string>
        {
            ["id"] = gameId,
            ["include"] = "covers,description,developers,genres,publishers,release_date,screenshots,title"
        };
        using var document = await GetJsonAsync("games", query, cancellationToken);
        var game = Enumerate(FindProperty(document.RootElement, "games"))
            .Select(item => ParseDetailGame(item, platformName))
            .FirstOrDefault(item => item.Id == gameId);
        if (game is null) return null;

        var platform = game.Platforms.FirstOrDefault(item =>
            item.Id.Equals(platformId, StringComparison.Ordinal));
        if (platform is not null && !string.IsNullOrWhiteSpace(platform.ReleaseDate))
            game = game with { ReleaseDate = platform.ReleaseDate };

        var media = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var covers = Enumerate(FindProperty(document.RootElement, "covers"));
        foreach (var cover in covers)
        {
            if (!HasPlatform(cover, platformId)) continue;
            foreach (var image in Enumerate(FindProperty(cover, "images")))
            {
                var typeId = ReadString(FindProperty(image, "type"), "id");
                if (typeId == "1")
                {
                    var url = ReadString(image, "image_url");
                    if (!string.IsNullOrWhiteSpace(url))
                    {
                        media["image"] = ForceHttps(url);
                        break;
                    }
                }
            }
            if (media.ContainsKey("image")) break;
        }

        foreach (var screenshotGroup in Enumerate(FindProperty(document.RootElement, "screenshots")))
        {
            if (!ReadString(screenshotGroup, "platform_id").Equals(platformId, StringComparison.Ordinal))
                continue;
            var screenshot = Enumerate(FindProperty(screenshotGroup, "images"))
                .Select(item => ReadString(item, "image_url"))
                .FirstOrDefault(url => !string.IsNullOrWhiteSpace(url));
            if (!string.IsNullOrWhiteSpace(screenshot))
                media["screenshot"] = ForceHttps(screenshot);
            break;
        }

        return game with { MediaUrls = media };
    }

    private async Task<JsonDocument> GetJsonAsync(
        string endpoint, Dictionary<string, string> query, CancellationToken cancellationToken)
    {
        await RequestGate.WaitAsync(cancellationToken);
        try
        {
            var wait = _lastRequestUtc.AddSeconds(5) - DateTimeOffset.UtcNow;
            if (wait > TimeSpan.Zero)
                await Task.Delay(wait, cancellationToken);

            query["api_key"] = _apiKey;
            var queryString = string.Join("&", query.Select(pair =>
                Uri.EscapeDataString(pair.Key) + "=" + Uri.EscapeDataString(pair.Value)));
            using var response = await _http.GetAsync(
                new Uri(ApiBase + "/" + endpoint + "?" + queryString),
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            _lastRequestUtc = DateTimeOffset.UtcNow;
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                throw new HttpRequestException(
                    GameMetadataManager.UiText.Get("Legacy_0836"),
                    null, response.StatusCode);
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException(
                    GameMetadataManager.UiText.Format("MobyGamesClient_Message_004", (int)response.StatusCode, TrimError(body)),
                    null, response.StatusCode);
            if (string.IsNullOrWhiteSpace(body))
                throw new InvalidOperationException(GameMetadataManager.UiText.Get("Legacy_0838"));
            return JsonDocument.Parse(body);
        }
        finally { RequestGate.Release(); }
    }

    private static MobyGamesGame ParseSearchGame(JsonElement item)
    {
        var platforms = Enumerate(FindProperty(item, "platforms"))
            .Select(platform => new MobyGamesPlatform(
                ReadString(platform, "platform_id"),
                FirstNonEmpty(ReadString(platform, "name"), ReadString(platform, "platform_name")),
                ReadString(platform, "release_date")))
            .ToArray();
        return new MobyGamesGame(
            ReadString(item, "game_id"), ReadString(item, "title"),
            "", "", "", "", "", "", "", platforms,
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
    }

    private static MobyGamesGame ParseDetailGame(JsonElement item, string platformName)
    {
        var developers = Enumerate(FindProperty(item, "developers"))
            .Select(value => ReadString(value, "name"))
            .Where(value => value.Length > 0);
        var publishers = Enumerate(FindProperty(item, "publishers"))
            .Where(value => Enumerate(FindProperty(value, "platforms")).Any(platform =>
                (platform.ValueKind == JsonValueKind.String ? platform.GetString() : platform.ToString())
                    ?.Equals(platformName, StringComparison.OrdinalIgnoreCase) == true))
            .Select(value => ReadString(value, "name"))
            .Where(value => value.Length > 0);
        var genres = Enumerate(FindProperty(item, "genres"))
            .Where(value => ReadString(value, "category_id") is "1" or "4")
            .Select(value => ReadString(value, "name"))
            .Where(value => value.Length > 0);
        var platforms = Enumerate(FindProperty(item, "platforms"))
            .Select(platform => new MobyGamesPlatform(
                ReadString(platform, "platform_id"),
                FirstNonEmpty(ReadString(platform, "name"), ReadString(platform, "platform_name")),
                ReadString(platform, "release_date")))
            .ToArray();

        var description = StripHtml(ReadString(item, "description")).Trim();
        if (!string.IsNullOrWhiteSpace(description))
            description += Environment.NewLine + Environment.NewLine + "Data by MobyGames.com";

        // MobyGames API v2 does not expose a supported user-rating field.
        var rating = "";

        return new MobyGamesGame(
            ReadString(item, "game_id"), ReadString(item, "title"),
            description, string.Join(", ", developers.Distinct(StringComparer.OrdinalIgnoreCase)),
            string.Join(", ", publishers.Distinct(StringComparer.OrdinalIgnoreCase)),
            string.Join(", ", genres.Distinct(StringComparer.OrdinalIgnoreCase)),
            ReadString(item, "release_date"), rating, "", platforms,
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
    }

    private static bool HasPlatform(JsonElement cover, string platformId) =>
        Enumerate(FindProperty(cover, "platforms")).Any(platform =>
            ReadString(platform, "id").Equals(platformId, StringComparison.Ordinal));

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

    private static double ReadDouble(JsonElement element, string name) =>
        double.TryParse(ReadString(element, name), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var value) ? value : 0;

    private static string StripHtml(string value) =>
        Regex.Replace(value, "<[^>]+>", " ").Replace("&nbsp;", " ", StringComparison.OrdinalIgnoreCase)
            .Replace("&amp;", "&", StringComparison.OrdinalIgnoreCase)
            .Replace("&quot;", "\"", StringComparison.OrdinalIgnoreCase)
            .Replace("&#39;", "'", StringComparison.OrdinalIgnoreCase);

    private static string ForceHttps(string url) =>
        url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            ? "https://" + url[7..] : url;

    private static string FirstNonEmpty(params string[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? "";

    private static string TrimError(string value) => value.Length > 500 ? value[..500] : value;

    public void Dispose()
    {
        if (_ownsHttpClient)
            _http.Dispose();
    }
}

public sealed record MobyGamesPlatform(string Id, string Name, string ReleaseDate);

public sealed record MobyGamesGame(
    string Id, string Title, string Description, string Developer, string Publisher,
    string Genre, string ReleaseDate, string Rating, string Players,
    IReadOnlyList<MobyGamesPlatform> Platforms,
    IReadOnlyDictionary<string, string> MediaUrls);
