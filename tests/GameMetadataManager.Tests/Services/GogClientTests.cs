using System.Net;
using System.Text;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class GogClientTests
{
    [Fact]
    public async Task SearchGogAsync_MapsProductsAndFiltersIncompleteEntries()
    {
        using var handler = new RecordingHandler((request, _) =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal(
                "https://embed.gog.com/games/ajax/filtered?mediaType=game&limit=20&search=The%20Witcher%203",
                request.RequestUri!.AbsoluteUri);
            Assert.Null(request.Headers.Authorization);
            return Task.FromResult(Json(HttpStatusCode.OK,
                """{"products":[{"id":1207664643,"title":"The Witcher 3: Wild Hunt"},{"id":"1207664644","name":"The Witcher 2"},{"id":"1207664645","title":""},{"title":"Missing ID"}]}"""));
        });
        using var client = new PcStoreClient(new HttpClient(handler));

        var candidates = await client.SearchGogAsync("The Witcher 3");

        Assert.Collection(candidates,
            first =>
            {
                Assert.Equal("1207664643", first.Id);
                Assert.Equal("The Witcher 3: Wild Hunt", first.Name);
                Assert.Equal("GOG", first.Source);
            },
            second =>
            {
                Assert.Equal("1207664644", second.Id);
                Assert.Equal("The Witcher 2", second.Name);
            });
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task SearchGogAsync_ReturnsEmptyWhenProductsIsNotAnArray()
    {
        using var handler = new RecordingHandler((_, _) =>
            Task.FromResult(Json(HttpStatusCode.OK, """{"products":null}""")));
        using var client = new PcStoreClient(new HttpClient(handler));

        var candidates = await client.SearchGogAsync("Unknown title");

        Assert.Empty(candidates);
    }

    [Fact]
    public async Task GetGogGameAsync_MapsMetadataAndArtwork()
    {
        using var handler = new RecordingHandler((request, _) =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal(
                "https://api.gog.com/products/1207664643?expand=description,screenshots",
                request.RequestUri!.AbsoluteUri);
            return Task.FromResult(Json(HttpStatusCode.OK,
                """
                {
                  "title":"The Witcher 3: Wild Hunt",
                  "developers":[{"name":"CD PROJEKT RED"}],
                  "publishers":[{"name":"CD PROJEKT"}],
                  "genres":[{"name":"RPG"},{"name":"Adventure"}],
                  "releaseDate":"2015-05-18",
                  "description":{"full":"Full description","lead":"Short description"},
                  "image":"https://cdn.example/cover.jpg",
                  "backgroundImage":"https://cdn.example/background.jpg",
                  "screenshots":{"items":[
                    {"image":"https://cdn.example/screenshot-1.jpg"},
                    {"image":"https://cdn.example/screenshot-2.jpg"}
                  ]}
                }
                """));
        });
        using var client = new PcStoreClient(new HttpClient(handler));

        var game = await client.GetGogGameAsync("1207664643");

        Assert.NotNull(game);
        Assert.Equal("1207664643", game.Id);
        Assert.Equal("The Witcher 3: Wild Hunt", game.Name);
        Assert.Equal("Full description", game.Description);
        Assert.Equal("CD PROJEKT RED", game.Developer);
        Assert.Equal("CD PROJEKT", game.Publisher);
        Assert.Equal("2015-05-18", game.ReleaseDate);
        Assert.Equal("RPG, Adventure", game.Genre);
        Assert.Equal("https://cdn.example/cover.jpg", game.MediaUrls["image"]);
        Assert.Equal("https://cdn.example/background.jpg", game.MediaUrls["fanart"]);
        Assert.Equal("https://cdn.example/screenshot-1.jpg", game.MediaUrls["screenshot"]);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task GetGogGameAsync_ReturnsNullWhenProductHasNoName()
    {
        using var handler = new RecordingHandler((_, _) =>
            Task.FromResult(Json(HttpStatusCode.OK, """{"id":123,"description":"No title"}""")));
        using var client = new PcStoreClient(new HttpClient(handler));

        var game = await client.GetGogGameAsync("123");

        Assert.Null(game);
    }

    [Fact]
    public async Task GetGogGameAsync_PropagatesHttpErrors()
    {
        using var handler = new RecordingHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)));
        using var client = new PcStoreClient(new HttpClient(handler));

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.GetGogGameAsync("missing-product"));

        Assert.Equal(HttpStatusCode.NotFound, exception.StatusCode);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task SearchGogAsync_PropagatesCancellation()
    {
        using var handler = new RecordingHandler((_, cancellationToken) =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Json(HttpStatusCode.OK, """{"products":[]}"""));
        });
        using var client = new PcStoreClient(new HttpClient(handler));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.SearchGogAsync("Example", cancellation.Token));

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
