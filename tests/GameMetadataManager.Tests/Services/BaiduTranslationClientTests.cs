using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class BaiduTranslationClientTests
{
    [Fact]
    public async Task TranslateDescriptionAsync_SendsSignedRequestAndReturnsTranslation()
    {
        using var handler = new StubHttpMessageHandler(async (request, _) =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("https://fanyi-api.baidu.com/api/trans/vip/translate", request.RequestUri!.AbsoluteUri);
            var fields = await ReadFormAsync(request);
            Assert.Equal("app-id", fields["appid"]);
            Assert.Equal("auto", fields["from"]);
            Assert.Equal("cht", fields["to"]);
            Assert.Equal("Original description", fields["q"]);
            var expectedSign = Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(
                "app-id" + fields["q"] + fields["salt"] + "secret"))).ToLowerInvariant();
            Assert.Equal(expectedSign, fields["sign"]);
            return JsonResponse("""{"from":"en","to":"cht","trans_result":[{"src":"Original description","dst":"繁體中文譯文"}]}""");
        });
        using var http = new HttpClient(handler);
        using var client = new BaiduTranslationClient(new AppSettings(), http);

        var result = await client.TranslateDescriptionAsync(
            "app-id", "secret", "Original description", "zh-TW");

        Assert.Equal("繁體中文譯文", result);
        Assert.Equal(1, handler.RequestCount);
    }

    [Theory]
    [InlineData("zh-CN", "zh")]
    [InlineData("en", "en")]
    [InlineData("ja", "jp")]
    [InlineData("ko", "kor")]
    [InlineData("ar", "ara")]
    [InlineData("hi", "hi")]
    [InlineData("id", "id")]
    [InlineData("tr", "tr")]
    [InlineData("uk", "ukr")]
    [InlineData("he", "heb")]
    public async Task TranslateDescriptionAsync_MapsTargetLanguageCodes(string language, string expectedCode)
    {
        using var handler = new StubHttpMessageHandler(async (request, _) =>
        {
            var fields = await ReadFormAsync(request);
            Assert.Equal(expectedCode, fields["to"]);
            return JsonResponse("""{"trans_result":[{"dst":"translated"}]}""");
        });
        using var http = new HttpClient(handler);
        using var client = new BaiduTranslationClient(new AppSettings(), http);

        var result = await client.TranslateDescriptionAsync("app", "secret", "source", language);

        Assert.Equal("translated", result);
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_SplitsLongTextWithoutLosingCharacters()
    {
        var original = new string('a', 901);
        var received = new List<string>();
        using var handler = new StubHttpMessageHandler(async (request, _) =>
        {
            var fields = await ReadFormAsync(request);
            received.Add(fields["q"]);
            var json = JsonSerializer.Serialize(new
            {
                trans_result = new[] { new { src = fields["q"], dst = fields["q"] } }
            });
            return JsonResponse(json);
        });
        using var http = new HttpClient(handler);
        using var client = new BaiduTranslationClient(new AppSettings(), http);

        var result = await client.TranslateDescriptionAsync("app", "secret", original, "en");

        Assert.Equal(original, result);
        Assert.Equal(2, received.Count);
        Assert.All(received, chunk => Assert.True(new System.Globalization.StringInfo(chunk).LengthInTextElements <= 900));
    }

    [Fact]
    public async Task TranslateDescriptionAsync_RespectsUtf8ByteLimitForUnicodeText()
    {
        const string familyEmoji = "👨‍👩‍👧‍👦";
        var original = string.Concat(Enumerable.Repeat(familyEmoji, 250));
        var received = new List<string>();
        using var handler = new StubHttpMessageHandler(async (request, _) =>
        {
            var fields = await ReadFormAsync(request);
            received.Add(fields["q"]);
            return JsonResponse(JsonSerializer.Serialize(new
            {
                trans_result = new[] { new { src = fields["q"], dst = fields["q"] } }
            }));
        });
        using var http = new HttpClient(handler);
        using var client = new BaiduTranslationClient(new AppSettings(), http);

        var result = await client.TranslateDescriptionAsync("app", "secret", original, "en");

        Assert.Equal(original, result);
        Assert.Equal(2, received.Count);
        Assert.All(received, chunk =>
        {
            Assert.True(new System.Globalization.StringInfo(chunk).LengthInTextElements <= 900);
            Assert.True(Encoding.UTF8.GetByteCount(chunk) <= 6000);
        });
    }

    [Fact]
    public async Task TranslateDescriptionAsync_RetriesTransientBaiduServerErrors()
    {
        var requestCount = 0;
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            requestCount++;
            return Task.FromResult(requestCount == 1
                ? JsonResponse("""{"error_code":"52002","error_msg":"System error"}""")
                : JsonResponse("""{"trans_result":[{"dst":"translated"}]}"""));
        });
        using var http = new HttpClient(handler);
        using var client = new BaiduTranslationClient(new AppSettings(), http);

        var result = await client.TranslateDescriptionAsync("app", "secret", "source", "en");

        Assert.Equal("translated", result);
        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_ReportsBaiduApiErrors()
    {
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(JsonResponse("""{"error_code":"54001","error_msg":"Invalid Sign"}""")));
        using var http = new HttpClient(handler);
        using var client = new BaiduTranslationClient(new AppSettings(), http);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.TranslateDescriptionAsync("app", "wrong-secret", "text", "en"));

        Assert.Contains("54001", error.Message);
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_RejectsMissingCredentialsBeforeRequest()
    {
        using var handler = new StubHttpMessageHandler();
        using var http = new HttpClient(handler);
        using var client = new BaiduTranslationClient(new AppSettings(), http);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.TranslateDescriptionAsync("", "secret", "text", "en"));

        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_RejectsUnsupportedLanguage()
    {
        using var client = new BaiduTranslationClient(new AppSettings(), new HttpClient(new StubHttpMessageHandler()));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            client.TranslateDescriptionAsync("app", "secret", "text", "xx"));
    }

    [Fact]
    public async Task TranslateDescriptionAsync_PropagatesCancellationBeforeRequest()
    {
        using var handler = new StubHttpMessageHandler();
        using var client = new BaiduTranslationClient(new AppSettings(), new HttpClient(handler));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.TranslateDescriptionAsync("app", "secret", "text", "en", cancellation.Token));

        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public async Task Dispose_DoesNotDisposeInjectedHttpClient()
    {
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(JsonResponse("""{"trans_result":[{"dst":"translated"}]}""")));
        using var http = new HttpClient(handler);
        var client = new BaiduTranslationClient(new AppSettings(), http);

        client.Dispose();

        using var response = await http.GetAsync("https://example.test/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, handler.RequestCount);
    }

    private static async Task<Dictionary<string, string>> ReadFormAsync(HttpRequestMessage request)
    {
        var body = await request.Content!.ReadAsStringAsync();
        return body.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2))
            .ToDictionary(pair => Uri.UnescapeDataString(pair[0]),
                pair => pair.Length > 1 ? Uri.UnescapeDataString(pair[1].Replace("+", " ")) : "");
    }

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json) };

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
