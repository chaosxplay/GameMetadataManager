using System.Net;
using System.Text;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class ScreenScraperMediaDownloadServiceTests
{
    [Fact]
    public async Task DownloadConfiguredMediaAsync_DoesNotReuseMediaFromAnotherProvider()
    {
        var platform = "test-screenscraper-media-" + Guid.NewGuid().ToString("N");
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        var romDirectory = Path.Combine(Path.GetTempPath(), "GMM-ROMs", "cps1");
        var payload = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3 };
        var requestCount = 0;
        using var http = new HttpClient(new StubHandler((_, _) =>
        {
            requestCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(payload)
                {
                    Headers = { ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png") }
                }
            });
        }));
        using var client = new ScreenScraperClient(http, new AppSettings());
        try
        {
            var launchBoxFolder = AppPaths.GetMediaDirectory(platform, "LaunchBox", "image", "cps1");
            Directory.CreateDirectory(launchBoxFolder);
            var launchBoxImage = Path.Combine(launchBoxFolder, "Game.png");
            await File.WriteAllBytesAsync(launchBoxImage, [4, 5, 6]);

            var game = new GameMetadata
            {
                PlatformId = platform,
                FileName = "Game.zip",
                RomPath = Path.Combine(romDirectory, "Game.zip"),
                Name = "Test Game",
                ScreenScraperGameId = "1234",
                ScreenScraperSystemId = "1",
                ScreenScraperMediaAssets =
                [
                    new ScreenScraperMediaAsset(
                        "box-2D", "https://cdn.example/Game.png", "US", "en", "png")
                ]
            };
            game.Media["image"] = launchBoxImage;

            var settings = new AppSettings();
            settings.SourceMediaCategories["ScreenScraper"] = ["image"];
            var service = new MediaDownloadService(
                item => item.PlatformId,
                _ => "cps1",
                _ => { });

            await service.DownloadConfiguredMediaAsync(game, settings, client);

            var screenScraperFolder = AppPaths.GetMediaDirectory(
                platform, "ScreenScraper", "image", "cps1");
            var downloaded = Assert.IsType<string>(game.Media["image"]);
            Assert.Equal(1, requestCount);
            Assert.NotEqual(launchBoxImage, downloaded);
            Assert.NotNull(MediaDownloadService.FindStoredMediaFile(screenScraperFolder, downloaded));
            Assert.Equal(payload, await File.ReadAllBytesAsync(downloaded));
            Assert.True(File.Exists(launchBoxImage));
            Assert.Equal(new byte[] { 4, 5, 6 }, await File.ReadAllBytesAsync(launchBoxImage));
        }
        finally
        {
            if (Directory.Exists(platformRoot))
                Directory.Delete(platformRoot, recursive: true);
        }
    }

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }
}
