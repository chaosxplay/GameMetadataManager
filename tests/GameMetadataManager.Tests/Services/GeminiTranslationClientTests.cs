using System.Net;
using System.Text.Json;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class GeminiTranslationClientTests
{
    [Fact]
    public async Task TranslateDescriptionAsync_ReturnsNormalizedTranslation()
    {
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Contains("models/gemini-3.1-flash-lite:generateContent", request.RequestUri!.AbsoluteUri);
            Assert.Contains("key=test%20key", request.RequestUri.AbsoluteUri);
            return Task.FromResult(JsonResponse("""
                {"candidates":[{"content":{"parts":[{"text":"  translated description  "}]}}]}
                """));
        });
        using var http = new HttpClient(handler);
        using var client = new GeminiTranslationClient(new AppSettings(), http);

        var result = await client.TranslateDescriptionAsync(
            "test key", "ignored-model", "Game title", "Original description", "Japanese");

        Assert.Equal("translated description", result);
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_RejectsMissingApiKey()
    {
        using var client = new GeminiTranslationClient(new AppSettings(), new HttpClient(new StubHttpMessageHandler()));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.TranslateDescriptionAsync("", "model", "Title", "Description", "English"));
    }

    [Fact]
    public async Task TranslateDescriptionAsync_ThrowsForNonTransientHttpErrorWithoutRetry()
    {
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = new StringContent("invalid request")
            }));
        using var client = new GeminiTranslationClient(new AppSettings(), new HttpClient(handler));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.TranslateDescriptionAsync("key", "model", "Title", "Description", "English"));

        Assert.Contains("400", error.Message);
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_RejectsEmptyCandidateResponse()
    {
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(JsonResponse("""{"candidates":[]}""")));
        using var client = new GeminiTranslationClient(new AppSettings(), new HttpClient(handler));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.TranslateDescriptionAsync("key", "model", "Title", "Description", "English"));

        Assert.Equal(3, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_RejectsTruncatedCandidate()
    {
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(JsonResponse("""
                {"candidates":[{"content":{"parts":[{"text":"partial"}]},"finishReason":"MAX_TOKENS"}]}
                """)));
        using var client = new GeminiTranslationClient(new AppSettings(), new HttpClient(handler));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.TranslateDescriptionAsync("key", "model", "Title", "Description", "English"));

        Assert.Equal(3, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_CancelsDuringTransientRetryDelay()
    {
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                Content = new StringContent("temporarily unavailable")
            }));
        using var client = new GeminiTranslationClient(new AppSettings(), new HttpClient(handler));
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.TranslateDescriptionAsync("key", "model", "Title", "Description", "English", cancellation.Token));

        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_PropagatesCancellationBeforeRequest()
    {
        using var handler = new StubHttpMessageHandler();
        using var client = new GeminiTranslationClient(new AppSettings(), new HttpClient(handler));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.TranslateDescriptionAsync("key", "model", "Title", "Description", "English", cancellation.Token));

        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public async Task Dispose_DoesNotDisposeInjectedHttpClient()
    {
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        using var http = new HttpClient(handler);
        var client = new GeminiTranslationClient(new AppSettings(), http);

        client.Dispose();

        using var response = await http.GetAsync("https://example.test/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_PropagatesMalformedJson()
    {
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(JsonResponse("{not-json")));
        using var client = new GeminiTranslationClient(new AppSettings(), new HttpClient(handler));

        await Assert.ThrowsAnyAsync<JsonException>(() =>
            client.TranslateDescriptionAsync("key", "model", "Title", "Description", "English"));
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
                ?? Task.FromResult(JsonResponse("""{"candidates":[]}"""));
        }
    }
}