using System.Net;
using System.Text;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class PcStoreLookupServiceTests
{
    [Fact]
    public async Task LookupAsync_UsesSelectedSteamAppIdWithoutRepeatingSearch()
    {
        Uri? requestedUri = null;
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            requestedUri = request.RequestUri;
            return Task.FromResult(JsonResponse(
                """
                {"123":{"success":true,"data":{
                  "name":"Selected Steam Game",
                  "short_description":"Steam detail",
                  "header_image":"https://cdn.example/steam.png"
                }}}
                """));
        });
        using var client = new PcStoreClient(new HttpClient(handler));
        var service = CreateService();

        var result = await service.LookupAsync(
            "Steam", NewGame(), "Unrelated search phrase", "pc",
            new AppSettings(), client, hasManualSelection: true, selectedCandidateId: "123",
            (_, _, _, _, _) => throw new InvalidOperationException("A confirmed candidate must not be searched again."),
            _ => { }, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("Selected Steam Game", result.Name);
        Assert.Equal("Steam detail", result.Description);
        Assert.Equal(1, handler.RequestCount);
        Assert.Contains("appids=123", requestedUri!.Query);
    }

    [Fact]
    public async Task LookupAsync_UsesSelectedGogProductIdWithoutRepeatingSearch()
    {
        Uri? requestedUri = null;
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            requestedUri = request.RequestUri;
            return Task.FromResult(JsonResponse(
                """
                {
                  "title":"Selected GOG Game",
                  "description":{"full":"GOG detail"},
                  "image":"https://cdn.example/gog.png"
                }
                """));
        });
        using var client = new PcStoreClient(new HttpClient(handler));
        var service = CreateService();

        var result = await service.LookupAsync(
            "GOG", NewGame(), "Unrelated search phrase", "pc",
            new AppSettings(), client, hasManualSelection: true, selectedCandidateId: "456",
            (_, _, _, _, _) => throw new InvalidOperationException("A confirmed candidate must not be searched again."),
            _ => { }, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("Selected GOG Game", result.Name);
        Assert.Equal("GOG detail", result.Description);
        Assert.Equal(1, handler.RequestCount);
        Assert.Contains("/products/456", requestedUri!.AbsolutePath);
    }

    [Fact]
    public async Task LookupAsync_UsesSelectedSteamGridDbGameIdWithoutAutocompleteSearch()
    {
        var requestedUris = new List<Uri>();
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            requestedUris.Add(request.RequestUri!);
            return Task.FromResult(JsonResponse(
                """{"data":[{"url":"https://cdn.example/selected-grid.png"}]}"""));
        });
        using var client = new PcStoreClient(new HttpClient(handler));
        var settings = new AppSettings
        {
            ApiCredentials = new Dictionary<string, string>
            {
                ["SteamGridDB.ApiKey"] = "test-api-key"
            }
        };
        var service = CreateService();

        var result = await service.LookupAsync(
            "SteamGridDB", NewGame(), "Selected SteamGridDB Game", "pc",
            settings, client, hasManualSelection: true, selectedCandidateId: "789",
            (_, _, _, _, _) => throw new InvalidOperationException("A confirmed candidate must not be searched again."),
            _ => { }, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("Selected SteamGridDB Game", result.Name);
        Assert.Equal(4, handler.RequestCount);
        Assert.All(requestedUris, uri =>
        {
            Assert.Contains("/game/789", uri.AbsolutePath);
            Assert.DoesNotContain("/search/autocomplete/", uri.AbsolutePath);
        });
    }

    [Theory]
    [InlineData("aof2.zip", "Art of Fighting 2")]
    [InlineData("altbeastj.zip", "Altered Beast")]
    public async Task LookupAsync_UsesCanonicalMameTitleForArcadeSteamGridSearch(
        string romFileName, string expectedTitle)
    {
        var searchTerms = new List<string>();
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.Contains("/search/autocomplete/", StringComparison.Ordinal))
            {
                var term = Uri.UnescapeDataString(path[(path.LastIndexOf('/') + 1)..]);
                searchTerms.Add(term);
                var data = term.Equals(expectedTitle, StringComparison.OrdinalIgnoreCase)
                    ? """{"success":true,"data":[{"id":101,"name":"PLACEHOLDER"}]}"""
                        .Replace("PLACEHOLDER", expectedTitle, StringComparison.Ordinal)
                    : """{"success":true,"data":[]}""";
                return Task.FromResult(JsonResponse(data));
            }

            return Task.FromResult(JsonResponse(
                """{"success":true,"data":[{"url":"https://cdn.example/grid.png"}]}"""));
        });
        using var client = new PcStoreClient(new HttpClient(handler));
        var settings = new AppSettings
        {
            ApiCredentials = new Dictionary<string, string>
            {
                ["SteamGridDB.ApiKey"] = "test-api-key"
            }
        };
        var matcher = new ProviderCandidateMatchingService(_ => { }, (_, _) => null);
        var service = new PcStoreLookupService(matcher);

        var game = new GameMetadata
        {
            Name = Path.GetFileNameWithoutExtension(romFileName),
            FileName = romFileName,
            RomPath = romFileName,
            PlatformId = "arcade"
        };
        var result = await service.LookupAsync(
            "SteamGridDB", game, Path.GetFileNameWithoutExtension(romFileName), "arcade",
            settings, client, hasManualSelection: false, selectedCandidateId: null,
            (candidates, term, provider, terms, original) =>
                matcher.SelectCandidate(candidates, term, provider, terms, original),
            _ => { }, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(expectedTitle, result.Name);
        Assert.Contains(expectedTitle, searchTerms);
    }

    [Theory]
    [InlineData("aof2.zip", "Art of Fighting 2")]
    [InlineData("altbeastj.zip", "Altered Beast")]
    public async Task LookupAsync_UsesCanonicalMameTitleForArcadeSteamGridSearch(
        string romFileName, string expectedTitle)
    {
        var searchTerms = new List<string>();
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.Contains("/search/autocomplete/", StringComparison.Ordinal))
            {
                var term = Uri.UnescapeDataString(path[(path.LastIndexOf('/') + 1)..]);
                searchTerms.Add(term);
                var data = term.Equals(expectedTitle, StringComparison.OrdinalIgnoreCase)
                    ? $"""{"success":true,"data":[{"id":101,"name":"{{expectedTitle}}"}]}"""
                    : """{"success":true,"data":[]}""";
                return Task.FromResult(JsonResponse(data));
            }

            return Task.FromResult(JsonResponse(
                """{"success":true,"data":[{"url":"https://cdn.example/grid.png"}]}"""));
        });
        using var client = new PcStoreClient(new HttpClient(handler));
        var settings = new AppSettings
        {
            ApiCredentials = new Dictionary<string, string>
            {
                ["SteamGridDB.ApiKey"] = "test-api-key"
            }
        };
        var matcher = new ProviderCandidateMatchingService(_ => { }, (_, _) => null);
        var service = new PcStoreLookupService(matcher);

        var game = new GameMetadata
        {
            Name = Path.GetFileNameWithoutExtension(romFileName),
            FileName = romFileName,
            RomPath = romFileName,
            PlatformId = "arcade"
        };
        var result = await service.LookupAsync(
            "SteamGridDB", game, Path.GetFileNameWithoutExtension(romFileName), "arcade",
            settings, client, hasManualSelection: false, selectedCandidateId: null,
            (candidates, term, provider, terms, original) =>
                matcher.SelectCandidate(candidates, term, provider, terms, original),
            _ => { }, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(expectedTitle, result.Name);
        Assert.Contains(expectedTitle, searchTerms);
    }

    private static PcStoreLookupService CreateService() =>
        new(new ProviderCandidateMatchingService(_ => { }, (_, _) => null));

    private static GameMetadata NewGame() => new()
    {
        Name = "Original ROM Name",
        FileName = "original.rom",
        RomPath = "original.rom",
        PlatformId = "pc"
    };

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
