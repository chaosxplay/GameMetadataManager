using System.Net;
using System.Text;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class TheGamesDbLookupServiceTests
{
    [Fact]
    public async Task LookupAsync_UsesConfirmedGameIdWithoutRepeatingTitleSearch()
    {
        var requestedPaths = new List<string>();
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            requestedPaths.Add(request.RequestUri!.AbsolutePath);
            Assert.Contains("id=987", request.RequestUri.Query);
            return Task.FromResult(JsonResponse(
                """
                {
                  "status":"Success",
                  "data":{"games":{"987":{
                    "id":"987",
                    "game_title":"Selected TheGamesDB Game",
                    "overview":"Authoritative detail",
                    "platform":{"id":"7"}
                  }}}
                }
                """));
        });
        var settings = new AppSettings
        {
            ApiCredentials = new Dictionary<string, string>
            {
                ["TheGamesDB.ApiKey"] = "test-api-key"
            },
            SourceDataCategories = new Dictionary<string, List<string>>
            {
                ["TheGamesDB"] = []
            },
            SourceMediaCategories = new Dictionary<string, List<string>>
            {
                ["TheGamesDB"] = []
            }
        };
        using var client = new TheGamesDbClient(new HttpClient(handler), "test-api-key");
        var service = new TheGamesDbLookupService(new TheGamesDbCandidateSearchService(_ => { }));

        var result = await service.LookupAsync(
            new GameMetadata { Name = "Original", FileName = "original.nes", RomPath = "original.nes" },
            "Unrelated search phrase", "fc", settings, client,
            includeAllCandidates: true, selectedGameId: "987",
            (_, _, _, _, _) => throw new InvalidOperationException("A confirmed candidate must not be searched again."),
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("Selected TheGamesDB Game", result.Name);
        Assert.Equal("Authoritative detail" + Environment.NewLine + Environment.NewLine +
            "Data from TheGamesDB.net.", result.Description);
        Assert.Equal(new[] { "/v1/Games/ByGameID" }, requestedPaths);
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
