using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class SettingsStoreTests
{
    [Fact]
    public async Task SaveAndLoad_RoundTripsSettingsWithoutCredentials()
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, "conf", "gui-settings.json");
        var store = new SettingsStore(path);
        var settings = new AppSettings
        {
            UiLanguage = "en",
            TranslationTargetLanguage = "ja",
            ProxyType = "HTTP",
            ProxyAddress = "127.0.0.1",
            ProxyPort = 8080,
            EnabledMetadataSources = ["ScreenScraper", "TheGamesDB"],
            LastSelectedMetadataSource = "TheGamesDB",
            Miximage = new MiximageOptions
            {
                Width = 1920,
                Height = 1440,
                HorizontalScreenshotFit = MiximageScreenshotFit.Contain,
                VerticalScreenshotFit = MiximageScreenshotFit.Crop,
                BlankAreaFill = MiximageBlankAreaFill.Black,
                ScreenshotScaling = MiximageScaling.Smooth,
                BoxSize = MiximageAssetSize.Large,
                PhysicalMediaSize = MiximageAssetSize.Small,
                IncludeMarquee = false,
                UseCoverFallback = false,
                OverwriteExisting = true,
                GenerateAfterScrape = true,
                ExportToEsDeMediaRoot = true,
                EsDeMediaRoot = "D:\\ES-DE\\downloaded_media"
            }
        };

        await store.SaveAsync(settings);
        var loaded = await store.LoadAsync();

        Assert.Equal("en", loaded.UiLanguage);
        Assert.Equal("ja", loaded.TranslationTargetLanguage);
        Assert.Equal("HTTP", loaded.ProxyType);
        Assert.Equal("127.0.0.1", loaded.ProxyAddress);
        Assert.Equal(8080, loaded.ProxyPort);
        Assert.Equal(new[] { "ScreenScraper", "TheGamesDB" }, loaded.EnabledMetadataSources);
        Assert.Equal("TheGamesDB", loaded.LastSelectedMetadataSource);
        Assert.Equal(1920, loaded.Miximage.Width);
        Assert.Equal(1440, loaded.Miximage.Height);
        Assert.Equal(MiximageScreenshotFit.Contain, loaded.Miximage.HorizontalScreenshotFit);
        Assert.Equal(MiximageScreenshotFit.Crop, loaded.Miximage.VerticalScreenshotFit);
        Assert.Equal(MiximageBlankAreaFill.Black, loaded.Miximage.BlankAreaFill);
        Assert.Equal(MiximageScaling.Smooth, loaded.Miximage.ScreenshotScaling);
        Assert.Equal(MiximageAssetSize.Large, loaded.Miximage.BoxSize);
        Assert.Equal(MiximageAssetSize.Small, loaded.Miximage.PhysicalMediaSize);
        Assert.False(loaded.Miximage.IncludeMarquee);
        Assert.False(loaded.Miximage.UseCoverFallback);
        Assert.True(loaded.Miximage.OverwriteExisting);
        Assert.True(loaded.Miximage.GenerateAfterScrape);
        Assert.True(loaded.Miximage.ExportToEsDeMediaRoot);
        Assert.Equal("D:\\ES-DE\\downloaded_media", loaded.Miximage.EsDeMediaRoot);
        Assert.Empty(loaded.ApiCredentials);
    }


    [Fact]
    public async Task SaveAndLoad_RoundTripsProtectedApiCredentialsAndProxyPassword()
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, "gui-settings.json");
        const string apiKey = "gmm-test-api-key-never-store-plaintext";
        const string proxyPassword = "gmm-test-proxy-password-never-store-plaintext";
        var settings = new AppSettings
        {
            ApiCredentials = new Dictionary<string, string>
            {
                ["TheGamesDB"] = apiKey,
                ["SteamGridDB"] = "gmm-steamgriddb-test-key",
                ["Translation.Provider"] = "Baidu",
                ["Baidu.AppId"] = "gmm-baidu-app-id",
                ["Baidu.Secret"] = "gmm-baidu-secret"
            },
            ProxyPassword = proxyPassword
        };

        await new SettingsStore(path).SaveAsync(settings);
        var persistedJson = await File.ReadAllTextAsync(path);

        Assert.DoesNotContain(apiKey, persistedJson);
        Assert.DoesNotContain(proxyPassword, persistedJson);
        using (var document = System.Text.Json.JsonDocument.Parse(persistedJson))
        {
            Assert.False(document.RootElement.TryGetProperty("ApiCredentials", out _));
            Assert.False(document.RootElement.TryGetProperty("ProxyPassword", out _));
            Assert.False(string.IsNullOrWhiteSpace(
                document.RootElement.GetProperty("EncryptedApiCredentials").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(
                document.RootElement.GetProperty("EncryptedProxyPassword").GetString()));
        }

        var loaded = await new SettingsStore(path).LoadAsync();

        Assert.Equal(apiKey, loaded.ApiCredentials["TheGamesDB"]);
        Assert.Equal("gmm-steamgriddb-test-key", loaded.ApiCredentials["SteamGridDB"]);
        Assert.Equal("Baidu", loaded.ApiCredentials["Translation.Provider"]);
        Assert.Equal("gmm-baidu-app-id", loaded.ApiCredentials["Baidu.AppId"]);
        Assert.Equal("gmm-baidu-secret", loaded.ApiCredentials["Baidu.Secret"]);
        Assert.DoesNotContain("gmm-baidu-secret", persistedJson);
        Assert.Equal(proxyPassword, loaded.ProxyPassword);
    }

    [Fact]
    public async Task LoadAsync_MigratesLegacyPlaintextApiCredentialsToProtectedStorage()
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, "gui-settings.json");
        const string legacyApiKey = "legacy-gmm-api-key-to-migrate";
        var legacyJson = System.Text.Json.JsonSerializer.Serialize(new
        {
            ApiCredentials = new Dictionary<string, string>
            {
                ["TheGamesDB"] = legacyApiKey
            }
        });
        await File.WriteAllTextAsync(path, legacyJson);

        var loaded = await new SettingsStore(path).LoadAsync();
        var migratedJson = await File.ReadAllTextAsync(path);

        Assert.Equal(legacyApiKey, loaded.ApiCredentials["TheGamesDB"]);
        Assert.DoesNotContain(legacyApiKey, migratedJson);
        using var document = System.Text.Json.JsonDocument.Parse(migratedJson);
        Assert.False(document.RootElement.TryGetProperty("ApiCredentials", out _));
        Assert.False(string.IsNullOrWhiteSpace(
            document.RootElement.GetProperty("EncryptedApiCredentials").GetString()));
    }

    [Theory]
    [InlineData("zh-CN")]
    [InlineData("zh-TW")]
    [InlineData("en")]
    [InlineData("ja")]
    [InlineData("ko")]
    [InlineData("es")]
    [InlineData("fr")]
    [InlineData("de")]
    [InlineData("pt")]
    [InlineData("ru")]
    [InlineData("ar")]
    [InlineData("hi")]
    [InlineData("th")]
    [InlineData("vi")]
    [InlineData("id")]
    [InlineData("tr")]
    [InlineData("it")]
    [InlineData("nl")]
    [InlineData("pl")]
    [InlineData("uk")]
    [InlineData("sv")]
    [InlineData("el")]
    [InlineData("he")]
    public async Task LoadAsync_PreservesEveryAvailableTranslationLanguage(string language)
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, "gui-settings.json");
        await File.WriteAllTextAsync(path,
            System.Text.Json.JsonSerializer.Serialize(new { TranslationTargetLanguage = language }));

        var loaded = await new SettingsStore(path).LoadAsync();

        Assert.Equal(language, loaded.TranslationTargetLanguage);
    }

    [Fact]
    public async Task LoadAsync_ClearsCredentialsWhenProtectedPayloadIsInvalid()
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, "gui-settings.json");
        await File.WriteAllTextAsync(path,
            "{\"EncryptedApiCredentials\":\"AQIDBA==\",\"EncryptedProxyPassword\":\"AQIDBA==\"}");

        var loaded = await new SettingsStore(path).LoadAsync();

        Assert.Empty(loaded.ApiCredentials);
        Assert.Equal("", loaded.ProxyPassword);
    }


    [Fact]
    public async Task SaveAndLoad_RoundTripsProviderSpecificCategoriesAndRegionPriorities()
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, "gui-settings.json");
        var settings = new AppSettings
        {
            SourceDataCategories = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["ScreenScraper"] = ["metadata"],
                ["TheGamesDB"] = ["metadata"]
            },
            SourceMediaCategories = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["ScreenScraper"] = ["image", "screenshot", "titlescreen"],
                ["TheGamesDB"] = ["image", "boxback"]
            },
            SourceRegionPriorities = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["ScreenScraper"] = ["japan", "mainland", "usa"],
                ["TheGamesDB"] = ["usa", "world", "japan"]
            }
        };

        await new SettingsStore(path).SaveAsync(settings);
        var loaded = await new SettingsStore(path).LoadAsync();

        Assert.Equal(new[] { "metadata" }, loaded.SourceDataCategories["ScreenScraper"]);
        Assert.Equal(new[] { "metadata" }, loaded.SourceDataCategories["TheGamesDB"]);
        Assert.Equal(new[] { "image", "screenshot", "titlescreen" },
            loaded.SourceMediaCategories["ScreenScraper"]);
        Assert.Equal(new[] { "image", "boxback" }, loaded.SourceMediaCategories["TheGamesDB"]);
        Assert.Equal(new[] { "japan", "mainland", "usa" },
            loaded.SourceRegionPriorities["ScreenScraper"]);
        Assert.Equal(new[] { "usa", "world", "japan" },
            loaded.SourceRegionPriorities["TheGamesDB"]);
    }

    [Fact]
    public async Task LoadAsync_RestoresEmptyCollectionsWhenOptionalSettingsAreNull()
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, "gui-settings.json");
        await File.WriteAllTextAsync(path,
            """
            {
              "SourceMediaCategories": null,
              "SourceDataCategories": null,
              "SourceRegionPriorities": null,
              "EnabledMetadataSources": null,
              "Miximage": null
            }
            """);

        var loaded = await new SettingsStore(path).LoadAsync();

        Assert.Empty(loaded.SourceMediaCategories);
        Assert.Empty(loaded.SourceDataCategories);
        Assert.Empty(loaded.SourceRegionPriorities);
        Assert.Equal(new[] { "ScreenScraper" }, loaded.EnabledMetadataSources);
        Assert.NotNull(loaded.Miximage);
        Assert.Equal(1280, loaded.Miximage.Width);
        Assert.Equal(960, loaded.Miximage.Height);
        Assert.False(loaded.Miximage.GenerateAfterScrape);
        Assert.False(loaded.Miximage.ExportToEsDeMediaRoot);
        Assert.Equal(string.Empty, loaded.Miximage.EsDeMediaRoot);
    }

    [Fact]
    public async Task SaveAsync_PreservesLatestRomFolderAndPlatformFromDisk()
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, "gui-settings.json");
        var store = new SettingsStore(path);
        var latestFolder = Path.Combine(temp.Path, "roms", "arcade");
        await store.SaveLastRomFolderAsync(latestFolder, "arcade");

        // Simulate a stale settings snapshot held by an open settings dialog.
        var stale = new AppSettings
        {
            UiLanguage = "en",
            LastRomFolder = Path.Combine(temp.Path, "old-roms"),
            LastPlatformId = "psp"
        };
        await store.SaveAsync(stale);
        var loaded = await store.LoadAsync();

        Assert.Equal(Path.GetFullPath(latestFolder), loaded.LastRomFolder);
        Assert.Equal("arcade", loaded.LastPlatformId);
        Assert.Equal("en", loaded.UiLanguage);
    }

    [Fact]
    public async Task LoadAsync_MigratesLegacyProxyHostAndPort()
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, "gui-settings.json");
        await File.WriteAllTextAsync(path, "{\"ProxyAddress\":\"127.0.0.1:8080\"}");

        var loaded = await new SettingsStore(path).LoadAsync();

        Assert.Equal("127.0.0.1", loaded.ProxyAddress);
        Assert.Equal(8080, loaded.ProxyPort);
    }

    [Fact]
    public async Task LoadAsync_ReturnsDefaultsForMalformedJson()
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, "gui-settings.json");
        await File.WriteAllTextAsync(path, "{ malformed json");

        var loaded = await new SettingsStore(path).LoadAsync();

        Assert.Equal("zh-CN", loaded.UiLanguage);
        Assert.Equal("ScreenScraper", loaded.LastSelectedMetadataSource);
    }

    [Fact]
    public async Task SaveLastRomFolderAsync_PreservesExistingSettingsAndPlatformWhenPlatformIsOmitted()
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, "gui-settings.json");
        var store = new SettingsStore(path);
        var romFolder = Path.Combine(temp.Path, "roms", "arcade");

        await store.SaveAsync(new AppSettings
        {
            UiLanguage = "en",
            TranslationTargetLanguage = "ja",
            LastPlatformId = "arcade",
            ProxyType = "SOCKS5",
            ProxyAddress = "proxy.example.test",
            ProxyPort = 1080
        });

        await store.SaveLastRomFolderAsync(romFolder);
        var loaded = await store.LoadAsync();

        Assert.Equal(Path.GetFullPath(romFolder), loaded.LastRomFolder);
        Assert.Equal("arcade", loaded.LastPlatformId);
        Assert.Equal("en", loaded.UiLanguage);
        Assert.Equal("ja", loaded.TranslationTargetLanguage);
        Assert.Equal("SOCKS5", loaded.ProxyType);
        Assert.Equal("proxy.example.test", loaded.ProxyAddress);
        Assert.Equal(1080, loaded.ProxyPort);
    }

    [Fact]
    public async Task SaveLastRomFolderAsync_RejectsNonObjectRootWithoutChangingOriginalFile()
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, "gui-settings.json");
        const string invalidRoot = "[]";
        await File.WriteAllTextAsync(path, invalidRoot);
        var store = new SettingsStore(path);

        await Assert.ThrowsAsync<InvalidDataException>(
            () => store.SaveLastRomFolderAsync(Path.Combine(temp.Path, "roms")));

        Assert.Equal(invalidRoot, await File.ReadAllTextAsync(path));
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "GMM.Tests", Guid.NewGuid().ToString("N"));

        public TemporaryDirectory() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            if (Directory.Exists(Path)) Directory.Delete(Path, recursive: true);
        }
    }
}
