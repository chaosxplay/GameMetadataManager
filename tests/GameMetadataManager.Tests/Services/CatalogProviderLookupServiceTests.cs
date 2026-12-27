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

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responseFactory)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            responseFactory(request, cancellationToken);
    }
}
