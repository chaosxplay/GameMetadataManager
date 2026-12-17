using System.Net;
using System.Text.Json;
using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// TheGamesDB v1.1 API client. Platform IDs are resolved from TheGamesDB's
/// own catalogue and are never assumed to match ES-DE or ScreenScraper IDs.
/// </summary>
public sealed class TheGamesDbClient : IDisposable
{
    private const string ApiBase = "https://api.thegamesdb.net";
    private readonly HttpClient _http;
    private readonly string _apiKey;
    private static readonly SemaphoreSlim CatalogueGate = new(1, 1);
    private static readonly SemaphoreSlim RequestGate = new(1, 1);
    private static DateTimeOffset _lastRequestUtc = DateTimeOffset.MinValue;
    private static readonly Dictionary<string, Dictionary<string, string>> LookupCache = new(StringComparer.OrdinalIgnoreCase);
    private static IReadOnlyList<TheGamesDbPlatform>? _platformCache;
    private static DateTimeOffset _platformCacheTime;

    private const string GameFields =
        "players,developers,publishers,genres,overview,release_date,last_updated,rating,platform,coop,youtube,alternates";

    // Exact TheGamesDB platform IDs maintained from the Skyscraper platform
    // mapping catalogue. Some systems intentionally map to multiple TGDB IDs.
    public TheGamesDbClient(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.ApiCredentials.TryGetValue("TheGamesDB.ApiKey", out var apiKey) ||
            string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException(GameMetadataManager.UiText.Get("ExternalScrape_TheGamesDB_ApiKeyRequired"));
        _apiKey = apiKey.Trim();
        _http = NetworkHttpClientFactory.Create(settings, TimeSpan.FromMinutes(2));
    }

