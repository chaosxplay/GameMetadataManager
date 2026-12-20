using System.Net;
using System.Text;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class SteamStoreClientTests
{
    [Fact]
    public async Task SearchSteamAsync_MapsCandidatesAndFiltersIncompleteEntries()
    {
        using var handler = new RecordingHandler((request, _) =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal(
                "https://store.steampowered.com/api/storesearch/?l=english&cc=US&term=Half-Life%202",
                request.RequestUri!.AbsoluteUri);
            return Task.FromResult(Json(HttpStatusCode.OK,
                """{"items":[{"id":70,"name":"Half-Life"},{"id":"220","name":"Half-Life 2"},{"id":80,"name":""},{"name":"Missing ID"}]}"""));
        });
        using var client = new PcStoreClient(new HttpClient(handler));

        var candidates = await client.SearchSteamAsync("Half-Life 2");

        Assert.Collection(candidates,
            first =>
            {
                Assert.Equal("70", first.Id);
                Assert.Equal("Half-Life", first.Name);
                Assert.Equal("Steam", first.Source);
            },
            second =>
            {
                Assert.Equal("220", second.Id);
                Assert.Equal("Half-Life 2", second.Name);
                Assert.Equal("Steam", second.Source);
            });
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task SearchSteamAsync_ReturnsEmptyWhenItemsIsNotAnArray()
    {
        using var handler = new RecordingHandler((_, _) =>
            Task.FromResult(Json(HttpStatusCode.OK, """{"items":null}""")));
        using var client = new PcStoreClient(new HttpClient(handler));

        var candidates = await client.SearchSteamAsync("Unknown game");

        Assert.Empty(candidates);
    }

    [Fact]
    public async Task GetSteamGameAsync_MapsMetadataAndArtwork()
    {
        using var handler = new RecordingHandler((request, _) =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal(
                "https://store.steampowered.com/api/appdetails?appids=730&l=english",
                request.RequestUri!.AbsoluteUri);
            return Task.FromResult(Json(HttpStatusCode.OK,
                """
                {
                  "730": {
                    "success": true,
                    "data": {
                      "name": "Counter-Strike 2",
                      "about_the_game": "<h2>About</h2><p>Competitive tactical action.</p>",
                      "developers": ["Valve"],
                      "publishers": ["Valve"],
                      "release_date": {"date": "21 Aug, 2012"},
                      "genres": [{"description": "Action"}, {"description": "Free To Play"}],
                      "header_image": "https://cdn.example/header.jpg",
                      "background": "https://cdn.example/background.jpg",
                      "background_raw": "https://cdn.example/background-raw.jpg",
                      "screenshots": [
                        {"path_full": "https://cdn.example/screenshot-full.jpg",
                         "path_thumbnail": "https://cdn.example/screenshot-thumb.jpg"}
                      ]
                    }
                  }
                }
                """));
        });
        using var client = new PcStoreClient(new HttpClient(handler));

        var game = await client.GetSteamGameAsync("730");

        Assert.NotNull(game);
        Assert.Equal("730", game.Id);
        Assert.Equal("Counter-Strike 2", game.Name);
        Assert.Contains("About", game.Description);
        Assert.Contains("Competitive tactical action.", game.Description);
        Assert.DoesNotContain("<", game.Description);
        Assert.Equal("Valve", game.Developer);
        Assert.Equal("Valve", game.Publisher);
        Assert.Equal("21 Aug, 2012", game.ReleaseDate);
        Assert.Equal("Action, Free To Play", game.Genre);
        Assert.Equal("https://cdn.example/header.jpg", game.MediaUrls["image"]);
        Assert.Equal("https://cdn.example/background.jpg", game.MediaUrls["fanart"]);
        Assert.Equal("https://cdn.example/screenshot-full.jpg", game.MediaUrls["screenshot"]);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task GetSteamGameAsync_ReturnsNullWhenSteamReportsUnsuccessfulApp()
    {
        using var handler = new RecordingHandler((_, _) =>
            Task.FromResult(Json(HttpStatusCode.OK, """{"730":{"success":false}}""")));
        using var client = new PcStoreClient(new HttpClient(handler));

        var game = await client.GetSteamGameAsync("730");

        Assert.Null(game);
    }

    [Fact]
    public async Task GetSteamGameAsync_PropagatesHttpErrors()
    {
        using var handler = new RecordingHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        using var client = new PcStoreClient(new HttpClient(handler));

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.GetSteamGameAsync("730"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, exception.StatusCode);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task SearchSteamAsync_PropagatesCancellation()
    {
        using var handler = new RecordingHandler((_, cancellationToken) =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Json(HttpStatusCode.OK, """{"items":[]}"""));
        });
        using var client = new PcStoreClient(new HttpClient(handler));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.SearchSteamAsync("Example", cancellation.Token));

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
            Requests.Add(new RecordedRequest(request.Method, request.RequestUri!.AbsoluteUri));
            return await responder(request, cancellationToken);
        }
    }

    private sealed record RecordedRequest(HttpMethod Method, string Url);
}
