using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class BaiduLlmTranslationClientTests
{
    [Fact]
    public async Task TranslateDescriptionAsync_UsesPlatformApiKeyAndCallsAiTextTranslationEndpoint()
    {
        using var handler = new StubHttpMessageHandler(async (request, _) =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/ait/api/aiTextTranslate", request.RequestUri!.AbsolutePath);
            Assert.Equal("", request.RequestUri.Query);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal("baidu-api-key", request.Headers.Authorization?.Parameter);
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            var root = body.RootElement;
            Assert.Equal("app-id", root.GetProperty("appid").GetString());
            Assert.Equal("auto", root.GetProperty("from").GetString());
            Assert.Equal("cht", root.GetProperty("to").GetString());
            Assert.Equal("Original game description", root.GetProperty("q").GetString());
            Assert.Equal("llm", root.GetProperty("model_type").GetString());
            return JsonResponse("""{"from":"en","to":"cht","trans_result":[{"src":"Original game description","dst":"繁體中文遊戲簡介"}],"log_id":123}""");
        });
        using var http = new HttpClient(handler);
        using var client = new BaiduLlmTranslationClient(new AppSettings(), http);

        var result = await client.TranslateDescriptionAsync(
            "app-id", "baidu-api-key", "Original game description", "zh-TW");

        Assert.Equal("繁體中文遊戲簡介", result);
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_SplitsLongTextWithoutTokenRequests()
    {
        var original = new string('a', 2001);
        var translatedChunks = new List<string>();
        using var handler = new StubHttpMessageHandler(async (request, _) =>
        {
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal("api-key", request.Headers.Authorization?.Parameter);
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            var chunk = body.RootElement.GetProperty("q").GetString()!;
            Assert.True(new System.Globalization.StringInfo(chunk).LengthInTextElements <= 2000);
            translatedChunks.Add(chunk);
            return JsonResponse(JsonSerializer.Serialize(new
            {
                from = "en", to = "en", trans_result = new[] { new { src = chunk, dst = chunk } }
            }));
        });
        using var http = new HttpClient(handler);
        using var client = new BaiduLlmTranslationClient(new AppSettings(), http);

        var result = await client.TranslateDescriptionAsync("app-id", "api-key", original, "en");

        Assert.Equal(original, result);
        Assert.Equal(2, translatedChunks.Count);
        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_ReportsApiErrors()
    {
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(JsonResponse("""{"error_code":20003,"error_msg":"Hit sensitive word"}""")));
        using var http = new HttpClient(handler);
        using var client = new BaiduLlmTranslationClient(new AppSettings(), http);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.TranslateDescriptionAsync("app-id", "api-key", "text", "en"));

        Assert.Contains("20003", error.Message);
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_RejectsMissingApiKeyBeforeRequest()
    {
        using var handler = new StubHttpMessageHandler();
        using var http = new HttpClient(handler);
        using var client = new BaiduLlmTranslationClient(new AppSettings(), http);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.TranslateDescriptionAsync("app-id", "", "text", "en"));

        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_RejectsMissingAppIdBeforeRequest()
    {
        using var handler = new StubHttpMessageHandler();
        using var http = new HttpClient(handler);
        using var client = new BaiduLlmTranslationClient(new AppSettings(), http);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.TranslateDescriptionAsync("", "api-key", "text", "en"));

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
            client.TranslateDescriptionAsync("app-id", "api-key", "text", "en", cancellation.Token));

        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public async Task Dispose_DoesNotDisposeInjectedHttpClient()
    {
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            return Task.FromResult(JsonResponse("""{"trans_result":[{"dst":"translated"}]}"""));
        });
        using var http = new HttpClient(handler);
        var client = new BaiduLlmTranslationClient(new AppSettings(), http);

        client.Dispose();

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://example.test/");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "api-key");
        using var response = await http.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, handler.RequestCount);
    }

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
                ?? Task.FromResult(JsonResponse("""{"trans_result":[{"dst":"translated"}]}"""));
        }
    }
}
