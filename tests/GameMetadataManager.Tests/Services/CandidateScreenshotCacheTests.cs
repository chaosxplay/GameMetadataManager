using System.Net;
using System.Net.Http;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class CandidateScreenshotCacheTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }

    private static ScreenScraperGame Candidate(string url) => new(
        "candidate-1", "Candidate Game", "", "", "", "", "", "", "", [],
        [new ScreenScraperMediaAsset("ss", url, "", "", "")]);

    private static HttpClient CreateClient(byte[] bytes, HttpStatusCode status = HttpStatusCode.OK) =>
        new(new StubHandler(_ => new HttpResponseMessage(status)
        {
            Content = new ByteArrayContent(bytes)
        }));

    private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 0];

    private sealed class TimeoutHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromException<HttpResponseMessage>(new TaskCanceledException("request timed out"));
    }


    [Fact]
    public async Task CacheAsync_CopiesScreenshotIntoTemporaryDirectory()
    {
        var root = Path.Combine(Path.GetTempPath(), "GMM-Tests", Guid.NewGuid().ToString("N"));
        using var cache = new CandidateScreenshotCache(root);
        using var client = CreateClient(PngSignature);

        var result = await cache.CacheAsync([Candidate("https://example.test/shot.png")], client);

        var screenshot = Assert.Single(result[0].MediaAssets);
        Assert.True(File.Exists(screenshot.Url));
        Assert.StartsWith(cache.DirectoryPath, screenshot.Url, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(PngSignature, await File.ReadAllBytesAsync(screenshot.Url));
    }

    [Fact]
    public async Task CacheAsync_RemovesScreenshotWhenResponseIsNotAnImage()
    {
        var root = Path.Combine(Path.GetTempPath(), "GMM-Tests", Guid.NewGuid().ToString("N"));
        using var cache = new CandidateScreenshotCache(root);
        using var client = CreateClient([1, 2, 3, 4]);

        var candidate = Candidate("https://example.test/not-image");
        var result = await cache.CacheAsync([candidate], client);

        Assert.Equal(candidate.Name, result[0].Name);
        Assert.Empty(result[0].MediaAssets);
        Assert.Empty(Directory.EnumerateFiles(cache.DirectoryPath));
    }

    [Fact]
    public async Task CacheAsync_RemovesScreenshotWhenRequestFails()
    {
        var root = Path.Combine(Path.GetTempPath(), "GMM-Tests", Guid.NewGuid().ToString("N"));
        using var cache = new CandidateScreenshotCache(root);
        using var client = CreateClient(PngSignature, HttpStatusCode.NotFound);

        var candidate = Candidate("https://example.test/missing.png");
        var result = await cache.CacheAsync([candidate], client);

        Assert.Equal(candidate.Name, result[0].Name);
        Assert.Empty(result[0].MediaAssets);
        Assert.Empty(Directory.EnumerateFiles(cache.DirectoryPath));
    }

    [Fact]
    public async Task CacheAsync_DoesNotRequestCandidatesWithoutScreenshot()
    {
        var root = Path.Combine(Path.GetTempPath(), "GMM-Tests", Guid.NewGuid().ToString("N"));
        using var cache = new CandidateScreenshotCache(root);
        var requestCount = 0;
        using var client = new HttpClient(new StubHandler(_ =>
        {
            requestCount++;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(PngSignature) };
        }));
        var candidate = new ScreenScraperGame(
            "candidate-1", "Candidate Game", "", "", "", "", "", "", "", [], []);

        var result = await cache.CacheAsync([candidate], client);

        Assert.Same(candidate, result[0]);
        Assert.Equal(0, requestCount);
    }

    [Fact]
    public async Task CacheAsync_RemovesEveryRemoteScreenshotWhenCachingFails()
    {
        var root = Path.Combine(Path.GetTempPath(), "GMM-Tests", Guid.NewGuid().ToString("N"));
        using var cache = new CandidateScreenshotCache(root);
        using var client = CreateClient(PngSignature, HttpStatusCode.NotFound);
        var candidate = Candidate("https://example.test/first.png") with
        {
            MediaAssets =
            [
                new ScreenScraperMediaAsset("ss", "https://example.test/first.png", "", "", ""),
                new ScreenScraperMediaAsset("screenshot", "https://example.test/second.png", "", "", "")
            ]
        };

        var result = await cache.CacheAsync([candidate], client);

        Assert.Empty(result[0].MediaAssets);
    }

    [Fact]
    public async Task CacheAsync_TreatsRequestTimeoutAsUnavailablePreview()
    {
        var root = Path.Combine(Path.GetTempPath(), "GMM-Tests", Guid.NewGuid().ToString("N"));
        using var cache = new CandidateScreenshotCache(root);
        using var client = new HttpClient(new TimeoutHandler());

        var result = await cache.CacheAsync([Candidate("https://example.test/timeout.png")], client);

        Assert.Empty(result[0].MediaAssets);
    }

    [Fact]
    public async Task CacheAsync_PropagatesCallerCancellation()
    {
        var root = Path.Combine(Path.GetTempPath(), "GMM-Tests", Guid.NewGuid().ToString("N"));
        using var cache = new CandidateScreenshotCache(root);
        using var client = CreateClient(PngSignature);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            cache.CacheAsync([Candidate("https://example.test/cancel.png")], client, cancellation.Token));
    }

    [Fact]
    public async Task Dispose_RemovesOperationCacheDirectory()
    {
        var root = Path.Combine(Path.GetTempPath(), "GMM-Tests", Guid.NewGuid().ToString("N"));
        var cache = new CandidateScreenshotCache(root);
        using var client = CreateClient(PngSignature);
        await cache.CacheAsync([Candidate("https://example.test/shot.png")], client);
        var directory = cache.DirectoryPath;

        cache.Dispose();

        Assert.False(Directory.Exists(directory));
    }
}
