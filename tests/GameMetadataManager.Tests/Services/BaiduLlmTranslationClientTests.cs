using System.Net;
using System.Text;
using System.Text.Json;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class BaiduLlmTranslationClientTests
{
    [Fact]
    public async Task TranslateDescriptionAsync_ObtainsAccessTokenAndCallsLlmEndpoint()
    {
        using var handler = new StubHttpMessageHandler(async (request, _) =>
        {
            if (request.Method == HttpMethod.Get)
            {
                Assert.Equal("/oauth/2.0/token", request.RequestUri!.AbsolutePath);
                var query = ParseQuery(request.RequestUri.Query);
                Assert.Equal("client_credentials", query["grant_type"]);
                Assert.Equal("baidu-api-key", query["client_id"]);
                Assert.Equal("baidu-secret", query["client_secret"]);
                return JsonResponse("""{"access_token":"test-access-token","expires_in":2592000}""");
            }

            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/rpc/2.0/mt/texttrans/v2", request.RequestUri!.AbsolutePath);
            Assert.Equal("test-access-token", ParseQuery(request.RequestUri.Query)["access_token"]);
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            var root = body.RootElement;
            Assert.Equal("auto", root.GetProperty("from").GetString());
            Assert.Equal("cht", root.GetProperty("to").GetString());
            Assert.Equal("Original game description", root.GetProperty("q").GetString());
            return JsonResponse("""{"result":{"from":"en","to":"cht","trans_result":[{"src":"Original game description","dst":"繁體中文遊戲簡介"}]},"log_id":123}""");
        });
        using var http = new HttpClient(handler);
        using var client = new BaiduLlmTranslationClient(new AppSettings(), http);

        var result = await client.TranslateDescriptionAsync(
            "baidu-api-key", "baidu-secret", "Original game description", "zh-TW");

        Assert.Equal("繁體中文遊戲簡介", result);
        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_SplitsLongTextAndReusesAccessToken()
    {
        var original = new string('a', 5801);
        var translatedChunks = new List<string>();
        using var handler = new StubHttpMessageHandler(async (request, _) =>
        {
            if (request.Method == HttpMethod.Get)
                return JsonResponse("""{"access_token":"cached-token","expires_in":2592000}""");

            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            var chunk = body.RootElement.GetProperty("q").GetString()!;
            Assert.True(new System.Globalization.StringInfo(chunk).LengthInTextElements <= 5800);
            translatedChunks.Add(chunk);
            return JsonResponse(JsonSerializer.Serialize(new
            {
                result = new { trans_result = new[] { new { src = chunk, dst = chunk } } }
            }));
        });
        using var http = new HttpClient(handler);
        using var client = new BaiduLlmTranslationClient(new AppSettings(), http);

        var result = await client.TranslateDescriptionAsync("api-key", "secret", original, "en");

        Assert.Equal(original, result);
        Assert.Equal(2, translatedChunks.Count);
        Assert.Equal(3, handler.RequestCount); // One token request and two translation requests.
    }

    [Fact]
    public async Task TranslateDescriptionAsync_ReportsApiErrors()
    {
        using var handler = new StubHttpMessageHandler((request, _) =>
            Task.FromResult(request.Method == HttpMethod.Get
                ? JsonResponse("""{"access_token":"token","expires_in":2592000}""")
                : JsonResponse("""{"error_code":20003,"error_msg":"Hit sensitive word"}""")));
        using var http = new HttpClient(handler);
        using var client = new BaiduLlmTranslationClient(new AppSettings(), http);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.TranslateDescriptionAsync("api-key", "secret", "text", "en"));

        Assert.Contains("20003", error.Message);
        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_ReportsTokenErrorsWithoutCallingTranslationApi()
    {
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(JsonResponse("""{"error":"invalid_client","error_description":"Invalid API Key"}""")));
        using var http = new HttpClient(handler);
        using var client = new BaiduLlmTranslationClient(new AppSettings(), http);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.TranslateDescriptionAsync("bad-key", "secret", "text", "en"));

        Assert.Contains("invalid_client", error.Message);
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_RejectsMissingCredentialsBeforeRequest()
    {
        using var handler = new StubHttpMessageHandler();
        using var http = new HttpClient(handler);
        using var client = new BaiduLlmTranslationClient(new AppSettings(), http);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.TranslateDescriptionAsync("", "secret", "text", "en"));

        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_PropagatesCancellationBeforeRequest()
    {
        using var handler = new StubHttpMessageHandler();
        using var client = new BaiduLlmTranslationClient(new AppSettings(), new HttpClient(handler));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.TranslateDescriptionAsync("api-key", "secret", "text", "en", cancellation.Token));

        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public async Task Dispose_DoesNotDisposeInjectedHttpClient()
    {
        using var handler = new StubHttpMessageHandler((request, _) =>
            Task.FromResult(request.Method == HttpMethod.Get
                ? JsonResponse("""{"access_token":"token","expires_in":2592000}""")
                : JsonResponse("""{"result":{"trans_result":[{"dst":"translated"}]}}""")));
        using var http = new HttpClient(handler);
        var client = new BaiduLlmTranslationClient(new AppSettings(), http);

        client.Dispose();

        using var response = await http.GetAsync("https://example.test/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, handler.RequestCount);
    }

    private static Dictionary<string, string> ParseQuery(string query) =>
        query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2))
            .ToDictionary(pair => Uri.UnescapeDataString(pair[0]),
                pair => pair.Length > 1 ? Uri.UnescapeDataString(pair[1]) : "");

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? responder = null)
        : HttpMessageHandler
    {
        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            return responder?.Invoke(request, cancellationToken)
                ?? Task.FromResult(JsonResponse("""{"access_token":"test-token","expires_in":2592000}"""));
        }
    }
}
