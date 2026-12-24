using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Text.Json;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class GeminiTranslationClientTests
{
    [Fact]
    public async Task TranslateDescriptionAsync_UsesConfiguredModelAndReturnsTranslation()
    {
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Contains("models/gemini-3.5-flash-lite:generateContent", request.RequestUri!.AbsoluteUri);
            Assert.Contains("key=test%20key", request.RequestUri.AbsoluteUri);
            return Task.FromResult(JsonResponse("""
                {"candidates":[{"content":{"parts":[{"text":"  translated description  "}]}}]}
                """));
        });
        using var http = new HttpClient(handler);
        using var client = CreateClient(http);

        var result = await client.TranslateDescriptionAsync(
            "test key", "gemini-3.5-flash-lite", "Game title", "Original description", "Japanese");

        Assert.Equal("translated description", result);
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_FallsBackFrom35To31WhenRateLimited()
    {
        var responseCount = 0;
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            var count = Interlocked.Increment(ref responseCount);
            if (count == 1)
            {
                Assert.Contains("models/gemini-3.5-flash-lite:generateContent", request.RequestUri!.AbsoluteUri);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests)
                {
                    Content = new StringContent("rate limited")
                });
            }

            Assert.Contains("models/gemini-3.1-flash-lite:generateContent", request.RequestUri!.AbsoluteUri);
            return Task.FromResult(JsonResponse(
                """{"candidates":[{"content":{"parts":[{"text":"translated by backup"}]}}]}"""));
        });
        using var http = new HttpClient(handler);
        using var client = CreateClient(http);

        var result = await client.TranslateDescriptionAsync(
            "key", "gemini-3.5-flash-lite", "Title", "Description", "English");

        Assert.Equal("translated by backup", result);
        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_FallsBackFrom31To35WhenRateLimited()
    {
        var responseCount = 0;
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            var count = Interlocked.Increment(ref responseCount);
            if (count == 1)
            {
                Assert.Contains("models/gemini-3.1-flash-lite:generateContent", request.RequestUri!.AbsoluteUri);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests)
                {
                    Content = new StringContent("rate limited")
                });
            }

            Assert.Contains("models/gemini-3.5-flash-lite:generateContent", request.RequestUri!.AbsoluteUri);
            return Task.FromResult(JsonResponse(
                """{"candidates":[{"content":{"parts":[{"text":"translated by backup"}]}}]}"""));
        });
        using var http = new HttpClient(handler);
        using var client = CreateClient(http);

        var result = await client.TranslateDescriptionAsync(
            "key", "gemini-3.1-flash-lite", "Title", "Description", "English");

        Assert.Equal("translated by backup", result);
        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_Uses35ForUnsupportedConfiguredModel()
    {
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            Assert.Contains("models/gemini-3.5-flash-lite:generateContent", request.RequestUri!.AbsoluteUri);
            return Task.FromResult(JsonResponse(
                """{"candidates":[{"content":{"parts":[{"text":"translated"}]}}]}"""));
        });
        using var http = new HttpClient(handler);
        using var client = CreateClient(http);

        var result = await client.TranslateDescriptionAsync(
            "key", "gemini-3.8-flash", "Title", "Description", "English");

        Assert.Equal("translated", result);
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_RejectsMissingApiKey()
    {
        using var client = CreateClient(new HttpClient(new StubHttpMessageHandler()));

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
        using var http = new HttpClient(handler);
        using var client = CreateClient(http);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.TranslateDescriptionAsync("key", "gemini-3.5-flash-lite", "Title", "Description", "English"));

        Assert.Contains("400", error.Message);
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_RejectsEmptyCandidateResponseWithoutModelFallback()
    {
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(JsonResponse("""{"candidates":[]}""")));
        using var http = new HttpClient(handler);
        using var client = CreateClient(http);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.TranslateDescriptionAsync("key", "gemini-3.5-flash-lite", "Title", "Description", "English"));

        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_RejectsTruncatedCandidateWithoutModelFallback()
    {
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(JsonResponse("""
                {"candidates":[{"content":{"parts":[{"text":"partial"}]},"finishReason":"MAX_TOKENS"}]}
                """)));
        using var http = new HttpClient(handler);
        using var client = CreateClient(http);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.TranslateDescriptionAsync("key", "gemini-3.5-flash-lite", "Title", "Description", "English"));

        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_RetriesTransientErrorsOnTheSameModel()
    {
        var responseCount = 0;
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            Assert.Contains("models/gemini-3.5-flash-lite:generateContent", request.RequestUri!.AbsoluteUri);
            var response = Interlocked.Increment(ref responseCount) == 1
                ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { Content = new StringContent("temporarily unavailable") }
                : JsonResponse("""{"candidates":[{"content":{"parts":[{"text":"translated"}]}}]}""");
            return Task.FromResult(response);
        });
        using var http = new HttpClient(handler);
        using var client = CreateClient(http);

        var result = await client.TranslateDescriptionAsync(
            "key", "gemini-3.5-flash-lite", "Title", "Description", "English");

        Assert.Equal("translated", result);
        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_CancelsDuringTransientRetryDelay()
    {
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                Content = new StringContent("temporarily unavailable")
            }));
        using var http = new HttpClient(handler);
        using var client = CreateClient(http);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.TranslateDescriptionAsync("key", "gemini-3.5-flash-lite", "Title", "Description", "English", cancellation.Token));

        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task TranslateDescriptionAsync_PropagatesCancellationBeforeRequest()
    {
        using var handler = new StubHttpMessageHandler();
        using var http = new HttpClient(handler);
        using var client = CreateClient(http);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.TranslateDescriptionAsync("key", "gemini-3.5-flash-lite", "Title", "Description", "English", cancellation.Token));

        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public async Task Dispose_DoesNotDisposeInjectedHttpClient()
    {
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        using var http = new HttpClient(handler);
        var client = CreateClient(http);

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
        using var http = new HttpClient(handler);
        using var client = CreateClient(http);

        await Assert.ThrowsAnyAsync<JsonException>(() =>
            client.TranslateDescriptionAsync("key", "gemini-3.5-flash-lite", "Title", "Description", "English"));
    }

    private static GeminiTranslationClient CreateClient(HttpClient http) =>
        new(new AppSettings(), http, new GeminiRequestRateLimiter(TimeSpan.Zero));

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