    public async Task<string> TestApiKeyAsync(CancellationToken cancellationToken = default)
    {
        using var document = await GetDocumentAsync("v1/API/Limit",
            new Dictionary<string, string> { ["apikey"] = _apiKey }, cancellationToken);
        var root = document.RootElement;
        var status = ReadString(root, "status");
        if (!string.IsNullOrWhiteSpace(status) &&
            !status.Equals("Success", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(GameMetadataManager.UiText.Format("TheGamesDB_ApiKeyValidationFailed", status));
        var remaining = ReadInt(root, "remaining_monthly_allowance");
        var extra = ReadInt(root, "extra_allowance");
        return remaining > 0 || extra > 0
            ? GameMetadataManager.UiText.Format("TheGamesDbClient_Message_001", Math.Max(remaining, extra))
            : GameMetadataManager.UiText.Get("TheGamesDbClient_Message_002");
    }

    public async Task<string> ResolvePlatformIdAsync(
        string gmmPlatformId, CancellationToken cancellationToken = default)
    {
        var platform = PlatformDefinition.All.FirstOrDefault(item =>
            item.Id.Equals(gmmPlatformId, StringComparison.OrdinalIgnoreCase));
        if (platform is null)
            throw new InvalidOperationException(GameMetadataManager.UiText.Format("TheGamesDbClient_Message_003", gmmPlatformId));

        var catalogue = await GetPlatformsAsync(cancellationToken);
        var catalogueIds = catalogue.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);

        // Prefer Skyscraper's exact source-specific IDs over display-name matching.
        // This avoids false negatives when TGDB's official name differs from GMM's.
        var mappedIds = ProviderPlatformMappings.GetTheGamesDbIds(platform.Id);
        if (mappedIds.Length > 0)
        {
            var availableIds = mappedIds.Where(catalogueIds.Contains).Distinct().ToArray();
            if (availableIds.Length > 0)
                return string.Join(",", availableIds);
        }

        var exactMatches = catalogue.Where(item =>
                ProviderPlatformMappings.NormalizeName(item.Name) == ProviderPlatformMappings.NormalizeName(platform.DisplayName))
            .GroupBy(item => item.Id, StringComparer.Ordinal)
            .Select(group => group.First()).ToArray();
        if (exactMatches.Length == 1) return exactMatches[0].Id;
        if (exactMatches.Length > 1)
            throw new InvalidOperationException(
                GameMetadataManager.UiText.Format("TheGamesDbClient_Message_004", platform.DisplayName));

        var aliases = ProviderPlatformMappings.GetAliases("TheGamesDB", platform.Id, platform.DisplayName)
            .Select(ProviderPlatformMappings.NormalizeName).Where(value => value.Length > 0)
            .ToHashSet(StringComparer.Ordinal);
        var matches = catalogue.Where(item => aliases.Contains(ProviderPlatformMappings.NormalizeName(item.Name)))
            .GroupBy(item => item.Id, StringComparer.Ordinal)
            .Select(group => group.First()).ToArray();

        if (matches.Length == 1) return matches[0].Id;
        if (matches.Length > 1)
            throw new InvalidOperationException(
                GameMetadataManager.UiText.Format("TheGamesDbClient_Message_005", platform.DisplayName));

        throw new InvalidOperationException(
            GameMetadataManager.UiText.Format("TheGamesDbClient_Message_006", platform.DisplayName, platform.Id) +
            GameMetadataManager.UiText.Format("TheGamesDbClient_Message_007", catalogue.Count));
    }

    public async Task<IReadOnlyList<TheGamesDbGame>> SearchGamesAsync(
        string searchName, string gmmPlatformId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(searchName))
            throw new ArgumentException(GameMetadataManager.UiText.Get("TheGamesDbClient_Message_008"), nameof(searchName));

        var platformId = await ResolvePlatformIdAsync(gmmPlatformId, cancellationToken);
        var query = new Dictionary<string, string>
        {
            ["apikey"] = _apiKey,
            ["name"] = searchName.Trim(),
            ["fields"] = GameFields,
            ["include"] = "platform",
            ["filter[platform]"] = platformId,
            // TGDB's natural mode performs full-text matching and is more
            // tolerant of ROM-name ordering/wording than its default mode.
            // Candidate ranking remains local, so broader API results do not
            // lower the automatic-match confidence threshold.
            ["mode"] = "natural",
            ["page"] = "0"
        };

        using var document = await GetDocumentAsync("v1.1/Games/ByGameName", query, cancellationToken);
        var data = FindProperty(document.RootElement, "data");
        var games = FindProperty(data, "games");
        var results = EnumerateCollection(games)
            .Select(ParseGame)
            .Where(game => !string.IsNullOrWhiteSpace(game.Id))
            .ToList();

        var versionedResults = new List<TheGamesDbGame>(results.Count);
        foreach (var game in results)
        {
            cancellationToken.ThrowIfCancellationRequested();
            versionedResults.Add(await ResolveGameVersionInfoAsync(game, cancellationToken));
        }

        var requestedPlatformIds = platformId.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.Ordinal);
        return versionedResults
            .OrderByDescending(game => requestedPlatformIds.Contains(game.PlatformId))
            .ThenBy(game => game.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }

    public async Task<TheGamesDbGame?> GetGameAsync(
        string gameId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(gameId))
            throw new ArgumentException(GameMetadataManager.UiText.Get("Legacy_0792"), nameof(gameId));

        var query = new Dictionary<string, string>
        {
            ["apikey"] = _apiKey,
            ["id"] = gameId,
            ["fields"] = GameFields,
            ["include"] = "platform"
        };
        using var document = await GetDocumentAsync("v1/Games/ByGameID", query, cancellationToken);
        var games = FindProperty(FindProperty(document.RootElement, "data"), "games");
        var game = EnumerateCollection(games).Select(ParseGame)
            .FirstOrDefault(item => item.Id == gameId);
        if (game is null) return null;

