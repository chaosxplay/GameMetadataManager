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
    private readonly string _clientId;
    private readonly string _clientSecret;
    private string _accessToken = "";
    private DateTimeOffset _tokenExpiresAt;

    public IgdbClient(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.ApiCredentials.TryGetValue("IGDB.ClientId", out var clientId) ||
            string.IsNullOrWhiteSpace(clientId) ||
            !settings.ApiCredentials.TryGetValue("IGDB.ClientSecret", out var clientSecret) ||
            string.IsNullOrWhiteSpace(clientSecret))
            throw new InvalidOperationException("请先在“资料来源”中填写 IGDB 的 Twitch Client ID 和 Client Secret。");

        _clientId = clientId.Trim();
        _clientSecret = clientSecret.Trim();
        _http = NetworkHttpClientFactory.Create(settings, TimeSpan.FromMinutes(2));
    }

    public async Task<string> TestConnectionAsync(CancellationToken cancellationToken = default)
    {
        await EnsureTokenAsync(cancellationToken);
        using var response = await SendIgdbQueryAsync("games", "fields id; limit 1;", cancellationToken);
        return "IGDB OAuth 验证成功，API 已返回游戏查询响应。";
    }

    public async Task<IReadOnlyList<IgdbGame>> SearchGamesAsync(
        string searchName, string gmmPlatformId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(searchName))
            throw new ArgumentException("IGDB 搜索名称不能为空。", nameof(searchName));

        var platform = PlatformDefinition.All.FirstOrDefault(item =>
            item.Id.Equals(gmmPlatformId, StringComparison.OrdinalIgnoreCase));
        if (platform is null)
            throw new InvalidOperationException($"GMM 平台“{gmmPlatformId}”尚无定义。");

        var escaped = EscapeApicalypse(searchName);
        var platformId = await ResolvePlatformIdAsync(platform, cancellationToken);
        var where = "version_parent = null & platforms = " + platformId;
        var body = "fields id,name,summary,storyline,first_release_date,rating," +
                   "genres.name,platforms.id,platforms.name,release_dates.date,release_dates.platform," +
                   "cover.image_id,screenshots.image_id,artworks.image_id,alternative_names.name," +
                   "involved_companies.company.name,involved_companies.developer,involved_companies.publisher;" +
                   $"search \"{escaped}\"; where {where}; limit 25;";
        using var response = await SendIgdbQueryAsync("games", body, cancellationToken);
        var games = ParseGames(response.RootElement);
        var aliases = GetPlatformAliases(platform.Id, platform.DisplayName)
            .Select(NormalizeName).ToHashSet(StringComparer.Ordinal);
        return games.Where(game => game.Platforms.Any(name =>
                aliases.Contains(NormalizeName(name))))
            .Select(game =>
            {
                var platformDate = game.PlatformReleaseDates
                    .FirstOrDefault(item => aliases.Contains(NormalizeName(item.Key))).Value;
                return string.IsNullOrWhiteSpace(platformDate)
                    ? game : game with { ReleaseDate = platformDate };
            })
            .ToArray();
    }

    private async Task<string> ResolvePlatformIdAsync(
        PlatformDefinition platform, CancellationToken cancellationToken)
    {
        var platforms = await GetPlatformsAsync(cancellationToken);
        var exact = platforms.Where(item =>
            NormalizeName(item.Name) == NormalizeName(platform.DisplayName))
            .Select(item => item.Id).Distinct(StringComparer.Ordinal).ToArray();
        if (exact.Length == 1) return exact[0];
        if (exact.Length > 1)
            throw new InvalidOperationException(
                $"IGDB 平台目录中有多个项目与“{platform.DisplayName}”完全匹配，为避免跨平台误刮削已停止。");

        var aliases = GetPlatformAliases(platform.Id, platform.DisplayName)
            .Select(NormalizeName).ToHashSet(StringComparer.Ordinal);
        var matches = platforms.Where(item => aliases.Contains(NormalizeName(item.Name)))
            .Select(item => item.Id).Distinct(StringComparer.Ordinal).ToArray();
        if (matches.Length == 1) return matches[0];
        if (matches.Length > 1)
            throw new InvalidOperationException(
                $"IGDB 平台目录中有多个项目匹配“{platform.DisplayName}”，无法安全确定平台 ID。");
        throw new InvalidOperationException(
            $"IGDB 无法识别 GMM 平台“{platform.DisplayName}”（{platform.Id}）。已检查平台目录和别名；为避免返回其他平台的游戏，已停止查询。");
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
                throw new InvalidOperationException("IGDB 平台目录为空或响应格式不符合预期。");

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
                    $"Twitch OAuth 获取 IGDB 访问令牌失败（HTTP {(int)response.StatusCode}）。",
                    null, response.StatusCode);

            using var document = JsonDocument.Parse(body);
            _accessToken = ReadString(document.RootElement, "access_token");
            var expiresIn = ReadInt(document.RootElement, "expires_in");
            if (string.IsNullOrWhiteSpace(_accessToken) || expiresIn <= 0)
                throw new InvalidOperationException("Twitch OAuth 响应缺少 access_token 或 expires_in。");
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
                    "IGDB 请求频率超过限制（HTTP 429）。官方限制为每秒 4 次，请稍后重试。",
                    null, response.StatusCode);
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException(
                    $"IGDB API 请求失败（HTTP {(int)response.StatusCode}）：{TrimError(body)}",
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
    private static string NormalizeName(string value) =>
        new(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    private static string TrimError(string value) =>
        value.Length > 500 ? value[..500] : value;

    private static IEnumerable<string> GetPlatformAliases(string id, string name)
    {
        yield return name;
        switch (id.ToLowerInvariant())
        {
            case "nes": yield return "Nintendo Entertainment System"; yield return "Nintendo NES"; break;
            case "snes": yield return "Super Nintendo Entertainment System"; yield return "SNES"; break;
            case "n64": yield return "Nintendo 64"; break;
            case "gc": yield return "Nintendo GameCube"; yield return "GameCube"; break;
            case "nds": yield return "Nintendo DS"; break;
            case "3ds": yield return "Nintendo 3DS"; break;
            case "gb": yield return "Game Boy"; break;
            case "gbc": yield return "Game Boy Color"; break;
            case "gba": yield return "Game Boy Advance"; break;
            case "psx": yield return "PlayStation"; yield return "PlayStation (PS1)"; break;
            case "ps2": yield return "PlayStation 2"; break;
            case "ps3": yield return "PlayStation 3"; break;
            case "ps4": yield return "PlayStation 4"; break;
            case "psp": yield return "PlayStation Portable"; break;
            case "psvita": yield return "PlayStation Vita"; yield return "PS Vita"; break;
            case "megadrive": yield return "Mega Drive"; yield return "Genesis"; break;
            case "mastersystem": yield return "Master System"; break;
            case "gamegear": yield return "Game Gear"; break;
            case "saturn": yield return "Sega Saturn"; break;
            case "dreamcast": yield return "Dreamcast"; yield return "Sega Dreamcast"; break;
            case "naomi": yield return "Sega NAOMI"; yield return "Sega Naomi"; break;
            case "segacd": yield return "Sega CD"; break;
            case "32x": yield return "Sega 32X"; break;
            case "switch": yield return "Nintendo Switch"; break;
            case "wii": yield return "Nintendo Wii"; yield return "Wii"; break;
            case "wiiu": yield return "Wii U"; break;
            case "neogeo": yield return "Neo Geo"; break;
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
            case "amiga": yield return "Amiga"; break;
            case "vic20": yield return "Commodore VIC-20"; break;
            case "amigacd32": yield return "Amiga CD32"; break;
            case "c64": yield return "Commodore 64"; break;
            case "amstradcpc": yield return "Amstrad CPC"; break;
            case "zxspectrum": yield return "ZX Spectrum"; break;
            case "msx": yield return "MSX"; break;
            case "msx2": yield return "MSX2"; break;
            case "dos": yield return "DOS"; break;
            case "3do": yield return "3DO"; break;
            case "cdimono1": yield return "CD-i"; yield return "Philips CD-i"; break;
            case "wonderswan": yield return "WonderSwan"; break;
            case "gameandwatch": yield return "Game & Watch"; break;
            case "pokemonmini": yield return "Pokémon mini"; break;
            case "wonderswancolor": yield return "WonderSwan Color"; break;
            case "ngp": yield return "Neo Geo Pocket"; break;
            case "ngpc": yield return "Neo Geo Pocket Color"; break;
            case "colecovision": yield return "ColecoVision"; break;
            case "intellivision": yield return "Intellivision"; break;
            case "vectrex": yield return "Vectrex"; break;
            case "xbox": yield return "Xbox"; break;
            case "xbox360": yield return "Xbox 360"; break;
            case "arcade": yield return "Arcade"; break;
        }
    }

    public void Dispose() => _http.Dispose();
}

public sealed record IgdbPlatform(string Id, string Name);

public sealed record IgdbGame(
    string Id, string Name, string Summary, string Storyline, string ReleaseDate,
    string Genres, string Developers, string Publishers, string Rating,
    IReadOnlyList<string> Platforms,
    IReadOnlyDictionary<string, string> PlatformReleaseDates,
    IReadOnlyDictionary<string, string> MediaUrls,
    IReadOnlyList<string>? AlternateNames = null);
