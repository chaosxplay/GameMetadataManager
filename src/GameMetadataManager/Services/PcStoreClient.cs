using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GameMetadataManager.Services;

/// <summary>
/// PC storefront metadata (GOG and Steam Store) and community artwork from SteamGridDB.
/// GOG catalog endpoints are undocumented community-used endpoints; Steam Store appdetails
/// is public. SteamGridDB requires a user API key.
/// </summary>
public sealed class PcStoreClient : IDisposable
{
    private readonly HttpClient _http;

    public PcStoreClient(AppSettings settings)
    {
        _http = NetworkHttpClientFactory.Create(settings, TimeSpan.FromMinutes(2));
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("GameMetadataManager/0.2 (+https://github.com/chaosxplay/GameMetadataManager)");
    }

    public async Task<IReadOnlyList<PcStoreCandidate>> SearchGogAsync(
        string title, CancellationToken cancellationToken = default)
    {
        var url = "https://embed.gog.com/games/ajax/filtered?mediaType=game&limit=20&search=" +
                  Uri.EscapeDataString(title);
        using var response = await _http.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();
        using var document = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        var products = GetProperty(document.RootElement, "products");
        if (products.ValueKind != JsonValueKind.Array) return [];
        return products.EnumerateArray().Select(item => new PcStoreCandidate(
            ReadString(item, "id"), First(ReadString(item, "title"), ReadString(item, "name")),
            "GOG")).Where(item => !string.IsNullOrWhiteSpace(item.Id) &&
                                  !string.IsNullOrWhiteSpace(item.Name)).ToArray();
    }

    public async Task<PcStoreGame?> GetGogGameAsync(
        string productId, CancellationToken cancellationToken = default)
    {
        var url = $"https://api.gog.com/products/{Uri.EscapeDataString(productId)}?expand=description,screenshots";
        using var response = await _http.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();
        using var document = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        var root = document.RootElement;
        var name = First(ReadString(root, "title"), ReadString(root, "name"));
        if (string.IsNullOrWhiteSpace(name)) return null;

        var developers = ReadNames(GetProperty(root, "developers"));
        var publishers = ReadNames(GetProperty(root, "publishers"));
        var genres = ReadNames(GetProperty(root, "genres"));
        var release = First(ReadString(root, "releaseDate"), ReadString(root, "release_date"));
        var descriptionElement = GetProperty(root, "description");
        var description = descriptionElement.ValueKind == JsonValueKind.Object
            ? First(ReadString(descriptionElement, "full"), ReadString(descriptionElement, "lead"),
                ReadString(descriptionElement, "description"))
            : descriptionElement.ValueKind == JsonValueKind.String ? descriptionElement.GetString() ?? "" : "";

        var media = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        AddMedia(media, "image", First(ReadString(root, "image"), ReadString(root, "coverHorizontal"),
            ReadString(root, "coverVertical"), ReadString(root, "icon")));
        AddMedia(media, "fanart", First(ReadString(root, "backgroundImage"), ReadString(root, "background_image")));
        var screenshots = GetProperty(root, "screenshots");
        if (screenshots.ValueKind == JsonValueKind.Object)
            screenshots = GetProperty(screenshots, "items");
        if (screenshots.ValueKind == JsonValueKind.Array)
        {
            foreach (var shot in screenshots.EnumerateArray())
            {
                var shotUrl = First(ReadString(shot, "image"), ReadString(shot, "url"),
                    ReadString(shot, "image_url"), ReadString(shot, "screenshot"));
                if (IsHttpUrl(shotUrl))
                {
                    media["screenshot"] = shotUrl;
                    break;
                }
            }
        }
        return new PcStoreGame(productId, name, description, developers, publishers,
            release, genres, "", "", media);
    }

    public async Task<IReadOnlyList<PcStoreCandidate>> SearchSteamAsync(
        string title, CancellationToken cancellationToken = default)
    {
        var url = "https://store.steampowered.com/api/storesearch/?l=english&cc=US&term=" +
                  Uri.EscapeDataString(title);
        using var response = await _http.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();
        using var document = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        var items = GetProperty(document.RootElement, "items");
        if (items.ValueKind != JsonValueKind.Array) return [];
        return items.EnumerateArray().Select(item => new PcStoreCandidate(
            ReadString(item, "id"), ReadString(item, "name"), "Steam")).Where(item =>
            !string.IsNullOrWhiteSpace(item.Id) && !string.IsNullOrWhiteSpace(item.Name)).ToArray();
    }

    public async Task<PcStoreGame?> GetSteamGameAsync(
        string appId, CancellationToken cancellationToken = default)
    {
        var url = $"https://store.steampowered.com/api/appdetails?appids={Uri.EscapeDataString(appId)}&l=english";
        using var response = await _http.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();
        using var document = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        var app = GetProperty(document.RootElement, appId);
        if (app.ValueKind != JsonValueKind.Object ||
            GetProperty(app, "success").ValueKind != JsonValueKind.True) return null;
        var data = GetProperty(app, "data");
        if (data.ValueKind != JsonValueKind.Object) return null;

        var media = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        AddMedia(media, "image", ReadString(data, "header_image"));
        AddMedia(media, "fanart", First(ReadString(data, "background"), ReadString(data, "background_raw")));
        var screenshots = GetProperty(data, "screenshots");
        if (screenshots.ValueKind == JsonValueKind.Array)
        {
            foreach (var shot in screenshots.EnumerateArray())
            {
                var shotUrl = First(ReadString(shot, "path_full"), ReadString(shot, "path_thumbnail"));
                if (IsHttpUrl(shotUrl))
                {
                    media["screenshot"] = shotUrl;
                    break;
                }
            }
        }

        var genres = GetProperty(data, "genres");
        var genreNames = genres.ValueKind == JsonValueKind.Array
            ? string.Join(", ", genres.EnumerateArray().Select(item => ReadString(item, "description"))
                .Where(value => !string.IsNullOrWhiteSpace(value)))
            : "";
        var developers = ReadStringArray(data, "developers");
        var publishers = ReadStringArray(data, "publishers");
        var description = First(ReadString(data, "short_description"),
            StripHtml(ReadString(data, "about_the_game")));
        var release = ReadString(GetProperty(data, "release_date"), "date");
        return new PcStoreGame(appId, ReadString(data, "name"), description,
            developers, publishers, release, genreNames, "", "", media);
    }

