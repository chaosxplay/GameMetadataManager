using System.Net;
using System.Text;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class SteamGridDbClientTests
{
    private const string ApiKey = "test-api-key";

    [Fact]
    public async Task SearchSteamGridGamesAsync_MapsCandidatesAndDeduplicatesIds()
    {
        using var handler = new RecordingHandler((request, _) =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("Bearer " + ApiKey, request.Headers.Authorization?.ToString());
            Assert.EndsWith("/api/v2/search/autocomplete/Sonic%20Adventure", request.RequestUri!.AbsoluteUri);
            return Task.FromResult(Json(HttpStatusCode.OK,
                """{"success":true,"data":[{"id":101,"name":"Sonic Adventure"},{"id":"101","name":"Duplicate"},{"id":202,"name":"Sonic Adventure 2"},{"id":303,"name":""},{"name":"Missing ID"}]}"""));
        });
        using var client = new PcStoreClient(new HttpClient(handler));

        var candidates = await client.SearchSteamGridGamesAsync("Sonic Adventure", ApiKey);

        Assert.Collection(candidates,
            first =>
            {
                Assert.Equal("101", first.Id);
                Assert.Equal("Sonic Adventure", first.Name);
                Assert.Equal("SteamGridDB", first.Source);
            },
            second =>
            {
                Assert.Equal("202", second.Id);
                Assert.Equal("Sonic Adventure 2", second.Name);
            });
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task SearchSteamGridGamesAsync_ReturnsEmptyForMissingDataArray()
    {
        using var handler = new RecordingHandler((_, _) =>
            Task.FromResult(Json(HttpStatusCode.OK, """{"success":true,"data":null}""")));
        using var client = new PcStoreClient(new HttpClient(handler));

        var candidates = await client.SearchSteamGridGamesAsync("Unknown Game", ApiKey);

        Assert.Empty(candidates);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task SearchSteamGridGamesAsync_ReportsAuthenticationAndRateLimitErrors(HttpStatusCode status)
    {
        using var handler = new RecordingHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(status)));
        using var client = new PcStoreClient(new HttpClient(handler));

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.SearchSteamGridGamesAsync("Example", ApiKey));

        Assert.Equal(status, exception.StatusCode);
        Assert.Equal("Bearer " + ApiKey, Assert.Single(handler.Requests).Authorization);
    }

    [Fact]
    public async Task SearchSteamGridGamesAsync_RejectsMissingApiKeyWithoutRequest()
    {
        using var handler = new RecordingHandler((_, _) =>
            Task.FromResult(Json(HttpStatusCode.OK, """{"data":[]}""")));
        using var client = new PcStoreClient(new HttpClient(handler));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.SearchSteamGridGamesAsync("Example", " "));

        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task GetSteamGridMediaByGameIdAsync_MapsSelectedMediaAndCoverAlias()
    {
        using var handler = new RecordingHandler((request, _) =>
        {
            Assert.Equal("Bearer " + ApiKey, request.Headers.Authorization?.ToString());
            var endpoint = request.RequestUri!.AbsoluteUri;
            var json = endpoint.Contains("/grids/game/101?", StringComparison.Ordinal)
                ? """{"data":[{"url":"https://cdn.example/grid.png","thumb":"https://cdn.example/grid-thumb.png"}]}"""
                : endpoint.Contains("/heroes/game/101?", StringComparison.Ordinal)
                    ? """{"data":[{"url":"https://cdn.example/hero.png"}]}"""
                    : endpoint.Contains("/logos/game/101?", StringComparison.Ordinal)
                        ? """{"data":[{"thumb":"https://cdn.example/logo-thumb.png"}]}"""
                        : endpoint.Contains("/icons/game/101?", StringComparison.Ordinal)
                            ? """{"data":[{"url":"https://cdn.example/icon.png"}]}"""
                            : throw new InvalidOperationException("Unexpected SteamGridDB endpoint: " + endpoint);
            return Task.FromResult(Json(HttpStatusCode.OK, json));
        });
        using var client = new PcStoreClient(new HttpClient(handler));

        var media = await client.GetSteamGridMediaByGameIdAsync(
            "101", ApiKey, ["cover", "fanart", "wheel", "icon", "screenshot"]);

        Assert.Equal(4, media.Count);
        Assert.Equal("https://cdn.example/grid.png", media["steamgrid"]);
        Assert.Equal("https://cdn.example/hero.png", media["fanart"]);
        Assert.Equal("https://cdn.example/logo-thumb.png", media["wheel"]);
        Assert.Equal("https://cdn.example/icon.png", media["icon"]);
        Assert.DoesNotContain("screenshot", media.Keys);
        Assert.Equal(4, handler.Requests.Count);
        Assert.All(handler.Requests, request => Assert.EndsWith("?limit=1", request.Url));
    }

    [Fact]
    public async Task GetSteamGridMediaByGameIdAsync_RequestsOnlyGridArtworkForGridPreview()
    {
        using var handler = new RecordingHandler((request, _) =>
        {
            Assert.Contains("/grids/game/101?", request.RequestUri!.AbsoluteUri);
            return Task.FromResult(Json(HttpStatusCode.OK,
                """{"data":[{"url":"https://cdn.example/grid.png"}]}"""));
        });
        using var client = new PcStoreClient(new HttpClient(handler));

        var media = await client.GetSteamGridMediaByGameIdAsync(
            "101", ApiKey, ["steamgrid"]);

        Assert.Equal("https://cdn.example/grid.png", media["steamgrid"]);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task GetSteamGridMediaByGameIdAsync_SkipsMissingCategoriesAndEmptyGameId()
    {
        using var handler = new RecordingHandler((_, _) =>
            Task.FromResult(Json(HttpStatusCode.OK, """{"data":[]}""")));
        using var client = new PcStoreClient(new HttpClient(handler));

        var emptyIdResult = await client.GetSteamGridMediaByGameIdAsync("", ApiKey, ["image"]);
        var noArtwork = await client.GetSteamGridMediaByGameIdAsync("999", ApiKey, ["image", "fanart"]);

        Assert.Empty(emptyIdResult);
        Assert.Empty(noArtwork);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task GetSteamGridMediaByGameIdAsync_IgnoresNotFoundAndNonHttpArtworkUrls()
    {
        using var handler = new RecordingHandler((request, _) =>
        {
            if (request.RequestUri!.AbsoluteUri.Contains("/grids/game/404?", StringComparison.Ordinal))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            return Task.FromResult(Json(HttpStatusCode.OK,
                """{"data":[{"url":"file:///local/artwork.png","thumb":"not-a-url"}]}"""));
        });
        using var client = new PcStoreClient(new HttpClient(handler));

        var media = await client.GetSteamGridMediaByGameIdAsync(
            "404", ApiKey, ["image", "fanart"]);

        Assert.Empty(media);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task SearchSteamGridGamesAsync_PropagatesCancellation()
    {
        using var handler = new RecordingHandler((_, cancellationToken) =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Json(HttpStatusCode.OK, """{"data":[]}"""));
        });
        using var client = new PcStoreClient(new HttpClient(handler));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.SearchSteamGridGamesAsync("Example", ApiKey, cancellation.Token));

        Assert.Single(handler.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task GetSteamGridMediaByGameIdAsync_PropagatesHttpErrors(HttpStatusCode status)
    {
        using var handler = new RecordingHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(status)));
        using var client = new PcStoreClient(new HttpClient(handler));

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.GetSteamGridMediaByGameIdAsync("101", ApiKey, ["image"]));

        Assert.Equal(status, exception.StatusCode);
        Assert.Equal("Bearer " + ApiKey, Assert.Single(handler.Requests).Authorization);
    }

    [Fact]
    public async Task GetSteamGridMediaByGameIdAsync_PropagatesCancellationBeforeRequestingFurtherCategories()
    {
        using var handler = new RecordingHandler((_, cancellationToken) =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Json(HttpStatusCode.OK, """{"data":[]}"""));
        });
        using var client = new PcStoreClient(new HttpClient(handler));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.GetSteamGridMediaByGameIdAsync(
                "101", ApiKey, ["image", "fanart", "wheel"], cancellation.Token));

        Assert.Single(handler.Requests);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };

    private sealed class RecordingHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        : HttpMessageHandler
    {
        public List<RecordedRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(new RecordedRequest(
                request.Method,
                request.RequestUri!.AbsoluteUri,
                request.Headers.Authorization?.ToString()));
            return await responder(request, cancellationToken);
        }
    }

    private sealed record RecordedRequest(HttpMethod Method, string Url, string? Authorization);
}