public sealed class GeminiRequestRateLimiterTests
{
    [Fact]
    public async Task WaitAsync_SeparatesConcurrentRequestsForTheSameModel()
    {
        var limiter = new GeminiRequestRateLimiter(TimeSpan.FromMilliseconds(80));
        var timestamps = new ConcurrentBag<long>();

        await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            await limiter.WaitAsync("gemini-3.5-flash-lite");
            timestamps.Add(Stopwatch.GetTimestamp());
        }));

        var ordered = timestamps.Order().ToArray();
        Assert.Equal(4, ordered.Length);
        for (var index = 1; index < ordered.Length; index++)
        {
            var elapsed = Stopwatch.GetElapsedTime(ordered[index - 1], ordered[index]);
            Assert.True(elapsed >= TimeSpan.FromMilliseconds(65),
                $"Expected at least 65 ms between request starts, but observed {elapsed.TotalMilliseconds:F1} ms.");
        }
    }

    [Fact]
    public async Task WaitAsync_UsesIndependentQuotaForDifferentModels()
    {
        var limiter = new GeminiRequestRateLimiter(TimeSpan.FromMilliseconds(500));
        var started = Stopwatch.StartNew();

        await Task.WhenAll(
            limiter.WaitAsync("gemini-3.1-flash-lite"),
            limiter.WaitAsync("gemini-3.5-flash-lite"));

        Assert.True(started.Elapsed < TimeSpan.FromMilliseconds(300));
    }
}
