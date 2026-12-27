using System.Net;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class IgdbClientTests
{
    [Fact]
    public async Task SearchGamesAsync_MapsGameFieldsAndFiltersByPlatformAliases()
    {
        using var handler = new StubHttpMessageHandler(async (request, _) =>
        {
            var uri = request.RequestUri!;
            if (uri.AbsoluteUri.StartsWith("https://id.twitch.tv/oauth2/token", StringComparison.Ordinal))
            {
                Assert.Equal(HttpMethod.Post, request.Method);
                var form = await request.Content!.ReadAsStringAsync();
                Assert.Contains("client_id=test-client", form);
                Assert.Contains("client_secret=test-secret", form);
                Assert.Contains("grant_type=client_credentials", form);
                return JsonResponse("""{"access_token":"test-access-token","expires_in":3600}""");
            }

            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("test-client", Assert.Single(request.Headers.GetValues("Client-ID")));
            Assert.Equal("Bearer test-access-token", Assert.Single(request.Headers.GetValues("Authorization")));
            var query = await request.Content!.ReadAsStringAsync();

            if (uri.AbsolutePath.EndsWith("/platforms", StringComparison.Ordinal))
            {
                Assert.Contains("fields id,name; limit 500;", query);
                return JsonResponse("""[{"id":18,"name":"Nintendo Entertainment System"}]""");
            }

            Assert.EndsWith("/games", uri.AbsolutePath);
            Assert.Contains("search \"Test Game\";", query);
            Assert.Contains("where version_parent = null & platforms = 18;", query);
            Assert.Contains("limit 25;", query);
            return JsonResponse(
                """
                [
                  {
                    "id": 100,
                    "name": "Test Game",
                    "summary": "A short summary",
                    "storyline": "A longer storyline",
                    "first_release_date": 946684800,
                    "rating": 85.5,
                    "genres": [{"name": "Action"}],
                    "platforms": [
                      {"id": 18, "name": "Nintendo Entertainment System"},
                      {"id": 130, "name": "Nintendo Switch"}
                    ],
                    "release_dates": [{"date": 978307200, "platform": 18}],
                    "cover": {"image_id": "cover-id"},
                    "screenshots": [{"image_id": "screenshot-id"}],
                    "artworks": [{"image_id": "artwork-id"}],
                    "alternative_names": [{"name": "Alternate Title"}, {"name": "ALTERNATE TITLE"}],
                    "involved_companies": [
                      {"company": {"name": "Developer Co"}, "developer": true, "publisher": false},
                      {"company": {"name": "Publisher Co"}, "developer": false, "publisher": true}
                    ]
                  },
                  {
                    "id": 101,
                    "name": "Switch Only Game",
                    "platforms": [{"id": 130, "name": "Nintendo Switch"}]
                  }
                ]
                """);
        });
        using var http = new HttpClient(handler);
        using var client = new IgdbClient(CreateSettings(), http);

        var games = await client.SearchGamesAsync("Test Game", "fc");

        var game = Assert.Single(games);
        Assert.Equal("100", game.Id);
        Assert.Equal("Test Game", game.Name);
        Assert.Equal("A short summary" + Environment.NewLine + Environment.NewLine + "Data by IGDB.com", game.Summary);
        Assert.Equal("2001-01-01", game.ReleaseDate);
        Assert.Equal("Action", game.Genres);
        Assert.Equal("Developer Co", game.Developers);
        Assert.Equal("Publisher Co", game.Publishers);
        Assert.Equal("0.9", game.Rating);
        Assert.Contains("Nintendo Entertainment System", game.Platforms);
        Assert.Contains("Nintendo Switch", game.Platforms);
        Assert.Equal("2001-01-01", game.PlatformReleaseDates["Nintendo Entertainment System"]);
        Assert.Equal("https://images.igdb.com/igdb/image/upload/t_cover_big/cover-id.jpg", game.MediaUrls["image"]);
        Assert.Equal("https://images.igdb.com/igdb/image/upload/t_screenshot_huge/screenshot-id.jpg", game.MediaUrls["screenshot"]);
        Assert.Equal("https://images.igdb.com/igdb/image/upload/t_1080p/artwork-id.jpg", game.MediaUrls["fanart"]);
        Assert.Equal(new[] { "Alternate Title" }, game.AlternateNames);
        Assert.InRange(handler.RequestCount, 2, 3);
    }

    [Fact]
    public async Task SearchGamesAsync_WithoutPlatformSkipsPlatformLookupAndFilter()
    {
        using var handler = new StubHttpMessageHandler(async (request, _) =>
        {
            if (request.RequestUri!.AbsoluteUri.StartsWith("https://id.twitch.tv/oauth2/token", StringComparison.Ordinal))
                return JsonResponse("""{"access_token":"unfiltered-token","expires_in":3600}""");

            var query = await request.Content!.ReadAsStringAsync();
            Assert.Contains("search \"Any Platform Game\";", query);
            Assert.Contains("where version_parent = null;", query);
            Assert.DoesNotContain("platforms =", query);
            return JsonResponse(
                """[{"id":200,"name":"Any Platform Game","platforms":[{"id":18,"name":"Nintendo Entertainment System"}]}]""");
        });
        using var client = new IgdbClient(CreateSettings(), new HttpClient(handler));

        var games = await client.SearchGamesAsync("Any Platform Game", "");

        Assert.Equal("200", Assert.Single(games).Id);
        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task GetGameByIdAsync_RequestsOnlyTheSelectedGameId()
    {
        using var handler = new StubHttpMessageHandler(async (request, _) =>
        {
            if (request.RequestUri!.AbsoluteUri.StartsWith("https://id.twitch.tv/oauth2/token", StringComparison.Ordinal))
                return JsonResponse("""{"access_token":"selected-id-token","expires_in":3600}""");

            var query = await request.Content!.ReadAsStringAsync();
            Assert.Contains("where id = 100;", query);
            Assert.Contains("limit 1;", query);
            Assert.DoesNotContain("search ", query);
            return JsonResponse(
                """
                [{
                  "id":100,
                  "name":"Selected IGDB Game",
                  "summary":"Authoritative summary",
                  "platforms":[{"id":18,"name":"Nintendo Entertainment System"}]
                }]
                """);
        });
        using var client = new IgdbClient(CreateSettings(), new HttpClient(handler));

        var game = await client.GetGameByIdAsync("100");

        Assert.NotNull(game);
        Assert.Equal("100", game.Id);
        Assert.Equal("Selected IGDB Game", game.Name);
        Assert.Equal("Authoritative summary" + Environment.NewLine + Environment.NewLine + "Data by IGDB.com", game.Summary);
        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task GetGameByIdAsync_RejectsInvalidIdBeforeNetworkRequest()
    {
        using var handler = new StubHttpMessageHandler();
        using var client = new IgdbClient(CreateSettings(), new HttpClient(handler));

        await Assert.ThrowsAsync<ArgumentException>(() => client.GetGameByIdAsync("not-an-id"));

        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public async Task SearchGamesAsync_RejectsUnknownPlatformBeforeNetworkRequest()
    {
        using var handler = new StubHttpMessageHandler();
        using var client = new IgdbClient(CreateSettings(), new HttpClient(handler));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.SearchGamesAsync("Test Game", "unknown-platform"));

        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public async Task SearchGamesAsync_RejectsBlankSearchNameBeforeNetworkRequest()
    {
        using var handler = new StubHttpMessageHandler();
        using var client = new IgdbClient(CreateSettings(), new HttpClient(handler));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            client.SearchGamesAsync("  ", "fc"));

        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public async Task TestConnectionAsync_UsesClientCredentialsAndGamesEndpoint()
    {
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            if (request.RequestUri!.AbsoluteUri.StartsWith("https://id.twitch.tv/oauth2/token", StringComparison.Ordinal))
                return Task.FromResult(JsonResponse("""{"access_token":"connection-token","expires_in":3600}"""));

            Assert.Equal("test-client", Assert.Single(request.Headers.GetValues("Client-ID")));
            Assert.Equal("Bearer connection-token", Assert.Single(request.Headers.GetValues("Authorization")));
            Assert.EndsWith("/games", request.RequestUri.AbsolutePath);
            return Task.FromResult(JsonResponse("[]"));
        });
        using var client = new IgdbClient(CreateSettings(), new HttpClient(handler));

        var result = await client.TestConnectionAsync();

        Assert.False(string.IsNullOrWhiteSpace(result));
        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task TestConnectionAsync_PropagatesTokenEndpointStatusCode()
    {
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            Assert.StartsWith("https://id.twitch.tv/oauth2/token", request.RequestUri!.AbsoluteUri);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                Content = new StringContent("invalid client credentials")
            });
        });
        using var client = new IgdbClient(CreateSettings(), new HttpClient(handler));

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => client.TestConnectionAsync());

        Assert.Equal(HttpStatusCode.Unauthorized, error.StatusCode);
        Assert.Equal(1, handler.RequestCount);
    }


    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task SearchGamesAsync_PropagatesApiErrorStatusCode(HttpStatusCode statusCode)
    {
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            var uri = request.RequestUri!;
            if (uri.AbsoluteUri.StartsWith("https://id.twitch.tv/oauth2/token", StringComparison.Ordinal))
                return Task.FromResult(JsonResponse("""{"access_token":"api-error-token","expires_in":3600}"""));

            if (uri.AbsolutePath.EndsWith("/platforms", StringComparison.Ordinal))
                return Task.FromResult(JsonResponse("""[{"id":18,"name":"Nintendo Entertainment System"}]"""));

            return Task.FromResult(new HttpResponseMessage(statusCode)
            {
                Content = new StringContent("IGDB API error")
            });
        });
        using var client = new IgdbClient(CreateSettings(), new HttpClient(handler));

        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.SearchGamesAsync("Test Game", "fc"));

        Assert.Equal(statusCode, error.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
        Assert.InRange(handler.RequestCount, 2, 3);
    }

    [Fact]
    public async Task TestConnectionAsync_RejectsMalformedTokenResponseBeforeApiRequest()
    {
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(JsonResponse("""{"expires_in":3600}""")));
        using var client = new IgdbClient(CreateSettings(), new HttpClient(handler));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.TestConnectionAsync());

        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task SearchGamesAsync_PropagatesCancellationBeforeNetworkRequest()
    {
        using var handler = new StubHttpMessageHandler();
        using var client = new IgdbClient(CreateSettings(), new HttpClient(handler));
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.SearchGamesAsync("Test Game", "fc", cancellation.Token));

        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public void Constructor_RejectsMissingClientCredentials()
    {
        using var handler = new StubHttpMessageHandler();
        using var http = new HttpClient(handler);

        Assert.Throws<InvalidOperationException>(() => new IgdbClient(new AppSettings(), http));
        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public async Task Dispose_DoesNotDisposeInjectedHttpClient()
    {
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(JsonResponse("""{"access_token":"dispose-token","expires_in":3600}""")));
        using var http = new HttpClient(handler);
        var client = new IgdbClient(CreateSettings(), http);

        client.Dispose();

        using var response = await http.GetAsync("https://example.test/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, handler.RequestCount);
    }

    private static AppSettings CreateSettings() => new()
    {
        ApiCredentials = new Dictionary<string, string>
        {
            ["IGDB.ClientId"] = "test-client",
            ["IGDB.ClientSecret"] = "test-secret"
        }
    };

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
                ?? Task.FromResult(JsonResponse("""{"access_token":"stub-token","expires_in":3600}"""));
        }
    }
}
