using System.Net;
using System.Text;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class TheGamesDbClientTests
{
    [Fact]
    public async Task TestApiKeyAsync_ParsesAllowanceAndEncodesApiKey()
    {
        HttpRequestMessage? capturedRequest = null;
        using var client = CreateClient("test key&value", (request, _) =>
        {
            capturedRequest = request;
            return Task.FromResult(JsonResponse(
                """{"status":"Success","remaining_monthly_allowance":42,"extra_allowance":5}"""));
        });

        var result = await client.TestApiKeyAsync();

        Assert.False(string.IsNullOrWhiteSpace(result));
        Assert.NotNull(capturedRequest);
        Assert.Equal("/v1/API/Limit", capturedRequest!.RequestUri!.AbsolutePath);
        Assert.Contains("apikey=test%20key%26value", capturedRequest.RequestUri.Query);
    }

    [Fact]
    public async Task TestApiKeyAsync_HandlesExhaustedAllowance()
    {
        using var client = CreateClient("test-key", (_, _) =>
            Task.FromResult(JsonResponse(
                """{"status":"Success","remaining_monthly_allowance":0,"extra_allowance":0}""")));

        var result = await client.TestApiKeyAsync();

        Assert.False(string.IsNullOrWhiteSpace(result));
    }

    [Fact]
    public async Task TestApiKeyAsync_RejectsApiLevelFailure()
    {
        using var client = CreateClient("test-key", (_, _) =>
            Task.FromResult(JsonResponse(
                """{"status":"Error","remaining_monthly_allowance":0}""")));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => client.TestApiKeyAsync());
    }

    [Fact]
    public async Task TestApiKeyAsync_PropagatesRateLimitStatus()
    {
        using var client = CreateClient("test-key", (_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests)
            {
                Content = new StringContent("rate limited", Encoding.UTF8, "text/plain")
            }));

        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => client.TestApiKeyAsync());

        Assert.Equal(HttpStatusCode.TooManyRequests, exception.StatusCode);
    }

    [Fact]
    public async Task TestApiKeyAsync_RejectsMalformedJson()
    {
        using var client = CreateClient("test-key", (_, _) =>
            Task.FromResult(JsonResponse("""{"status":""")));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => client.TestApiKeyAsync());

        Assert.IsAssignableFrom<System.Text.Json.JsonException>(exception.InnerException);
    }

    [Fact]
    public async Task GetImagesAsync_MapsImageMetadataAndBuildsOriginalUrls()
    {
        HttpRequestMessage? capturedRequest = null;
        using var client = CreateClient("test-key", (request, _) =>
        {
            capturedRequest = request;
            return Task.FromResult(JsonResponse(
                """
                {
                  "status": "Success",
                  "data": {
                    "base_url": { "original": "https://cdn.example.test/original" },
                    "images": {
                      "123": [
                        {
                          "type": "boxart",
                          "side": "front",
                          "filename": "boxart/front.png",
                          "resolution": "600x900"
                        },
                        {
                          "type": "screenshot",
                          "side": "1",
                          "url": "https://cdn.example.test/screenshots/shot-1.png",
                          "resolution": "1920x1080"
                        },
                        {
                          "type": "fanart",
                          "filename": ""
                        }
                      ]
                    }
                  }
                }
                """));
        });

        var images = await client.GetImagesAsync("123");

        Assert.NotNull(capturedRequest);
        Assert.Equal("/v1/Games/Images", capturedRequest!.RequestUri!.AbsolutePath);
        Assert.Contains("games_id=123", capturedRequest.RequestUri.Query);
        Assert.Equal(2, images.Count);
        Assert.Equal("boxart", images[0].Type);
        Assert.Equal("front", images[0].Side);
        Assert.Equal("https://cdn.example.test/original/boxart/front.png", images[0].Url);
        Assert.Equal("600x900", images[0].Resolution);
        Assert.Equal("screenshot", images[1].Type);
        Assert.Equal("https://cdn.example.test/screenshots/shot-1.png", images[1].Url);
    }

    [Fact]
    public void MapImages_UsesCurrentApiTypesAndIgnoresLegacyWheelAndMarqueeNames()
    {
        var mapped = TheGamesDbResultMapper.MapImages(
        [
            new TheGamesDbImage("clearlogo", "", "https://cdn.example/logo.png", "", "logo.png"),
            new TheGamesDbImage("banner", "", "https://cdn.example/banner.png", "", "banner.png"),
            new TheGamesDbImage("fanart", "", "https://cdn.example/fanart.jpg", "", "fanart.jpg"),
            new TheGamesDbImage("wheel", "", "https://cdn.example/wheel.png", "", "wheel.png"),
            new TheGamesDbImage("marquee", "", "https://cdn.example/marquee.png", "", "marquee.png")
        ]);

        Assert.Equal(
            new[] { "banner", "fanart", "logo" },
            mapped.Keys.OrderBy(key => key, StringComparer.Ordinal));
        Assert.Equal("https://cdn.example/logo.png", mapped["logo"]);
        Assert.Equal("https://cdn.example/banner.png", mapped["banner"]);
        Assert.Equal("https://cdn.example/fanart.jpg", mapped["fanart"]);
        Assert.DoesNotContain("wheel", mapped.Keys);
        Assert.DoesNotContain("marquee", mapped.Keys);
    }

    [Fact]
    public async Task GetImagesAsync_ReturnsEmptyWhenImageCollectionIsMissing()
    {
        using var client = CreateClient("test-key", (_, _) =>
            Task.FromResult(JsonResponse(
                """{"status":"Success","data":{"images":[]}}""")));

        var images = await client.GetImagesAsync("missing-images");

        Assert.Empty(images);
    }


    [Fact]
    public async Task SearchGamesAsync_UsesProviderPlatformMappingAndExcludesOtherPlatforms()
    {
        var requests = new List<Uri>();
        using var client = CreateClient("test-key", (request, _) =>
        {
            requests.Add(request.RequestUri!);
            if (request.RequestUri!.AbsolutePath == "/v1/Platforms")
                return Task.FromResult(JsonResponse(
                    """{"status":"Success","data":{"platforms":[{"id":"7","name":"Nintendo Entertainment System"},{"id":"999","name":"Unrelated Platform"}]}}"""));

            return Task.FromResult(JsonResponse(
                """
                {
                  "status":"Success",
                  "data":{"games":[
                    {"id":"20","game_title":"Zeta Game","platform":{"id":"999"}},
                    {"id":"10","game_title":"Alpha Game","platform":{"id":"7"}},
                    {"id":"30","game_title":"Beta Game","platform":{"id":"7"}}
                  ]}
                }
                """));
        });

        var games = await client.SearchGamesAsync("  Mario  ", "fc");

        Assert.Equal(2, requests.Count);
        Assert.Equal("/v1/Platforms", requests[0].AbsolutePath);
        Assert.Equal("/v1.1/Games/ByGameName", requests[1].AbsolutePath);
        Assert.Contains("filter%5Bplatform%5D=7", requests[1].Query);
        Assert.Contains("name=Mario", requests[1].Query);
        Assert.DoesNotContain("mode=natural", requests[1].Query);
        Assert.Equal(new[] { "10", "30" }, games.Select(game => game.Id));
        Assert.All(games, game => Assert.Equal("7", game.PlatformId));
    }

    [Fact]
    public async Task SearchGamesAsync_WithoutPlatformOmitsPlatformFilter()
    {
        HttpRequestMessage? capturedRequest = null;
        using var client = CreateClient("test-key", (request, _) =>
        {
            capturedRequest = request;
            return Task.FromResult(JsonResponse(
                """
                {
                  "status":"Success",
                  "data":{"games":[
                    {"id":"10","game_title":"Unfiltered Game","platform":{"id":"7"}}
                  ]}
                }
                """));
        });

        var games = await client.SearchGamesAsync("Unfiltered Game", "");

        var game = Assert.Single(games);
        Assert.Equal("10", game.Id);
        Assert.NotNull(capturedRequest);
        Assert.Equal("/v1.1/Games/ByGameName", capturedRequest!.RequestUri!.AbsolutePath);
        Assert.DoesNotContain("filter%5Bplatform%5D", capturedRequest.RequestUri.Query);
        Assert.DoesNotContain("/v1/Platforms", capturedRequest.RequestUri.AbsolutePath);
    }

    [Fact]
    public async Task GetGameAsync_MapsDetailsAndResolvesLookupNames()
    {
        var requestedPaths = new List<string>();
        using var client = CreateClient("test-key", (request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            requestedPaths.Add(path);
            var json = path switch
            {
                "/v1/Games/ByGameID" =>
                    """
                    {"status":"Success","data":{"games":{"123":{
                      "id":"123","game_title":"Example Game","overview":"Game overview",
                      "release_date":"1992-04-01","players":"2","rating":"E",
                      "platform":{"id":"7"},"developers":["dev-1"],"publishers":["pub-1"],
                      "genres":["genre-1"],"region_id":"region-1","country_id":"country-1",
                      "alternates":["Alternate Name"]
                    }}}}
                    """,
                "/v1/Developers" => """{"status":"Success","data":{"developers":{"dev-1":{"name":"Studio One"}}}}""",
                "/v1/Publishers" => """{"status":"Success","data":{"publishers":{"pub-1":{"name":"Publisher One"}}}}""",
                "/v1/Genres" => """{"status":"Success","data":{"genres":{"genre-1":{"name":"Action"}}}}""",
                "/v1/Regions" => """{"status":"Success","data":{"regions":{"region-1":{"name":"North America"}}}}""",
                "/v1/Countries" => """{"status":"Success","data":{"countries":{"country-1":{"name":"United States"}}}}""",
                _ => throw new InvalidOperationException("Unexpected TheGamesDB endpoint: " + path)
            };
            return Task.FromResult(JsonResponse(json));
        });

        var game = await client.GetGameAsync("123");

        Assert.NotNull(game);
        Assert.Equal("123", game.Id);
        Assert.Equal("Example Game", game.Title);
        Assert.Equal("Game overview", game.Overview);
        Assert.Equal("1992-04-01", game.ReleaseDate);
        Assert.Equal("2", game.Players);
        Assert.Equal("7", game.PlatformId);
        Assert.Equal(new[] { "Alternate Name" }, game.AlternateTitles);
        Assert.Equal("Studio One", game.DeveloperIds);
        Assert.Equal("Publisher One", game.PublisherIds);
        Assert.Equal("Action", game.GenreIds);
        Assert.Equal("North America / United States", game.CountryVersion);
        Assert.Equal("", game.LanguageVersion);
        Assert.Equal(new[]
        {
            "/v1/Games/ByGameID", "/v1/Developers", "/v1/Publishers",
            "/v1/Genres", "/v1/Regions", "/v1/Countries"
        }, requestedPaths);
    }

    [Fact]
    public async Task GetGameAsync_CanLoadSelectedIdWithoutOptionalNameEnrichment()
    {
        var requestedPaths = new List<string>();
        using var client = CreateClient("test-key", (request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            requestedPaths.Add(path);
            if (path != "/v1/Games/ByGameID")
                throw new InvalidOperationException("Unexpected lookup enrichment request: " + path);

            return Task.FromResult(JsonResponse(
                """
                {"status":"Success","data":{"games":{"987":{
                  "id":"987","game_title":"Selected Game","overview":"Authoritative details",
                  "platform":{"id":"7"},"developers":["dev-1"],"publishers":["pub-1"],
                  "genres":["genre-1"]
                }}}}
                """));
        });

        var game = await client.GetGameAsync("987", resolveNames: false);

        Assert.NotNull(game);
        Assert.Equal("987", game.Id);
        Assert.Equal("Selected Game", game.Title);
        Assert.Equal("Authoritative details", game.Overview);
        Assert.Equal(new[] { "/v1/Games/ByGameID" }, requestedPaths);
    }

    [Fact]
    public async Task SearchGamesAsync_RejectsBlankSearchNameWithoutRequest()
    {
        var requestCount = 0;
        using var client = CreateClient("test-key", (_, _) =>
        {
            requestCount++;
            return Task.FromResult(JsonResponse("""{"status":"Success"}"""));
        });

        await Assert.ThrowsAsync<ArgumentException>(
            () => client.SearchGamesAsync("  ", "fc"));

        Assert.Equal(0, requestCount);
    }

    [Fact]
    public async Task SearchGamesAsync_PropagatesCancellationBeforePlatformRequest()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var requestCount = 0;
        using var client = CreateClient("test-key", (_, _) =>
        {
            requestCount++;
            return Task.FromResult(JsonResponse("""{"status":"Success"}"""));
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.SearchGamesAsync("Example Game", "fc", cancellation.Token));

        Assert.Equal(0, requestCount);
    }

    private static TheGamesDbClient CreateClient(
        string apiKey,
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responseFactory)
    {
        var handler = new StubHttpMessageHandler(responseFactory);
        return new TheGamesDbClient(new HttpClient(handler), apiKey);
    }

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responseFactory)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            responseFactory(request, cancellationToken);
    }
}
