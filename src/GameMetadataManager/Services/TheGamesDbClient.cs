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
    private static readonly IReadOnlyDictionary<string, string[]> PlatformIdMap =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["3do"] = ["25"], ["amiga"] = ["4911"], ["amigacd32"] = ["4947"],
            ["amstradcpc"] = ["4914"], ["android"] = ["4916"], ["arcade"] = ["23"],
            ["atari2600"] = ["22"], ["atari5200"] = ["26"], ["atari7800"] = ["27"],
            ["atarijaguar"] = ["28"], ["atarijaguarcd"] = ["29"], ["atarilynx"] = ["4924"],
            ["atarist"] = ["4937"], ["c64"] = ["40"], ["cdimono1"] = ["4917"],
            ["colecovision"] = ["31"], ["dreamcast"] = ["16"], ["gameandwatch"] = ["4950"],
            ["gamegear"] = ["20"], ["gb"] = ["4"], ["gba"] = ["5"], ["gbc"] = ["41"],
            ["gc"] = ["2"], ["j2me"] = ["5018"], ["mastersystem"] = ["35"],
            ["megadrive"] = ["18", "36"], ["msx"] = ["4929"], ["n64"] = ["3"],
            ["nds"] = ["8"], ["neogeo"] = ["24"], ["neogeocd"] = ["4956"],
            ["ngp"] = ["4922"], ["ngpc"] = ["4923"], ["nes"] = ["7"],
            ["odyssey2"] = ["4927"], ["pcengine"] = ["34"], ["pcenginecd"] = ["4955"],
            ["ps2"] = ["11"], ["ps3"] = ["12"], ["ps4"] = ["4919"], ["psp"] = ["13"],
            ["psvita"] = ["39"], ["psx"] = ["10"], ["pokemonmini"] = ["4957"],
            ["saturn"] = ["17"], ["scummvm"] = ["1"], ["segacd"] = ["21"],
            ["snes"] = ["6"], ["switch"] = ["4971"], ["32x"] = ["33"],
            ["vic20"] = ["4945"], ["vectrex"] = ["4939"], ["virtualboy"] = ["4918"],
            ["wii"] = ["9"], ["wiiu"] = ["38"], ["wonderswan"] = ["4925"],
            ["wonderswancolor"] = ["4926"], ["xbox"] = ["14"], ["xbox360"] = ["15"],
            ["zxspectrum"] = ["4913"]
        };

    public TheGamesDbClient(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.ApiCredentials.TryGetValue("TheGamesDB.ApiKey", out var apiKey) ||
            string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("请先在“资料来源”中填写 TheGamesDB API Key。");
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
            throw new InvalidOperationException("TheGamesDB API Key 验证失败：" + status);
        var remaining = ReadInt(root, "remaining_monthly_allowance");
        var extra = ReadInt(root, "extra_allowance");
        return remaining > 0 || extra > 0
            ? $"TheGamesDB 连接成功；本月剩余请求额度：{Math.Max(remaining, extra)}。"
            : "TheGamesDB API 已响应。请注意检查账号的月度请求额度。";
    }

    public async Task<string> ResolvePlatformIdAsync(
        string gmmPlatformId, CancellationToken cancellationToken = default)
    {
        var platform = PlatformDefinition.All.FirstOrDefault(item =>
            item.Id.Equals(gmmPlatformId, StringComparison.OrdinalIgnoreCase));
        if (platform is null)
            throw new InvalidOperationException($"GMM 平台“{gmmPlatformId}”尚无定义，不能安全地映射到 TheGamesDB。");

        var catalogue = await GetPlatformsAsync(cancellationToken);
        var catalogueIds = catalogue.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);

        // Prefer Skyscraper's exact source-specific IDs over display-name matching.
        // This avoids false negatives when TGDB's official name differs from GMM's.
        if (PlatformIdMap.TryGetValue(platform.Id, out var mappedIds))
        {
            var availableIds = mappedIds.Where(catalogueIds.Contains).Distinct().ToArray();
            if (availableIds.Length > 0)
                return string.Join(",", availableIds);
        }

        var exactMatches = catalogue.Where(item =>
                NormalizeName(item.Name) == NormalizeName(platform.DisplayName))
            .GroupBy(item => item.Id, StringComparer.Ordinal)
            .Select(group => group.First()).ToArray();
        if (exactMatches.Length == 1) return exactMatches[0].Id;
        if (exactMatches.Length > 1)
            throw new InvalidOperationException(
                $"TheGamesDB 平台目录中有多个项目与“{platform.DisplayName}”完全匹配，为避免误刮削已停止。");

        var aliases = GetPlatformAliases(platform.Id, platform.DisplayName)
            .Select(NormalizeName).Where(value => value.Length > 0)
            .ToHashSet(StringComparer.Ordinal);
        var matches = catalogue.Where(item => aliases.Contains(NormalizeName(item.Name)))
            .GroupBy(item => item.Id, StringComparer.Ordinal)
            .Select(group => group.First()).ToArray();

        if (matches.Length == 1) return matches[0].Id;
        if (matches.Length > 1)
            throw new InvalidOperationException(
                $"TheGamesDB 平台目录中有多个项目匹配“{platform.DisplayName}”，为避免误刮削已停止。");

        throw new InvalidOperationException(
            $"TheGamesDB 无法识别 GMM 平台“{platform.DisplayName}”（{platform.Id}）。" +
            $"已检查 Skyscraper 平台 ID 映射及名称别名；TGDB 当前目录共 {catalogue.Count} 个平台。");
    }

    public async Task<IReadOnlyList<TheGamesDbGame>> SearchGamesAsync(
        string searchName, string gmmPlatformId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(searchName))
            throw new ArgumentException("游戏搜索名称不能为空。", nameof(searchName));

        var platformId = await ResolvePlatformIdAsync(gmmPlatformId, cancellationToken);
        var query = new Dictionary<string, string>
        {
            ["apikey"] = _apiKey,
            ["name"] = searchName.Trim(),
            ["fields"] = GameFields,
            ["include"] = "platform",
            ["filter[platform]"] = platformId,
            ["page"] = "0"
        };

        using var document = await GetDocumentAsync("v1.1/Games/ByGameName", query, cancellationToken);
        var data = FindProperty(document.RootElement, "data");
        var games = FindProperty(data, "games");
        var results = EnumerateCollection(games)
            .Select(ParseGame)
            .Where(game => !string.IsNullOrWhiteSpace(game.Id))
            .ToList();

        var requestedPlatformIds = platformId.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.Ordinal);
        return results
            .OrderByDescending(game => requestedPlatformIds.Contains(game.PlatformId))
            .ThenBy(game => game.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }

    public async Task<TheGamesDbGame?> GetGameAsync(
        string gameId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(gameId))
            throw new ArgumentException("TheGamesDB 游戏 ID 不能为空。", nameof(gameId));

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
        return game with
        {
            DeveloperIds = developers,
            PublisherIds = publishers,
            GenreIds = genres
        };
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
                throw new InvalidOperationException("TheGamesDB 平台目录为空或响应格式不符合预期。");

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
                "TheGamesDB 请求频率或月度额度已达到限制（HTTP 429）。请检查 API 配额后再试。",
                null, response.StatusCode);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException(
                $"TheGamesDB API 请求失败（HTTP {(int)response.StatusCode}）。{GetApiError(body)}",
                null, response.StatusCode);
        if (string.IsNullOrWhiteSpace(body))
            throw new InvalidOperationException("TheGamesDB API 返回空响应。");

        try
        {
            var document = JsonDocument.Parse(body);
            var status = ReadString(document.RootElement, "status");
            if (!string.IsNullOrWhiteSpace(status) &&
                !status.Equals("Success", StringComparison.OrdinalIgnoreCase))
            {
                document.Dispose();
                throw new InvalidOperationException("TheGamesDB API 未成功处理请求：" + status);
            }
            return document;
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("TheGamesDB API 返回的内容不是有效 JSON。", ex);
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
        title = System.Text.RegularExpressions.Regex.Replace(title, @"\\s+\\(\\d{4}\\)$", "").Trim();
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
            alternates);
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

    private static string NormalizeName(string value) =>
        new(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static IEnumerable<string> GetPlatformAliases(string id, string name)
    {
        yield return name;
        switch (id.ToLowerInvariant())
        {
            case "nes": yield return "Nintendo NES"; yield return "NES"; break;
            case "snes": yield return "Super Nintendo Entertainment System"; yield return "SNES"; break;
            case "n64": yield return "Nintendo 64"; break;
            case "gc": yield return "GameCube"; yield return "Nintendo GameCube"; break;
            case "nds": yield return "Nintendo DS"; break;
            case "3ds": yield return "Nintendo 3DS"; yield return "3DS"; break;
            case "gb": yield return "Game Boy"; break;
            case "gbc": yield return "Game Boy Color"; break;
            case "gba": yield return "Game Boy Advance"; break;
            case "psx": yield return "PlayStation"; yield return "Sony PlayStation"; break;
            case "ps2": yield return "PlayStation 2"; yield return "Sony PlayStation 2"; break;
            case "ps3": yield return "PlayStation 3"; break;
            case "ps4": yield return "PlayStation 4"; break;
            case "psp": yield return "PlayStation Portable"; yield return "PSP"; break;
            case "psvita": yield return "PlayStation Vita"; yield return "PS Vita"; break;
            case "megadrive": yield return "Sega Genesis"; yield return "Mega Drive"; yield return "Genesis"; break;
            case "mastersystem": yield return "Sega Master System"; break;
            case "gamegear": yield return "Sega Game Gear"; break;
            case "saturn": yield return "Sega Saturn"; break;
            case "dreamcast": yield return "Sega Dreamcast"; break;
            case "segacd": yield return "Sega CD"; yield return "Mega-CD"; break;
            case "32x": yield return "Sega 32X"; break;
            case "naomi": yield return "Sega Naomi"; break;
            case "wii": yield return "Nintendo Wii"; yield return "Wii"; break;
            case "switch": yield return "Nintendo Switch"; break;
            case "wiiu": yield return "Wii U"; yield return "Nintendo Wii U"; break;
            case "arcade": yield return "Arcade"; yield return "Arcade Systems"; break;
            case "neogeo": yield return "Neo Geo"; yield return "SNK Neo Geo"; break;
            case "neogeocd": yield return "Neo Geo CD"; break;
            case "pcengine": yield return "PC Engine"; yield return "TurboGrafx-16"; break;
            case "pcenginecd": yield return "TurboGrafx CD"; break;
            case "atari2600": yield return "Atari 2600"; break;
            case "atari5200": yield return "Atari 5200"; break;
            case "atari7800": yield return "Atari 7800"; break;
            case "atarilynx": yield return "Atari Lynx"; yield return "Lynx"; break;
            case "atarijaguar": yield return "Atari Jaguar"; yield return "Jaguar"; break;
            case "atarijaguarcd": yield return "Atari Jaguar CD"; break;
            case "atarist": yield return "Atari ST"; break;
            case "amiga": yield return "Commodore Amiga"; yield return "Amiga"; break;
            case "amigacd32": yield return "Amiga CD32"; break;
            case "c64": yield return "Commodore 64"; break;
            case "vic20": yield return "Commodore VIC-20"; break;
            case "amstradcpc": yield return "Amstrad CPC"; break;
            case "zxspectrum": yield return "ZX Spectrum"; break;
            case "msx": yield return "MSX"; break;
            case "msx2": yield return "MSX2"; break;
            case "dos": yield return "DOS"; break;
            case "3do": yield return "3DO"; break;
            case "cdimono1": yield return "Philips CD-i"; yield return "CD-i"; break;
            case "wonderswan": yield return "WonderSwan"; break;
            case "gameandwatch": yield return "Game & Watch"; break;
            case "pokemonmini": yield return "Pokémon mini"; break;
            case "wonderswancolor": yield return "WonderSwan Color"; break;
            case "ngp": yield return "Neo Geo Pocket"; break;
            case "ngpc": yield return "Neo Geo Pocket Color"; break;
            case "colecovision": yield return "ColecoVision"; break;
            case "intellivision": yield return "Intellivision"; break;
            case "vectrex": yield return "Vectrex"; break;
            case "odyssey2": yield return "Magnavox Odyssey 2"; break;
            case "scummvm": yield return "ScummVM"; break;
            case "pspminis": yield return "PlayStation Minis"; break;
            case "xbox": yield return "Xbox"; yield return "Microsoft Xbox"; break;
            case "xbox360": yield return "Xbox 360"; yield return "Microsoft Xbox 360"; break;
        }
    }

    public void Dispose() => _http.Dispose();
}

public sealed record TheGamesDbPlatform(string Id, string Name);

public sealed record TheGamesDbGame(
    string Id, string Title, string Overview, string ReleaseDate, string Players,
    string Rating, string PlatformId, string DeveloperIds, string PublisherIds, string GenreIds,\n    IReadOnlyList<string>? AlternateTitles = null);

public sealed record TheGamesDbImage(
    string Type, string Side, string Url, string Resolution, string FileName);

