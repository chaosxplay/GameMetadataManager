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
            LastSelectedMetadataSource = "TheGamesDB"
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
        Assert.Empty(loaded.ApiCredentials);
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
