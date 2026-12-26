using System.Net;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class MediaDownloadServiceRegressionTests
{
    [Fact]
    public async Task DownloadExternalProviderMediaAsync_WhenServerReturnsError_DoesNotCreateMediaReferenceOrFile()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        using var http = new HttpClient(new StubHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError))));
        try
        {
            var game = CreateGame(platform);
            var service = CreateService();

            await service.DownloadExternalProviderMediaAsync(
                game, "LaunchBox", new Dictionary<string, string>
                {
                    ["image"] = "https://cdn.example/game.png"
                }, SettingsFor("LaunchBox", "image"), http, CancellationToken.None);

            Assert.False(game.Media.ContainsKey("image"));
            var folder = AppPaths.GetMediaDirectory(platform, "LaunchBox", "image");
            Assert.True(!Directory.Exists(folder) || !Directory.EnumerateFiles(folder).Any());
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Fact]
    public async Task DownloadExternalProviderMediaAsync_WhenResponseIsEmpty_DoesNotCreateMediaFile()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        using var http = new HttpClient(new StubHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent([])
            })));
        try
        {
            var game = CreateGame(platform);
            await CreateService().DownloadExternalProviderMediaAsync(
                game, "LaunchBox", new Dictionary<string, string>
                {
                    ["image"] = "https://cdn.example/game.png"
                }, SettingsFor("LaunchBox", "image"), http, CancellationToken.None);

            Assert.False(game.Media.ContainsKey("image"));
            var folder = AppPaths.GetMediaDirectory(platform, "LaunchBox", "image");
            Assert.True(!Directory.Exists(folder) || !Directory.EnumerateFiles(folder).Any());
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Fact]
    public async Task DownloadExternalProviderMediaAsync_RejectsNonHttpUrlWithoutSendingRequest()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        var requestCount = 0;
        using var http = new HttpClient(new StubHandler((_, _) =>
        {
            requestCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent([1, 2, 3])
            });
        }));
        try
        {
            var game = CreateGame(platform);
            await CreateService().DownloadExternalProviderMediaAsync(
                game, "LaunchBox", new Dictionary<string, string>
                {
                    ["image"] = "file:///tmp/untrusted.png"
                }, SettingsFor("LaunchBox", "image"), http, CancellationToken.None);

            Assert.Equal(0, requestCount);
            Assert.False(game.Media.ContainsKey("image"));
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Fact]
    public async Task DownloadExternalProviderMediaAsync_UsesContentTypeWhenUrlHasNoExtensionAndKeepsFileInsideProviderFolder()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        var payload = new byte[] { 0x89, 0x50, 0x4E, 0x47, 1, 2, 3 };
        using var http = new HttpClient(new StubHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(payload)
                {
                    Headers = { ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png") }
                }
            })));
        try
        {
            var game = CreateGame(platform);
            await CreateService().DownloadExternalProviderMediaAsync(
                game, "LaunchBox", new Dictionary<string, string>
                {
                    ["image"] = "https://cdn.example/assets/game"
                }, SettingsFor("LaunchBox", "image"), http, CancellationToken.None);

            Assert.Contains("image", game.Media.Keys, StringComparer.OrdinalIgnoreCase);
            Assert.EndsWith(".png", game.Media["image"], StringComparison.OrdinalIgnoreCase);
            Assert.Equal(payload, await File.ReadAllBytesAsync(game.Media["image"]));
            Assert.NotNull(MediaDownloadService.FindStoredMediaFile(
                AppPaths.GetMediaDirectory(platform, "LaunchBox", "image"), game.Media["image"]));
            Assert.Null(MediaDownloadService.FindStoredMediaFile(
                AppPaths.GetMediaDirectory(platform, "ScreenScraper", "image"), game.Media["image"]));
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Fact]
    public async Task DownloadExternalProviderMediaAsync_PropagatesCancellationWithoutUpdatingGameMedia()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        using var cancellation = new CancellationTokenSource();
        using var http = new HttpClient(new StubHandler(async (_, token) =>
        {
            await cancellation.CancelAsync();
            token.ThrowIfCancellationRequested();
            return new HttpResponseMessage(HttpStatusCode.OK);
        }));
        try
        {
            var game = CreateGame(platform);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                CreateService().DownloadExternalProviderMediaAsync(
                    game, "LaunchBox", new Dictionary<string, string>
                    {
                        ["image"] = "https://cdn.example/game.png"
                    }, SettingsFor("LaunchBox", "image"), http, cancellation.Token));

            Assert.False(game.Media.ContainsKey("image"));
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Fact]
    public async Task DownloadExternalProviderMediaAsync_StoresDecalAndIconInExtras()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        using var http = new HttpClient(new StubHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent([1, 2, 3])
                {
                    Headers = { ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png") }
                }
            })));
        try
        {
            var game = CreateGame(platform);
            var service = CreateService();

            await service.DownloadExternalProviderMediaAsync(
                game, "ArcadeDB", new Dictionary<string, string>
                {
                    ["decal"] = "https://cdn.example/decal"
                }, SettingsFor("ArcadeDB", "decal"), http, CancellationToken.None);
            await service.DownloadExternalProviderMediaAsync(
                game, "SteamGridDB", new Dictionary<string, string>
                {
                    ["icon"] = "https://cdn.example/icon"
                }, SettingsFor("SteamGridDB", "icon"), http, CancellationToken.None);

            Assert.EndsWith("Game-decal.png", game.Media["decal"]);
            Assert.EndsWith("Game-icon.png", game.Media["icon"]);
            Assert.True(File.Exists(game.Media["decal"]));
            Assert.True(File.Exists(game.Media["icon"]));
            Assert.EndsWith(Path.Combine("ArcadeDB", "extras"),
                Path.GetDirectoryName(game.Media["decal"])!);
            Assert.EndsWith(Path.Combine("SteamGridDB", "extras"),
                Path.GetDirectoryName(game.Media["icon"])!);
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Fact]
    public async Task DownloadExternalProviderMediaAsync_KeepsLogoAndWheelVariantsInSeparateFiles()
    {
        var platform = UniquePlatform();
        var platformRoot = AppPaths.GetPlatformDirectory(platform);
        using var http = new HttpClient(new StubHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent([1, 2, 3])
                {
                    Headers = { ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png") }
                }
            })));
        try
        {
            var game = CreateGame(platform);
            await CreateService().DownloadExternalProviderMediaAsync(
                game, "TheGamesDB", new Dictionary<string, string>
                {
                    ["logo"] = "https://cdn.example/logo",
                    ["wheel"] = "https://cdn.example/wheel",
                    ["marquee"] = "https://cdn.example/marquee",
                    ["banner"] = "https://cdn.example/banner"
                }, SettingsFor("TheGamesDB", "logo", "wheel", "marquee", "banner"),
                http, CancellationToken.None);

            Assert.Equal(4, game.Media.Count);
            Assert.EndsWith("Game-logo.png", game.Media["logo"]);
            Assert.EndsWith("Game.png", game.Media["wheel"]);
            Assert.EndsWith("Game.png", game.Media["marquee"]);
            Assert.EndsWith("Game-banner.png", game.Media["banner"]);
            Assert.Equal(2, Directory.GetFiles(AppPaths.GetMediaDirectory(platform, "TheGamesDB", "wheel")).Length);
            Assert.Equal(2, Directory.GetFiles(AppPaths.GetMediaDirectory(platform, "TheGamesDB", "marquee")).Length);
        }
        finally
        {
            DeletePlatform(platformRoot);
        }
    }

    [Fact]
    public void FindStoredMediaFile_RejectsPathsOutsideProviderMediaDirectory()
    {
        using var temp = new TemporaryDirectory();
        var providerFolder = Path.Combine(temp.Path, "LaunchBox", "covers");
        var otherProviderFolder = Path.Combine(temp.Path, "ScreenScraper", "covers");
        Directory.CreateDirectory(providerFolder);
        Directory.CreateDirectory(otherProviderFolder);
        var outsidePath = Path.Combine(otherProviderFolder, "Game.png");
        File.WriteAllBytes(outsidePath, [1]);

        Assert.Null(MediaDownloadService.FindStoredMediaFile(providerFolder, outsidePath));
    }

    [Fact]
    public void FindStoredMediaFile_IgnoresEmptyFiles()
    {
        using var temp = new TemporaryDirectory();
        var mediaFolder = Path.Combine(temp.Path, "covers");
        Directory.CreateDirectory(mediaFolder);
        var emptyFile = Path.Combine(mediaFolder, "Game.png");
        File.WriteAllBytes(emptyFile, []);

        Assert.Null(MediaDownloadService.FindStoredMediaFile(mediaFolder, emptyFile));
    }

    [Fact]
    public void SanitizeExternalFileName_ReplacesPathSeparatorsAndInvalidCharacters()
    {
        var sanitized = MediaDownloadService.SanitizeExternalFileName("../../folder\\unsafe:name?.zip");

        Assert.DoesNotContain("/", sanitized);
        Assert.DoesNotContain("\\", sanitized);
        foreach (var invalidCharacter in Path.GetInvalidFileNameChars())
            Assert.DoesNotContain(invalidCharacter, sanitized);
        Assert.NotEqual(".", sanitized);
        Assert.NotEqual("..", sanitized);
    }

    private static MediaDownloadService CreateService() =>
        new(game => game.PlatformId, _ => "", _ => { });

    private static GameMetadata CreateGame(string platform) => new()
    {
        PlatformId = platform,
        FileName = "Game.zip",
        RomPath = Path.Combine(Path.GetTempPath(), "Game.zip"),
        Name = "Test Game"
    };

    private static AppSettings SettingsFor(string provider, params string[] categories)
    {
        var settings = new AppSettings();
        settings.SourceMediaCategories[provider] = categories.ToList();
        return settings;
    }

    private static string UniquePlatform() => "test-media-download-" + Guid.NewGuid().ToString("N");

    private static void DeletePlatform(string path)
    {
        if (Directory.Exists(path))
            Directory.Delete(path, recursive: true);
    }

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "GMM-media-download-tests-" + Guid.NewGuid().ToString("N"));

        public TemporaryDirectory() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
    }
}
