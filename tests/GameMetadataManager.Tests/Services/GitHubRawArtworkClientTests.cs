using System.Net;
using System.Text;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class GitHubRawArtworkClientTests
{
    [Fact]
    public async Task GetLibretroMediaUrlsAsync_UsesExactFilenameAndReturnsRawArtworkUrl()
    {
        const string expectedUrl =
            "https://raw.githubusercontent.com/libretro-thumbnails/Nintendo_-_Nintendo_Entertainment_System/master/Named_Boxarts/Metroid%20%28USA%29.png";
        using var handler = new RecordingHandler((request, _) =>
        {
            var response = request.RequestUri!.AbsoluteUri == expectedUrl &&
                           request.Method == HttpMethod.Head
                ? HttpStatusCode.OK
                : HttpStatusCode.NotFound;
            return Task.FromResult(new HttpResponseMessage(response));
        });
        using var http = new HttpClient(handler);

        var result = await ArtworkSourceClient.GetLibretroMediaUrlsAsync(
            NewGame("fc", "Metroid (USA).zip", "Metroid"), ["image"], http);

        Assert.Equal(expectedUrl, result["image"]);
        Assert.Contains(handler.Requests, request =>
            request.Method == HttpMethod.Head && request.Url == expectedUrl);
        Assert.DoesNotContain(handler.Requests, request =>
            request.Url.Contains("api.github.com", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task GetLibretroMediaUrlsAsync_FallsBackToGetWhenHeadIsNotSupported()
    {
        const string expectedUrl =
            "https://raw.githubusercontent.com/libretro-thumbnails/Nintendo_-_Super_Nintendo_Entertainment_System/master/Named_Boxarts/Super%20Mario%20World.png";
        using var handler = new RecordingHandler((request, _) =>
        {
            if (request.RequestUri!.AbsoluteUri != expectedUrl)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));

            return Task.FromResult(new HttpResponseMessage(
                request.Method == HttpMethod.Head
                    ? HttpStatusCode.MethodNotAllowed
                    : HttpStatusCode.OK));
        });
        using var http = new HttpClient(handler);

        var result = await ArtworkSourceClient.GetLibretroMediaUrlsAsync(
            NewGame("sfc", "Super Mario World.zip", "Super Mario World"), ["image"], http);

        Assert.Equal(expectedUrl, result["image"]);
        Assert.Contains(handler.Requests, request =>
            request.Method == HttpMethod.Head && request.Url == expectedUrl);
        Assert.Contains(handler.Requests, request =>
            request.Method == HttpMethod.Get && request.Url == expectedUrl);
    }

    [Fact]
    public async Task GetLibretroMediaUrlsAsync_MapsCoverAliasToImageFolder()
    {
        const string expectedUrl =
            "https://raw.githubusercontent.com/libretro-thumbnails/Nintendo_-_Nintendo_64/master/Named_Boxarts/Paper%20Mario.png";
        using var handler = new RecordingHandler((request, _) =>
            Task.FromResult(new HttpResponseMessage(
                request.RequestUri!.AbsoluteUri == expectedUrl
                    ? HttpStatusCode.OK
                    : HttpStatusCode.NotFound)));
        using var http = new HttpClient(handler);

        var result = await ArtworkSourceClient.GetLibretroMediaUrlsAsync(
            NewGame("n64", "Paper Mario.zip", "Paper Mario"), ["cover"], http);

        Assert.Equal(expectedUrl, result["image"]);
        Assert.Single(result);
    }

    [Fact]
    public async Task GetLibretroMediaUrlsAsync_UsesDirectoryIndexForHighConfidenceFuzzyFallback()
    {
        const string directoryUrl =
            "https://api.github.com/repos/libretro-thumbnails/Nintendo_-_Game_Boy/contents/Named_Boxarts?ref=master";
        const string expectedUrl =
            "https://raw.githubusercontent.com/libretro-thumbnails/Nintendo_-_Game_Boy/master/Named_Boxarts/Metroid%20%28USA%29.png";
        var directoryRequested = false;
        using var handler = new RecordingHandler((request, _) =>
        {
            var url = request.RequestUri!.AbsoluteUri;
            if (url == directoryUrl)
            {
                directoryRequested = true;
                var response = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """[{"type":"file","name":"Metroid (USA).png"},{"type":"file","name":"Unrelated Game.png"}]""",
                        Encoding.UTF8, "application/json")
                };
                return Task.FromResult(response);
            }

            if (request.Method == HttpMethod.Head && url == expectedUrl && directoryRequested)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        });
        using var http = new HttpClient(handler);

        var result = await ArtworkSourceClient.GetLibretroMediaUrlsAsync(
            NewGame("gb", "Metroid (Japan).zip", "Metroid"), ["image"], http);

        Assert.Equal(expectedUrl, result["image"]);
        var directoryRequest = Assert.Single(handler.Requests, request => request.Url == directoryUrl);
        Assert.Equal(HttpMethod.Get, directoryRequest.Method);
        Assert.Contains("GameMetadataManager/1.0", directoryRequest.UserAgent);
        Assert.Contains(handler.Requests, request =>
            request.Method == HttpMethod.Head && request.Url == expectedUrl);
    }

    [Fact]
    public async Task GetLibretroMediaUrlsAsync_ReturnsEmptyWhenDirectoryIndexIsUnavailable()
    {
        const string directoryUrl =
            "https://api.github.com/repos/libretro-thumbnails/Nintendo_-_Game_Boy_Color/contents/Named_Boxarts?ref=master";
        using var handler = new RecordingHandler((request, _) =>
            Task.FromResult(new HttpResponseMessage(
                request.RequestUri!.AbsoluteUri == directoryUrl
                    ? HttpStatusCode.NotFound
                    : HttpStatusCode.NotFound)));
        using var http = new HttpClient(handler);

        var result = await ArtworkSourceClient.GetLibretroMediaUrlsAsync(
            NewGame("gbc", "Unknown Game.zip", "Unknown Game"), ["image"], http);

        Assert.Empty(result);
        Assert.Contains(handler.Requests, request => request.Url == directoryUrl);
    }

    [Fact]
    public async Task GetLibretroMediaUrlsAsync_TriesCommaToDashVariantForLongPspTitles()
    {
        const string expectedUrl =
            "https://raw.githubusercontent.com/libretro-thumbnails/Sony_-_PlayStation_Portable/master/Named_Boxarts/The%20Legend%20of%20Heroes%20-%20Trails%20in%20the%20Sky.png";
        using var handler = new RecordingHandler((request, _) =>
            Task.FromResult(new HttpResponseMessage(
                request.Method == HttpMethod.Head && request.RequestUri!.AbsoluteUri == expectedUrl
                    ? HttpStatusCode.OK
                    : HttpStatusCode.NotFound)));
        using var http = new HttpClient(handler);

        var result = await ArtworkSourceClient.GetLibretroMediaUrlsAsync(
            NewGame("psp", "The Legend of Heroes, Trails in the Sky.zip",
                "The Legend of Heroes, Trails in the Sky"), ["image"], http);

        Assert.Equal(expectedUrl, result["image"]);
        Assert.Contains(handler.Requests, request =>
            request.Method == HttpMethod.Head && request.Url == expectedUrl);
        Assert.DoesNotContain(handler.Requests, request =>
            request.Url.Contains("api.github.com", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task GetLibretroMediaUrlsAsync_ResolvesMameShortRomNameToDescriptiveArtwork()
    {
        Assert.True(MameMachineIndex.TryGetMachine("pacman.zip", out var machine));
        Assert.NotNull(machine);
        var description = MameMachineIndex.GetSearchTitleCandidates("pacman.zip").First();
        var expectedUrl =
            "https://raw.githubusercontent.com/libretro-thumbnails/MAME/master/Named_Boxarts/" +
            Uri.EscapeDataString(description) + ".png";

        using var handler = new RecordingHandler((request, _) =>
            Task.FromResult(new HttpResponseMessage(
                request.Method == HttpMethod.Head && request.RequestUri!.AbsoluteUri == expectedUrl
                    ? HttpStatusCode.OK
                    : HttpStatusCode.NotFound)));
        using var http = new HttpClient(handler);

        var result = await ArtworkSourceClient.GetLibretroMediaUrlsAsync(
            NewGame("arcade", "pacman.zip", "Pac-Man"), ["image"], http);

        Assert.Equal(expectedUrl, result["image"]);
        Assert.Contains(handler.Requests, request =>
            request.Method == HttpMethod.Head && request.Url == expectedUrl);
        Assert.DoesNotContain(handler.Requests, request =>
            request.Url.Contains("api.github.com", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task GetLibretroMediaUrlsAsync_ReusesDirectoryIndexAcrossGames()
    {
        const string directoryUrl =
            "https://api.github.com/repos/libretro-thumbnails/ScummVM/contents/Named_Boxarts?ref=master";
        using var handler = new RecordingHandler((request, _) =>
        {
            if (request.RequestUri!.AbsoluteUri == directoryUrl)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """[{"type":"file","name":"Unrelated Game.png"}]""",
                        Encoding.UTF8, "application/json")
                });

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        });
        using var http = new HttpClient(handler);

        var first = await ArtworkSourceClient.GetLibretroMediaUrlsAsync(
            NewGame("scummvm", "GMM Cache Probe Alpha.zip", "GMM Cache Probe Alpha"),
            ["image"], http);
        var second = await ArtworkSourceClient.GetLibretroMediaUrlsAsync(
            NewGame("scummvm", "GMM Cache Probe Beta.zip", "GMM Cache Probe Beta"),
            ["image"], http);

        Assert.Empty(first);
        Assert.Empty(second);
        Assert.Single(handler.Requests, request => request.Url == directoryUrl);
    }

    [Fact]
    public async Task GetLibretroMediaUrlsAsync_PropagatesCancellationBeforeMakingRequests()
    {
        using var handler = new RecordingHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)));
        using var http = new HttpClient(handler);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ArtworkSourceClient.GetLibretroMediaUrlsAsync(
                NewGame("ps2", "Example Game.zip", "Example Game"), ["image"], http,
                cancellation.Token));

        Assert.Empty(handler.Requests);
    }

    private static GameMetadata NewGame(string platformId, string fileName, string name) => new()
    {
        PlatformId = platformId,
        FileName = fileName,
        RomPath = fileName,
        Name = name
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
                string.Join(" ", request.Headers.UserAgent.Select(value => value.ToString()))));
            return await responder(request, cancellationToken);
        }
    }

    private sealed record RecordedRequest(HttpMethod Method, string Url, string UserAgent);
}
