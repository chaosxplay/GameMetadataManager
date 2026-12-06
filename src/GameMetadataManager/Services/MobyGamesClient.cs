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
    private static DateTimeOffset _lastRequestUtc = DateTimeOffset.MinValue;
    private static readonly IReadOnlyDictionary<string, string> PlatformIds =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["3do"] = "35", ["amiga"] = "19", ["amigacd32"] = "56",
            ["amstradcpc"] = "60", ["arcade"] = "143", ["atari2600"] = "28",
            ["atari5200"] = "33", ["atari7800"] = "34", ["atarilynx"] = "18",
            ["atarijaguar"] = "17", ["atarist"] = "24", ["c64"] = "27",
            ["vic20"] = "43", ["cdimono1"] = "73", ["colecovision"] = "29",
            ["intellivision"] = "30", ["odyssey2"] = "78", ["vectrex"] = "37",
            ["nes"] = "22", ["snes"] = "15", ["n64"] = "9", ["gc"] = "14",
            ["wii"] = "82", ["wiiu"] = "132", ["switch"] = "203",
            ["gb"] = "10", ["gbc"] = "11", ["gba"] = "12", ["nds"] = "44",
            ["3ds"] = "101", ["virtualboy"] = "38", ["gamegear"] = "25",
            ["megadrive"] = "16", ["mastersystem"] = "26", ["saturn"] = "23",
            ["dreamcast"] = "8", ["segacd"] = "20", ["32x"] = "21",
            ["psx"] = "6", ["ps2"] = "7", ["ps3"] = "81", ["ps4"] = "141",
            ["psp"] = "46", ["psvita"] = "105", ["xbox"] = "13", ["xbox360"] = "69",
            ["neogeo"] = "36", ["neogeocd"] = "54", ["pcengine"] = "40",
            ["pcenginecd"] = "45", ["wonderswan"] = "48", ["wonderswancolor"] = "49",
            ["ngp"] = "52", ["ngpc"] = "53", ["msx"] = "57", ["msx2"] = "57",
            ["zxspectrum"] = "41", ["dos"] = "2", ["j2me"] = "64",
            ["android"] = "91", ["pokemonmini"] = "152"
        };
    private readonly HttpClient _http;
    private readonly string _apiKey;

    public MobyGamesClient(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.ApiCredentials.TryGetValue("MobyGames.ApiKey", out var apiKey) ||
            string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("请先在“资料来源”中填写 MobyGames API Key。该 API 需要有效订阅。");
        _apiKey = apiKey.Trim();
        _http = NetworkHttpClientFactory.Create(settings, TimeSpan.FromMinutes(3));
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
            ? "MobyGames API v2 连接成功。"
            : "MobyGames API 已响应，但返回格式未包含 games 列表。";
    }

    public async Task<IReadOnlyList<MobyGamesGame>> SearchGamesAsync(
        string searchName, string gmmPlatformId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(searchName))
            throw new ArgumentException("MobyGames 搜索名称不能为空。", nameof(searchName));

        var platform = PlatformDefinition.All.FirstOrDefault(item =>
            item.Id.Equals(gmmPlatformId, StringComparison.OrdinalIgnoreCase));
        if (platform is null)
            throw new InvalidOperationException($"GMM 平台“{gmmPlatformId}”尚无定义。");

        var query = new Dictionary<string, string>
        {
            ["title"] = searchName.Trim(),
            ["fuzzy"] = "true",
            ["include"] = "platforms,release_date",
            ["limit"] = "100"
        };
        if (PlatformIds.TryGetValue(platform.Id, out var mobyPlatformId))
            query["platform"] = mobyPlatformId;
        using var document = await GetJsonAsync("games", query, cancellationToken);
        var games = Enumerate(FindProperty(document.RootElement, "games"))
            .Select(ParseSearchGame).Where(game => !string.IsNullOrWhiteSpace(game.Id))
            .ToArray();

        var aliases = GetPlatformAliases(platform.Id, platform.DisplayName)
            .Select(NormalizeName).ToHashSet(StringComparer.Ordinal);
        return games.Select(game => game with
            {
                Platforms = game.Platforms.Where(p =>
                    aliases.Contains(NormalizeName(p.Name))).ToArray()
            })
            .Where(game => game.Platforms.Count > 0)
            .ToArray();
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
                    "MobyGames API 请求频率受限（HTTP 429）。Hobbyist 订阅建议每 5 秒最多请求一次。",
                    null, response.StatusCode);
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException(
                    $"MobyGames API v2 请求失败（HTTP {(int)response.StatusCode}）：{TrimError(body)}",
                    null, response.StatusCode);
            if (string.IsNullOrWhiteSpace(body))
                throw new InvalidOperationException("MobyGames API 返回空响应。");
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

    private static string NormalizeName(string value) =>
        new(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static string TrimError(string value) => value.Length > 500 ? value[..500] : value;

    private static IEnumerable<string> GetPlatformAliases(string id, string name)
    {
        yield return name;
        switch (id.ToLowerInvariant())
        {
            case "nes": yield return "NES"; break;
            case "snes": yield return "SNES"; yield return "Super Nintendo Entertainment System"; break;
            case "gb": yield return "Game Boy"; break;
            case "gbc": yield return "Game Boy Color"; break;
            case "gba": yield return "Game Boy Advance"; break;
            case "n64": yield return "Nintendo 64"; break;
            case "gc": yield return "GameCube"; break;
            case "nds": yield return "Nintendo DS"; break;
            case "3ds": yield return "Nintendo 3DS"; break;
            case "psx": yield return "PlayStation"; break;
            case "ps2": yield return "PlayStation 2"; break;
            case "ps3": yield return "PlayStation 3"; break;
            case "ps4": yield return "PlayStation 4"; break;
            case "psp": yield return "PSP"; yield return "PlayStation Portable"; break;
            case "psvita": yield return "PlayStation Vita"; yield return "PS Vita"; break;
            case "megadrive": yield return "Genesis"; yield return "Mega Drive"; break;
            case "mastersystem": yield return "Master System"; break;
            case "gamegear": yield return "Game Gear"; break;
            case "pcengine": yield return "TurboGrafx-16"; break;
            case "pcenginecd": yield return "TurboGrafx CD"; break;
            case "neogeo": yield return "Neo Geo"; break;
            case "neogeocd": yield return "Neo Geo CD"; break;
            case "ngp": yield return "Neo Geo Pocket"; break;
            case "ngpc": yield return "Neo Geo Pocket Color"; break;
            case "virtualboy": yield return "Virtual Boy"; break;
            case "atari2600": yield return "Atari 2600"; break;
            case "atari5200": yield return "Atari 5200"; break;
            case "atari7800": yield return "Atari 7800"; break;
            case "atarilynx": yield return "Lynx"; break;
            case "atarijaguar": yield return "Jaguar"; break;
            case "atarijaguarcd": yield return "Atari Jaguar CD"; break;
            case "amiga": yield return "Amiga"; break;
            case "amigacd32": yield return "Amiga CD32"; break;
            case "c64": yield return "Commodore 64"; break;
            case "vic20": yield return "Commodore VIC-20"; break;
            case "amstradcpc": yield return "Amstrad CPC"; break;
            case "zxspectrum": yield return "ZX Spectrum"; break;
            case "msx": yield return "MSX"; break;
            case "dos": yield return "DOS"; break;
            case "3do": yield return "3DO"; break;
            case "cdimono1": yield return "CD-i"; break;
            case "wonderswan": yield return "WonderSwan"; break;
            case "wonderswancolor": yield return "WonderSwan Color"; break;
            case "gameandwatch": yield return "Game & Watch"; break;
            case "pokemonmini": yield return "Pokémon mini"; break;
            case "odyssey2": yield return "Magnavox Odyssey 2"; break;
            case "colecovision": yield return "ColecoVision"; break;
            case "intellivision": yield return "Intellivision"; break;
            case "vectrex": yield return "Vectrex"; break;
            case "saturn": yield return "SEGA Saturn"; break;
            case "dreamcast": yield return "Dreamcast"; break;
            case "segacd": yield return "SEGA CD"; break;
            case "32x": yield return "SEGA 32X"; break;
            case "wii": yield return "Wii"; yield return "Nintendo Wii"; break;
            case "wiiu": yield return "Wii U"; break;
            case "xbox": yield return "Xbox"; break;
            case "xbox360": yield return "Xbox 360"; break;
            case "arcade": yield return "Arcade"; break;
        }
    }

    public void Dispose() => _http.Dispose();
}

public sealed record MobyGamesPlatform(string Id, string Name, string ReleaseDate);

public sealed record MobyGamesGame(
    string Id, string Title, string Description, string Developer, string Publisher,
    string Genre, string ReleaseDate, string Rating, string Players,
    IReadOnlyList<MobyGamesPlatform> Platforms,
    IReadOnlyDictionary<string, string> MediaUrls);
