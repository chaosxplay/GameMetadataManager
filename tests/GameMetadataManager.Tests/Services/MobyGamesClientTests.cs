using System.Net;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class MobyGamesClientTests
{
    [Fact]
    public async Task SearchAndGetGameAsync_MapPlatformFilteredMetadataAndArtwork()
    {
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            var uri = request.RequestUri!;
            Assert.Equal(HttpMethod.Get, request.Method);
            var query = Uri.UnescapeDataString(uri.Query);

            Assert.Contains("api_key=test-api-key", query);
            if (uri.AbsolutePath.EndsWith("/platforms", StringComparison.Ordinal))
                return Task.FromResult(JsonResponse(
                    """
                    {
                      "platforms": [
                        {"platform_id": 22, "platform_name": "NES"},
                        {"platform_id": 7, "platform_name": "PlayStation 2"}
                      ]
                    }
                    """));

            if (query.Contains("title=Test Game", StringComparison.Ordinal))
            {
                Assert.Contains("fuzzy=true", query);
                Assert.Contains("include=platforms,release_date", query);
                Assert.Contains("limit=100", query);
                Assert.Contains("platform=22", query);
                return Task.FromResult(JsonResponse(
                    """
                    {
                      "games": [
                        {
                          "game_id": 123,
                          "title": "NES Game",
                          "platforms": [
                            {"platform_id": 22, "name": "NES", "release_date": "1990-01-01"},
                            {"platform_id": 7, "name": "PlayStation 2", "release_date": "2000-01-01"}
                          ]
                        },
                        {
                          "game_id": 999,
                          "title": "PlayStation Only Game",
                          "platforms": [{"platform_id": 7, "name": "PlayStation 2"}]
                        }
                      ]
                    }
                    """));
            }

            Assert.Contains("id=123", query);
            Assert.Contains("include=covers,description,developers,genres,publishers,release_date,screenshots,title", query);
            return Task.FromResult(JsonResponse(
                """
                {
                  "games": [
                    {
                      "game_id": 123,
                      "title": "NES Game",
                      "description": "<p>A &amp; great game&nbsp;</p>",
                      "developers": [{"name": "Developer Co"}],
                      "publishers": [
                        {"name": "Publisher Co", "platforms": ["NES"]},
                        {"name": "Other Publisher", "platforms": ["SNES"]}
                      ],
                      "genres": [
                        {"category_id": 1, "name": "Action"},
                        {"category_id": 4, "name": "Adventure"},
                        {"category_id": 2, "name": "Ignored Genre"}
                      ],
                      "release_date": "1989-01-01",
                      "platforms": [
                        {"platform_id": 22, "name": "NES", "release_date": "1991-05-06"}
                      ]
                    }
                  ],
                  "covers": [
                    {
                      "platforms": [{"id": 22}],
                      "images": [
                        {"type": {"id": 1}, "image_url": "http://images.example.test/cover.jpg"},
                        {"type": {"id": 2}, "image_url": "http://images.example.test/alternate.jpg"}
                      ]
                    }
                  ],
                  "screenshots": [
                    {
                      "platform_id": 22,
                      "images": [{"image_url": "http://images.example.test/screenshot.jpg"}]
                    }
                  ]
                }
                """));
        });
        using var http = new HttpClient(handler);
        using var client = new MobyGamesClient(CreateSettings(), http);

        var searchResults = await client.SearchGamesAsync("Test Game", "fc");

        var searchGame = Assert.Single(searchResults);
        Assert.Equal("123", searchGame.Id);
        Assert.Equal("NES Game", searchGame.Title);
        var searchPlatform = Assert.Single(searchGame.Platforms);
        Assert.Equal("22", searchPlatform.Id);
        Assert.Equal("NES", searchPlatform.Name);
        Assert.Equal("1990-01-01", searchPlatform.ReleaseDate);

        var detail = await client.GetGameAsync("123", "22", "NES");

        Assert.NotNull(detail);
        Assert.Equal("123", detail.Id);
        Assert.Equal("NES Game", detail.Title);
        Assert.Equal("A & great game" + Environment.NewLine + Environment.NewLine + "Data by MobyGames.com", detail.Description);
        Assert.Equal("Developer Co", detail.Developer);
        Assert.Equal("Publisher Co", detail.Publisher);
        Assert.Equal("Action, Adventure", detail.Genre);
        Assert.Equal("1991-05-06", detail.ReleaseDate);
        Assert.Equal("", detail.Rating);
        Assert.Equal("", detail.Players);
        Assert.Equal("https://images.example.test/cover.jpg", detail.MediaUrls["image"]);
        Assert.Equal("https://images.example.test/screenshot.jpg", detail.MediaUrls["screenshot"]);
        Assert.Equal(3, handler.RequestCount);
    }

    [Fact]
    public async Task SearchGamesAsync_WithoutPlatformOmitsPlatformQueryAndReturnsAllMatches()
    {
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            var query = Uri.UnescapeDataString(request.RequestUri!.Query);
            Assert.Contains("title=Any Platform Game", query);
            Assert.DoesNotContain("platform=", query);
            return Task.FromResult(JsonResponse(
                """
                {
                  "games": [
                    {"game_id": 401,"title":"Game One","platforms":[{"platform_id":22,"name":"NES"}]},
                    {"game_id": 402,"title":"Game Two","platforms":[{"platform_id":7,"name":"PlayStation 2"}]}
                  ]
                }
                """));
        });
        using var client = new MobyGamesClient(CreateSettings(), new HttpClient(handler));

        var games = await client.SearchGamesAsync("Any Platform Game", "");

        Assert.Equal(new[] { "401", "402" }, games.Select(game => game.Id));
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task GetGameByIdAsync_UsesSelectedIdWithoutRepeatingTitleSearch()
    {
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            var uri = request.RequestUri!;
            var query = Uri.UnescapeDataString(uri.Query);
            if (uri.AbsolutePath.EndsWith("/platforms", StringComparison.Ordinal))
                return Task.FromResult(JsonResponse(
                    """{"platforms":[{"platform_id":22,"platform_name":"NES"}]}"""));

            Assert.Contains("id=123", query);
            Assert.DoesNotContain("title=", query);
            return Task.FromResult(JsonResponse(
                """
                {
                  "games":[{
                    "game_id":123,
                    "title":"Selected MobyGames Record",
                    "description":"Selected detail",
                    "platforms":[{"platform_id":22,"name":"NES","release_date":"1991-02-03"}]
                  }]
                }
                """));
        });
        using var client = new MobyGamesClient(CreateSettings(), new HttpClient(handler));

        var detail = await client.GetGameByIdAsync("123", "fc");

        Assert.NotNull(detail);
        Assert.Equal("123", detail.Id);
        Assert.Equal("Selected MobyGames Record", detail.Title);
        Assert.Equal("1991-02-03", detail.ReleaseDate);
        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task SearchGamesAsync_ResolvesUnmappedGmmPlatformFromLiveMobyGamesCatalogue()
    {
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            var uri = request.RequestUri!;
            var query = Uri.UnescapeDataString(uri.Query);
            Assert.Contains("api_key=test-api-key", query);

            if (uri.AbsolutePath.EndsWith("/platforms", StringComparison.Ordinal))
                return Task.FromResult(JsonResponse(
                    """
                    {
                      "platforms": [
                        {"platform_id": 202, "platform_name": "PlayStation Minis"}
                      ]
                    }
                    """));

            Assert.Contains("title=Test Game", query);
            Assert.Contains("platform=202", query);
            return Task.FromResult(JsonResponse(
                """
                {
                  "games": [
                    {
                      "game_id": 321,
                      "title": "Test Game",
                      "platforms": [
                        {"platform_id": 202, "name": "PlayStation Minis"}
                      ]
                    }
                  ]
                }
                """));
        });
        using var client = new MobyGamesClient(CreateSettings(), new HttpClient(handler));

        var results = await client.SearchGamesAsync("Test Game", "pspminis");

        var game = Assert.Single(results);
        Assert.Equal("321", game.Id);
        Assert.Equal("202", Assert.Single(game.Platforms).Id);
        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task TestConnectionAsync_UsesPacManProbeAndReportsAvailableWhenGamesArrayIsReturned()
    {
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("api.mobygames.com", request.RequestUri!.Host);
            var query = Uri.UnescapeDataString(request.RequestUri.Query);
            Assert.Contains("api_key=test-api-key", query);
            Assert.Contains("title=Pac-Man", query);
            Assert.Contains("fuzzy=true", query);
            Assert.Contains("include=platforms,release_date", query);
            Assert.Contains("limit=1", query);
            return Task.FromResult(JsonResponse("""{"games":[]}"""));
        });
        using var client = new MobyGamesClient(CreateSettings(), new HttpClient(handler));

        var result = await client.TestConnectionAsync();

        Assert.False(string.IsNullOrWhiteSpace(result));
        Assert.Equal(1, handler.RequestCount);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task SearchGamesAsync_PropagatesApiErrorStatusCode(HttpStatusCode statusCode)
    {
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(statusCode)
            {
                Content = new StringContent("MobyGames provider error")
            }));
        using var client = new MobyGamesClient(CreateSettings(), new HttpClient(handler));

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.SearchGamesAsync("Test Game", "fc"));

        Assert.Equal(statusCode, exception.StatusCode);
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task SearchGamesAsync_DoesNotFallBackToUnfilteredSearchWhenPlatformCannotBeResolved()
    {
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            Assert.EndsWith("/platforms", request.RequestUri!.AbsolutePath);
            return Task.FromResult(JsonResponse("""{"platforms":[]}"""));
        });
        using var client = new MobyGamesClient(CreateSettings(), new HttpClient(handler));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.SearchGamesAsync("Test Game", "arduboy"));

        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task SearchGamesAsync_PropagatesCancellationBeforeNetworkRequest()
    {
        using var handler = new StubHttpMessageHandler();
        using var client = new MobyGamesClient(CreateSettings(), new HttpClient(handler));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.SearchGamesAsync("Test Game", "fc", cancellation.Token));

        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public async Task SearchGamesAsync_RejectsBlankSearchNameBeforeNetworkRequest()
    {
        using var handler = new StubHttpMessageHandler();
        using var client = new MobyGamesClient(CreateSettings(), new HttpClient(handler));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            client.SearchGamesAsync("  ", "fc"));

        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public async Task SearchGamesAsync_RejectsUnknownPlatformBeforeNetworkRequest()
    {
        using var handler = new StubHttpMessageHandler();
        using var client = new MobyGamesClient(CreateSettings(), new HttpClient(handler));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.SearchGamesAsync("Test Game", "unknown-platform"));

        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public void Constructor_RejectsMissingApiKey()
    {
        using var handler = new StubHttpMessageHandler();
        using var http = new HttpClient(handler);

        Assert.Throws<InvalidOperationException>(() => new MobyGamesClient(new AppSettings(), http));
        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public async Task Dispose_DoesNotDisposeInjectedHttpClient()
    {
        using var handler = new StubHttpMessageHandler();
        using var http = new HttpClient(handler);
        var client = new MobyGamesClient(CreateSettings(), http);

        client.Dispose();

        using var response = await http.GetAsync("https://example.test/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, handler.RequestCount);
    }

    private static AppSettings CreateSettings() => new()
    {
        ApiCredentials = new Dictionary<string, string>
        {
            ["MobyGames.ApiKey"] = "test-api-key"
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
                ?? Task.FromResult(JsonResponse("{}"));
        }
    }
}
