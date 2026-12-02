using System.Net;

namespace GameMetadataManager.Services;

public sealed class ScreenScraperClient : IDisposable
{
    private readonly HttpClient _httpClient;

    public ScreenScraperClient(string proxyAddress = "")
    {
        var handler = new HttpClientHandler();
        if (!string.IsNullOrWhiteSpace(proxyAddress))
        {
            if (!Uri.TryCreate(proxyAddress.Trim(), UriKind.Absolute, out var proxyUri) ||
                (proxyUri.Scheme != Uri.UriSchemeHttp && proxyUri.Scheme != Uri.UriSchemeHttps))
                throw new ArgumentException("代理地址必须是有效的 HTTP 或 HTTPS URL。", nameof(proxyAddress));
            handler.Proxy = new WebProxy(proxyUri);
            handler.UseProxy = true;
        }

        _httpClient = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
    }

    public async Task<string> TestAccountAsync(
        IReadOnlyDictionary<string, string> credentials,
        CancellationToken cancellationToken = default)
    {
        var developerId = Required(credentials, "ScreenScraper.DeveloperId");
        var developerPassword = Required(credentials, "ScreenScraper.DeveloperPassword");
        var userName = Required(credentials, "ScreenScraper.UserName");
        var userPassword = Required(credentials, "ScreenScraper.UserPassword");

        var query = new Dictionary<string, string>
        {
            ["devid"] = developerId,
            ["devpassword"] = developerPassword,
            ["softname"] = "GameMetadataManager",
            ["output"] = "json",
            ["ssid"] = userName,
            ["sspassword"] = userPassword
        };
        var queryString = string.Join("&", query.Select(pair =>
            Uri.EscapeDataString(pair.Key) + "=" + Uri.EscapeDataString(pair.Value)));
        var uri = new Uri("https://api.screenscraper.fr/api2/ssuserInfos.php?" + queryString);

        using var response = await _httpClient.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var message = (int)response.StatusCode switch
            {
                403 => "ScreenScraper 拒绝了开发者凭据（HTTP 403）。请检查 DeveloperId / DeveloperPassword。",
                426 => "当前软件版本被 ScreenScraper API 拒绝（HTTP 426）。",
                429 => "ScreenScraper 请求频率或并发额度已达到限制（HTTP 429）。请稍后重试。",
                430 => "ScreenScraper 今日抓取额度已用完（HTTP 430）。",
                431 => "ScreenScraper 今日未匹配 ROM 的额度已用完（HTTP 431）。",
                _ => "ScreenScraper API 返回 HTTP " + (int)response.StatusCode + "。"
            };
            throw new HttpRequestException(message, null, response.StatusCode);
        }

        if (string.IsNullOrWhiteSpace(body) ||
            body.Contains("NOMEMBER", StringComparison.OrdinalIgnoreCase) ||
            body.Contains("ERROR", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("API 已响应，但未返回有效的用户资料。请检查 ScreenScraper 账号凭据。");

        return "ScreenScraper 连接成功，账号凭据已通过 API 验证。";
    }

    private static string Required(IReadOnlyDictionary<string, string> credentials, string key)
    {
        if (!credentials.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException("缺少必填凭据：" + key);
        return value.Trim();
    }

    public void Dispose() => _httpClient.Dispose();
}