        return await ResolveGameNamesAsync(game, cancellationToken);
    }

    public async Task<TheGamesDbGame> ResolveGameNamesAsync(
        TheGamesDbGame game, CancellationToken cancellationToken = default)
    {
        var developers = await ResolveLookupNamesAsync("Developers", "developers",
            "developer_name", game.DeveloperIds, cancellationToken);
        var publishers = await ResolveLookupNamesAsync("Publishers", "publishers",
            "publisher_name", game.PublisherIds, cancellationToken);
        var genres = await ResolveLookupNamesAsync("Genres", "genres",
            "genre_name", game.GenreIds, cancellationToken);
        var versionInfo = await ResolveGameVersionInfoAsync(game, cancellationToken);
        return versionInfo with
        {
            DeveloperIds = developers,
            PublisherIds = publishers,
            GenreIds = genres
        };
    }

    private async Task<TheGamesDbGame> ResolveGameVersionInfoAsync(
        TheGamesDbGame game, CancellationToken cancellationToken)
    {
        var region = await ResolveLookupNamesAsync("Regions", "regions",
            "region_name", game.RegionId, cancellationToken);
        var country = await ResolveLookupNamesAsync("Countries", "countries",
            "country_name", game.CountryId, cancellationToken);
        var countryVersion = string.Join(" / ",
            new[] { region, country }.Where(value => !string.IsNullOrWhiteSpace(value)));
        return game with
        {
            CountryVersion = countryVersion,
            LanguageVersion = InferLanguageFromCountry(country)
        };
    }

    private static string InferLanguageFromCountry(string country)
    {
        var normalized = country.Trim().ToLowerInvariant();
        var cultureNames = normalized switch
        {
            "united states" or "united states of america" or "usa" or
            "united kingdom" or "great britain" or "uk" or
            "australia" or "new zealand" or "ireland" => new[] { "en" },
            "canada" => new[] { "en", "fr" },
            "japan" => new[] { "ja" },
            "south korea" or "korea" => new[] { "ko" },
            "china" => new[] { "zh-Hans" },
            "taiwan" => new[] { "zh-Hant" },
            "hong kong" or "macau" => new[] { "zh-Hant", "yue" },
            "france" => new[] { "fr" },
            "germany" or "austria" => new[] { "de" },
            "spain" or "mexico" or "argentina" or "chile" => new[] { "es" },
            "brazil" or "portugal" => new[] { "pt" },
            "italy" => new[] { "it" },
            "russia" => new[] { "ru" },
            "netherlands" or "the netherlands" => new[] { "nl" },
            "sweden" => new[] { "sv" },
            "norway" => new[] { "no" },
            "denmark" => new[] { "da" },
            "finland" => new[] { "fi" },
            "poland" => new[] { "pl" },
            "czech republic" or "czechia" => new[] { "cs" },
            "greece" => new[] { "el" },
            "turkey" or "türkiye" => new[] { "tr" },
            _ => Array.Empty<string>()
        };
        return string.Join(" / ", cultureNames.Select(name =>
        {
            try { return System.Globalization.CultureInfo.GetCultureInfo(name).DisplayName; }
            catch (System.Globalization.CultureNotFoundException) { return name; }
        }));
    }

    public async Task<IReadOnlyList<TheGamesDbImage>> GetImagesAsync(
        string gameId, CancellationToken cancellationToken = default)
    {
        var query = new Dictionary<string, string>
        {
            ["apikey"] = _apiKey,
            ["games_id"] = gameId
        };
        using var document = await GetDocumentAsync("v1/Games/Images", query, cancellationToken);
        var data = FindProperty(document.RootElement, "data");
        var images = FindProperty(data, "images");
        JsonElement entries = images;
        if (images.ValueKind == JsonValueKind.Object &&
            images.TryGetProperty(gameId, out var gameImages))
            entries = gameImages;

        var baseUrl = FindProperty(data, "base_url");
        var originalBase = ReadString(baseUrl, "original");
        var result = new List<TheGamesDbImage>();
        foreach (var item in EnumerateCollection(entries))
        {
            var filename = ReadString(item, "filename");
            var directUrl = ReadString(item, "url");
            if (string.IsNullOrWhiteSpace(directUrl) &&
                !string.IsNullOrWhiteSpace(originalBase) &&
                !string.IsNullOrWhiteSpace(filename))
                directUrl = originalBase.TrimEnd('/') + "/" + filename.TrimStart('/');
            if (string.IsNullOrWhiteSpace(directUrl)) continue;

            result.Add(new TheGamesDbImage(
                ReadString(item, "type"),
                ReadString(item, "side"),
                directUrl,
                ReadString(item, "resolution"),
                ReadString(item, "filename")));
        }
        return result;
    }

    private async Task<string> ResolveLookupNamesAsync(
        string endpoint, string collectionName, string alternateName, string ids,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(ids)) return "";
        var mapKey = collectionName;
        if (!LookupCache.TryGetValue(mapKey, out var map))
        {
            using var document = await GetDocumentAsync("v1/" + endpoint,
                new Dictionary<string, string>(), cancellationToken);
            var collection = FindProperty(FindProperty(document.RootElement, "data"), collectionName);
            var loaded = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in EnumerateCollection(collection))
            {
                var id = ReadString(entry, "id");
                var name = FirstNonEmpty(ReadString(entry, "name"), ReadString(entry, alternateName));
                if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(name))
                    loaded[id] = name;
            }
            map = loaded;
            LookupCache[mapKey] = map;
        }

        var values = ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var resolved = values.Select(value => map.TryGetValue(value, out var name) ? name : "")
            .Where(value => !string.IsNullOrWhiteSpace(value)).Distinct(StringComparer.OrdinalIgnoreCase);
        return string.Join(", ", resolved);
    }

    private async Task<IReadOnlyList<TheGamesDbPlatform>> GetPlatformsAsync(
        CancellationToken cancellationToken)
    {
        if (_platformCache is not null &&
            DateTimeOffset.UtcNow - _platformCacheTime < TimeSpan.FromHours(12))
            return _platformCache;

        await CatalogueGate.WaitAsync(cancellationToken);
        try
        {
            if (_platformCache is not null &&
                DateTimeOffset.UtcNow - _platformCacheTime < TimeSpan.FromHours(12))
                return _platformCache;

            using var document = await GetDocumentAsync("v1/Platforms",
                new Dictionary<string, string> { ["apikey"] = _apiKey }, cancellationToken);
            var data = FindProperty(document.RootElement, "data");
            var platforms = FindProperty(data, "platforms");
            var parsed = EnumerateCollection(platforms)
                .Select(item => new TheGamesDbPlatform(
                    ReadString(item, "id"),
                    ReadString(item, "name")))
                .Where(item => !string.IsNullOrWhiteSpace(item.Id) &&
                               !string.IsNullOrWhiteSpace(item.Name))
                .ToArray();

            if (parsed.Length == 0)
                throw new InvalidOperationException(GameMetadataManager.UiText.Get("Legacy_0793"));

            _platformCache = parsed;
            _platformCacheTime = DateTimeOffset.UtcNow;
            return parsed;
        }
        finally { CatalogueGate.Release(); }
    }

    private async Task<JsonDocument> GetDocumentAsync(
        string endpoint, Dictionary<string, string> query, CancellationToken cancellationToken)
    {
        await RequestGate.WaitAsync(cancellationToken);
        try
        {
            var wait = _lastRequestUtc.AddSeconds(1) - DateTimeOffset.UtcNow;
            if (wait > TimeSpan.Zero)
                await Task.Delay(wait, cancellationToken);

            query["apikey"] = _apiKey;
            var queryString = string.Join("&", query.Select(pair =>
                Uri.EscapeDataString(pair.Key) + "=" + Uri.EscapeDataString(pair.Value)));
            var uri = new Uri(ApiBase + "/" + endpoint + "?" + queryString);
            using var response = await _http.GetAsync(uri,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            _lastRequestUtc = DateTimeOffset.UtcNow;
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
            throw new HttpRequestException(
                GameMetadataManager.UiText.Get("TheGamesDbClient_Message_009"),
                null, response.StatusCode);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException(
                GameMetadataManager.UiText.Format("TheGamesDbClient_Message_010", (int)response.StatusCode, GetApiError(body)),
                null, response.StatusCode);
        if (string.IsNullOrWhiteSpace(body))
            throw new InvalidOperationException(GameMetadataManager.UiText.Get("Legacy_0795"));

        try
        {
            var document = JsonDocument.Parse(body);
            var status = ReadString(document.RootElement, "status");
            if (!string.IsNullOrWhiteSpace(status) &&
                !status.Equals("Success", StringComparison.OrdinalIgnoreCase))
            {
                document.Dispose();
                throw new InvalidOperationException(GameMetadataManager.UiText.Get("Legacy_0796") + status);
            }
            return document;
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(GameMetadataManager.UiText.Get("Legacy_0797"), ex);
        }
        }
        finally { RequestGate.Release(); }
    }

    private static TheGamesDbGame ParseGame(JsonElement item)
    {
        var platformValue = FindProperty(item, "platform");
        var platformId = platformValue.ValueKind == JsonValueKind.Object
            ? ReadString(platformValue, "id") : platformValue.ToString();
        var developers = FindProperty(item, "developers");
        var publishers = FindProperty(item, "publishers");
        var genres = FindProperty(item, "genres");
        var alternates = EnumerateCollection(FindProperty(item, "alternates"))
            .Select(value => value.ValueKind == JsonValueKind.String
                ? value.GetString() ?? ""
                : FirstNonEmpty(ReadString(value, "name"), ReadString(value, "alternate_name"),
                    ReadString(value, "game_title")))
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var title = FirstNonEmpty(ReadString(item, "game_title"), ReadString(item, "name"));
        title = System.Text.RegularExpressions.Regex.Replace(title, @"\s+\(\d{4}\)$", "").Trim();
        return new TheGamesDbGame(
            ReadString(item, "id"),
            title,
            ReadString(item, "overview"),
            ReadString(item, "release_date"),
            ReadString(item, "players"),
            ReadString(item, "rating"),
            platformId,
            JoinIds(developers),
            JoinIds(publishers),
            JoinIds(genres),
            alternates,
            ReadString(item, "region_id"),
            ReadString(item, "country_id"));
    }

    private static string JoinIds(JsonElement element) =>
        string.Join(", ", EnumerateCollection(element).Select(item =>
            item.ValueKind == JsonValueKind.String ? item.GetString() :
            item.ValueKind == JsonValueKind.Number ? item.ToString() :
            ReadString(item, "name"))
            .Where(value => !string.IsNullOrWhiteSpace(value)));

    private static IEnumerable<JsonElement> EnumerateCollection(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Array)
            return element.EnumerateArray().ToArray();
        if (element.ValueKind == JsonValueKind.Object)
            return element.EnumerateObject().Select(property =>
            {
                if (property.Value.ValueKind == JsonValueKind.String)
                {
                    using var synthetic = JsonDocument.Parse(
                        "{\"id\":" + JsonSerializer.Serialize(property.Name) +
                        ",\"name\":" + property.Value.GetRawText() + "}");
                    return synthetic.RootElement.Clone();
                }
                if (property.Value.ValueKind == JsonValueKind.Object &&
                    !property.Value.TryGetProperty("id", out _))
                {
                    using var synthetic = JsonDocument.Parse(
                        "{\"id\":" + JsonSerializer.Serialize(property.Name) + "," +
                        property.Value.GetRawText().TrimStart('{'));
                    return synthetic.RootElement.Clone();
                }
                return property.Value.Clone();
            }).ToArray();
        return [];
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
            JsonValueKind.True => "true",
            _ => ""
        };
    }

    private static int ReadInt(JsonElement element, string name) =>
        int.TryParse(ReadString(element, name), out var value) ? value : 0;

    private static string FirstNonEmpty(params string[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? "";

    private static string GetApiError(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return ReadString(document.RootElement, "status");
        }
        catch (JsonException) { return ""; }
    }

    public void Dispose() => _http.Dispose();
}

public sealed record TheGamesDbPlatform(string Id, string Name);

public sealed record TheGamesDbGame(
    string Id, string Title, string Overview, string ReleaseDate, string Players,
    string Rating, string PlatformId, string DeveloperIds, string PublisherIds, string GenreIds,
    IReadOnlyList<string>? AlternateTitles = null,
    string RegionId = "",
    string CountryId = "",
    string CountryVersion = "",
    string LanguageVersion = "");

public sealed record TheGamesDbImage(
    string Type, string Side, string Url, string Resolution, string FileName);