    public async Task<IReadOnlyDictionary<string, string>> GetSteamGridMediaAsync(
        string title, string apiKey, IReadOnlyCollection<string> selectedCategories,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("SteamGridDB 需要 API Key。请在 SteamGridDB 官网个人设置中创建并填写 API Key。");

        using var request = new HttpRequestMessage(HttpMethod.Get,
            "https://www.steamgriddb.com/api/v2/search/autocomplete/" + Uri.EscapeDataString(title));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
        using var response = await _http.SendAsync(request, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            throw new HttpRequestException("SteamGridDB API Key 无效或已失效（HTTP 401）。", null, response.StatusCode);
        if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            throw new HttpRequestException("SteamGridDB 请求频率已达到限制（HTTP 429）。", null, response.StatusCode);
        response.EnsureSuccessStatusCode();
        using var document = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        var data = GetProperty(document.RootElement, "data");
        if (data.ValueKind != JsonValueKind.Array || data.GetArrayLength() == 0)
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var candidates = data.EnumerateArray().ToArray();
        var normalizedTitle = Normalize(title);
        var exactMatches = candidates.Where(item =>
            Normalize(ReadString(item, "name")) == normalizedTitle).ToArray();
        if (exactMatches.Length == 0 && candidates.Length > 1)
            throw new InvalidOperationException("SteamGridDB 返回多个相似游戏，但没有标题完全匹配项。为避免下载错误游戏的图片，请先确认 ROM 对应的游戏名称。");
        var selected = exactMatches.Length > 0 ? exactMatches[0] : candidates[0];
        var gameId = ReadString(selected, "id");
        if (string.IsNullOrWhiteSpace(gameId)) return new Dictionary<string, string>();

        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var categories = selectedCategories.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (categories.Contains("cover")) categories.Add("image");
        if (categories.Contains("image"))
            await ReadSteamGridCategoryAsync("grids", "image", gameId, apiKey, result, cancellationToken);
        if (categories.Contains("fanart"))
            await ReadSteamGridCategoryAsync("heroes", "fanart", gameId, apiKey, result, cancellationToken);
        if (categories.Contains("wheel"))
            await ReadSteamGridCategoryAsync("logos", "wheel", gameId, apiKey, result, cancellationToken);
        if (categories.Contains("marquee"))
            await ReadSteamGridCategoryAsync("icons", "marquee", gameId, apiKey, result, cancellationToken);
        return result;
    }

    private async Task ReadSteamGridCategoryAsync(
        string endpoint, string category, string gameId, string apiKey,
        Dictionary<string, string> result, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"https://www.steamgriddb.com/api/v2/{endpoint}/game/{gameId}?limit=1");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
        using var response = await _http.SendAsync(request, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return;
        response.EnsureSuccessStatusCode();
        using var document = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        var data = GetProperty(document.RootElement, "data");
        if (data.ValueKind != JsonValueKind.Array || data.GetArrayLength() == 0) return;
        var item = data[0];
        var url = First(ReadString(item, "url"), ReadString(item, "thumb"));
        if (IsHttpUrl(url)) result[category] = url;
    }

    private static JsonElement GetProperty(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object) return default;
        foreach (var property in element.EnumerateObject())
            if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return property.Value;
        return default;
    }

    private static string ReadString(JsonElement element, string name)
    {
        var value = GetProperty(element, name);
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? "",
            JsonValueKind.Number => value.ToString(),
            _ => ""
        };
    }

    private static string ReadNames(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Array) return "";
        return string.Join(", ", element.EnumerateArray().Select(item =>
            item.ValueKind == JsonValueKind.String ? item.GetString() : ReadString(item, "name"))
            .Where(value => !string.IsNullOrWhiteSpace(value)));
    }

    private static string ReadStringArray(JsonElement element, string name)
    {
        var value = GetProperty(element, name);
        return value.ValueKind == JsonValueKind.Array
            ? string.Join(", ", value.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString()).Where(item => !string.IsNullOrWhiteSpace(item)))
            : "";
    }

    private static void AddMedia(Dictionary<string, string> media, string key, string url)
    {
        if (IsHttpUrl(url)) media[key] = url;
    }

    private static bool IsHttpUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private static string First(params string[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? "";

    private static string Normalize(string value) =>
        new(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static string StripHtml(string value) =>
        Regex.Replace(System.Net.WebUtility.HtmlDecode(value), "<[^>]+>", " ").Trim();

    public void Dispose() => _http.Dispose();
}

public sealed record PcStoreCandidate(string Id, string Name, string Source);
public sealed record PcStoreGame(
    string Id, string Name, string Description, string Developer, string Publisher,
    string ReleaseDate, string Genre, string Players, string Rating,
    IReadOnlyDictionary<string, string> MediaUrls);
