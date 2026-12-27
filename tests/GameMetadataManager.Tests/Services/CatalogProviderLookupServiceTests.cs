using System.Net;
using System.Text;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class CatalogProviderLookupServiceTests
{
    [Fact]
    public async Task LookupArcadeDbAsync_UsesSelectedRomSetIdInsteadOfManualSearchText()
    {
        var selectedRomSet = "gmmmanual" + Guid.NewGuid().ToString("N");
        var cachePath = Path.Combine(AppPaths.ConfDirectory, "Cache", "ArcadeDB",
            "query_mame-" + selectedRomSet + ".json");
        Uri? requestedUri = null;
        var requestCount = 0;
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            requestCount++;
            requestedUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    "{\"result\":[{\"game_name\":\"" + selectedRomSet +
                    "\",\"short_title\":\"Metal Slug\",\"history\":\"Selected ROM set\"}]}",
                    Encoding.UTF8, "application/json")
            });
        });
        using var client = new ArcadeDbClient(new HttpClient(handler));
        var service = new CatalogProviderLookupService(
            new ProviderCandidateMatchingService(_ => { }, (_, _) => null));

        try
        {
            var result = await service.LookupArcadeDbAsync(
                new GameMetadata
                {
                    Name = "Metal Slug",
                    FileName = "mslug.zip",
                    RomPath = "mslug.zip",
                    PlatformId = "arcade"
                },
                "arcade", "Metal Slug", hasManualSearchTerm: true,
                selectedRomSet, new AppSettings(), client, _ => { }, CancellationToken.None);

            Assert.NotNull(result);
            Assert.Equal(1, requestCount);
            Assert.NotNull(requestedUri);
            Assert.Contains("game_name=" + selectedRomSet, requestedUri!.Query);
            Assert.DoesNotContain("game_name=Metal%20Slug", requestedUri.Query);
        }
        finally
        {
            if (File.Exists(cachePath)) File.Delete(cachePath);
        }
    }

    [Fact]
    public async Task LookupIgdbAsync_UsesSelectedGameIdWithoutRepeatingTitleSearch()
    {
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            if (request.RequestUri!.AbsoluteUri.StartsWith("https://id.twitch.tv/oauth2/token", StringComparison.Ordinal))
                return Task.FromResult(JsonResponse("""{"access_token":"test-token","expires_in":3600}"""));

            Assert.EndsWith("/games", request.RequestUri!.AbsolutePath);
            return Task.FromResult(JsonResponse(
                """
                [{
                  "id":100,
                  "name":"Selected IGDB Game",
                  "summary":"Selected detail",
                  "platforms":[{"id":18,"name":"Nintendo Entertainment System"}]
                }]
                """));
        });
        using var client = new IgdbClient(new AppSettings
        {
            ApiCredentials = new Dictionary<string, string>
            {
                ["IGDB.ClientId"] = "test-client",
                ["IGDB.ClientSecret"] = "test-secret"
            }
        }, new HttpClient(handler));
        var service = new CatalogProviderLookupService(
            new ProviderCandidateMatchingService(_ => { }, (_, _) => null));

        var result = await service.LookupIgdbAsync(
            new GameMetadata { Name = "Original", FileName = "original.nes", RomPath = "original.nes" },
            "Unrelated search phrase", "fc", client, selectedGameId: "100",
            (_, _, _, _, _) => throw new InvalidOperationException("A confirmed candidate must not be searched again."),
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("Selected IGDB Game", result.Name);
        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task LookupMobyGamesAsync_UsesSelectedGameIdWithoutRepeatingTitleSearch()
    {
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            var query = Uri.UnescapeDataString(request.RequestUri!.Query);
            if (request.RequestUri!.AbsolutePath.EndsWith("/platforms", StringComparison.Ordinal))
                return Task.FromResult(JsonResponse(
                    """{"platforms":[{"platform_id":22,"platform_name":"NES"}]}"""));

            Assert.Contains("id=123", query);
            Assert.DoesNotContain("title=", query);
            return Task.FromResult(JsonResponse(
                """
                {
                  "games":[{
                    "game_id":123,
                    "title":"Selected MobyGames Game",
                    "description":"Selected detail",
                    "platforms":[{"platform_id":22,"name":"NES","release_date":"1991-02-03"}]
                  }]
                }
                """));
        });
        using var client = new MobyGamesClient(new AppSettings
        {
            ApiCredentials = new Dictionary<string, string> { ["MobyGames.ApiKey"] = "test-api-key" }
        }, new HttpClient(handler));
        var service = new CatalogProviderLookupService(
            new ProviderCandidateMatchingService(_ => { }, (_, _) => null));

        var result = await service.LookupMobyGamesAsync(
            new GameMetadata { Name = "Original", FileName = "original.nes", RomPath = "original.nes" },
            "Unrelated search phrase", "fc", client, selectedGameId: "123",
            (_, _, _, _, _) => throw new InvalidOperationException("A confirmed candidate must not be searched again."),
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("Selected MobyGames Game", result.Name);
        Assert.Equal(2, handler.RequestCount);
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
        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            return responseFactory(request, cancellationToken);
        }
    }
}
