using System.Net;
using System.Net.Http.Headers;
using System.Text;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class ArcadeDbClientTests
{
    [Fact]
    public async Task LookupRomSetAsync_MapsGameFieldsAndExtendedMedia()
    {
        var romSet = NewRomSet();
        using var cache = new CacheCleanup(romSet);
        var requests = new List<string>();
        using var client = CreateClient((request, _) =>
        {
            var action = GetAction(request);
            requests.Add(action);
            var json = action == "query_mame"
                ? """
                  {"result":[{"game_name":"sf2","short_title":"Street Fighter II","title":"Street Fighter 2","history":"Classic fighter","manufacturer":"Capcom","year":1991,"genre":"Fighting","nplayers":2,"rate":85,"history_copyright_short":"Capcom","url_image_flyer":"https://cdn.example/cover.png","url_image_ingame":"https://cdn.example/screen.png","url_image_marquee":"https://cdn.example/marquee.png","url_image_cabinet":"https://cdn.example/cabinet.png","url_video_shortplay_hd":"https://cdn.example/video.mp4"}]}
                  """
                : """
                  {"result":[{"url_image_decal":"https://cdn.example/wheel.png","url_manual":"https://cdn.example/manual.pdf"}]}
                  """;
            return Task.FromResult(JsonResponse(json));
        });

        var game = await client.LookupRomSetAsync("arcade", romSet + ".zip", includeExtendedMedia: true);

        Assert.NotNull(game);
        Assert.Equal("sf2", game.RomSet);
        Assert.Equal("Street Fighter II", game.Title);
        Assert.Equal("Classic fighter", game.Description);
        Assert.Equal("Capcom", game.Manufacturer);
        Assert.Equal("1991", game.ReleaseYear);
        Assert.Equal("Fighting", game.Genre);
        Assert.Equal("2", game.Players);
        Assert.Equal("0.9", game.Rating);
        Assert.Equal("Capcom", game.CopyrightNotice);
        Assert.Equal("https://cdn.example/cover.png", game.MediaUrls["cover"]);
        Assert.Equal("https://cdn.example/screen.png", game.MediaUrls["screenshot"]);
        Assert.Equal("https://cdn.example/marquee.png", game.MediaUrls["marquee"]);
        Assert.Equal("https://cdn.example/cabinet.png", game.MediaUrls["fanart"]);
        Assert.Equal("https://cdn.example/video.mp4", game.MediaUrls["video"]);
        Assert.Equal("https://cdn.example/wheel.png", game.MediaUrls["decal"]);
        Assert.Equal("https://cdn.example/manual.pdf", game.MediaUrls["manual"]);
        Assert.Equal(new[] { "query_mame", "query_mame_media" }, requests);
    }

    [Fact]
    public async Task LookupRomSetAsync_ReturnsNullAndCachesEmptyResult()
    {
        var romSet = NewRomSet();
        using var cache = new CacheCleanup(romSet);
        var requestCount = 0;
        using var client = CreateClient((_, _) =>
        {
            requestCount++;
            return Task.FromResult(JsonResponse("""{"result":[]}"""));
        });

        Assert.Null(await client.LookupRomSetAsync("arcade", romSet + ".zip"));
        Assert.Null(await client.LookupRomSetAsync("arcade", romSet + ".zip"));

        Assert.Equal(1, requestCount);
    }

    [Fact]
    public async Task LookupRomSetAsync_PropagatesRateLimitStatus()
    {
        var romSet = NewRomSet();
        using var cache = new CacheCleanup(romSet);
        using var client = CreateClient((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests)
            {
                Content = new StringContent("rate limited", Encoding.UTF8, "text/plain")
            }));

        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => client.LookupRomSetAsync("arcade", romSet + ".zip"));

        Assert.Equal(HttpStatusCode.TooManyRequests, exception.StatusCode);
    }

    [Fact]
    public async Task LookupRomSetAsync_RejectsMalformedJson()
    {
        var romSet = NewRomSet();
        using var cache = new CacheCleanup(romSet);
        using var client = CreateClient((_, _) =>
            Task.FromResult(JsonResponse("""{"result":[not-json]}""")));

        await Assert.ThrowsAnyAsync<System.Text.Json.JsonException>(
            () => client.LookupRomSetAsync("arcade", romSet + ".zip"));
    }

    [Fact]
    public async Task LookupRomSetAsync_ValidatesPlatformAndRomSetBeforeSendingRequest()
    {
        var requestCount = 0;
        using var client = CreateClient((_, _) =>
        {
            requestCount++;
            return Task.FromResult(JsonResponse("""{"result":[]}"""));
        });

        await Assert.ThrowsAsync<NotSupportedException>(
            () => client.LookupRomSetAsync("ps2", "game.zip"));
        await Assert.ThrowsAsync<ArgumentException>(
            () => client.LookupRomSetAsync("arcade", "bad name.zip"));

        Assert.Equal(0, requestCount);
    }

    [Fact]
    public async Task DownloadMediaAsync_UsesContentTypeAndSanitizesOutputFileName()
    {
        var destination = Path.Combine(Path.GetTempPath(), "GMM-ArcadeDbMedia-" + Guid.NewGuid().ToString("N"));
        var requestCount = 0;
        using var client = CreateClient((request, _) =>
        {
            requestCount++;
            Assert.Equal("https://cdn.example/manual", request.RequestUri!.AbsoluteUri);
            var content = new ByteArrayContent([0x25, 0x50, 0x44, 0x46]);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });

        try
        {
            var path = await client.DownloadMediaAsync(
                "https://cdn.example/manual", destination, "Game/Name", "manual\\scan");

            Assert.NotNull(path);
            Assert.Equal("Game_Name-manual_scan.pdf", Path.GetFileName(path));
            Assert.Equal(new byte[] { 0x25, 0x50, 0x44, 0x46 }, await File.ReadAllBytesAsync(path));
            Assert.Equal(1, requestCount);
        }
        finally
        {
            if (Directory.Exists(destination)) Directory.Delete(destination, recursive: true);
        }
    }

    [Fact]
    public async Task DownloadMediaAsync_ReturnsNullForHttpErrorsAndEmptyBodiesWithoutCreatingFiles()
    {
        var destination = Path.Combine(Path.GetTempPath(), "GMM-ArcadeDbEmpty-" + Guid.NewGuid().ToString("N"));
        var requestCount = 0;
        using var client = CreateClient((_, _) =>
        {
            requestCount++;
            return Task.FromResult(requestCount == 1
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([]) });
        });

        Assert.Null(await client.DownloadMediaAsync(
            "https://cdn.example/missing.png", destination, "Game", "cover"));
        Assert.Null(await client.DownloadMediaAsync(
            "https://cdn.example/empty.png", destination, "Game", "cover"));

        Assert.Equal(2, requestCount);
        Assert.False(Directory.Exists(destination));
    }

    [Fact]
    public async Task DownloadMediaAsync_RejectsNonHttpUrlsAndHonorsCancellationBeforeRequest()
    {
        var requestCount = 0;
        using var client = CreateClient((_, _) =>
        {
            requestCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Null(await client.DownloadMediaAsync(
            "file:///tmp/local-media.png", Path.GetTempPath(), "Game", "cover"));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.DownloadMediaAsync(
                "https://cdn.example/cover.png", Path.GetTempPath(), "Game", "cover", cancellation.Token));

        Assert.Equal(0, requestCount);
    }

    private static ArcadeDbClient CreateClient(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responseFactory)
    {
        var handler = new StubHttpMessageHandler(responseFactory);
        return new ArcadeDbClient(new HttpClient(handler));
    }

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private static string GetAction(HttpRequestMessage request)
    {
        var query = request.RequestUri!.Query;
        var value = query.Split('&')
            .First(part => part.StartsWith("?ajax=", StringComparison.Ordinal) ||
                           part.StartsWith("ajax=", StringComparison.Ordinal));
        return Uri.UnescapeDataString(value[(value.IndexOf('=') + 1)..]);
    }

    private static string NewRomSet() => "gmmtest" + Guid.NewGuid().ToString("N");

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responseFactory)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            responseFactory(request, cancellationToken);
    }

    private sealed class CacheCleanup(string romSet) : IDisposable
    {
        private readonly string[] _paths =
        [
            Path.Combine(AppPaths.ConfDirectory, "Cache", "ArcadeDB", "query_mame-" + romSet + ".json"),
            Path.Combine(AppPaths.ConfDirectory, "Cache", "ArcadeDB", "query_mame_media-" + romSet + ".json")
        ];

        public void Dispose()
        {
            foreach (var path in _paths)
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
        }
    }
}
