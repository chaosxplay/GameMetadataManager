using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class ProviderWorkspaceServiceTests
{
    [Fact]
    public async Task PrepareAsync_ImportsOnlyTheSelectedProviderWorkspace()
    {
        using var workspace = new TemporaryProviderWorkspace();
        var romRoot = Path.Combine(workspace.Path, "roms");
        var romPath = Path.Combine(romRoot, "Game.zip");
        Directory.CreateDirectory(romRoot);
        await File.WriteAllBytesAsync(romPath, [1, 2, 3]);

        var screenScraperPath = AppPaths.GetGamelistPath(workspace.PlatformFolder, "ScreenScraper");
        var launchBoxPath = AppPaths.GetGamelistPath(workspace.PlatformFolder, "LaunchBox");
        Directory.CreateDirectory(Path.GetDirectoryName(screenScraperPath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(launchBoxPath)!);
        await File.WriteAllTextAsync(screenScraperPath, """
            <gameList>
              <game>
                <path>./Game.zip</path>
                <name>ScreenScraper title</name>
                <desc>ScreenScraper description</desc>
                <developer>ScreenScraper developer</developer>
                <image>./covers/Game.png</image>
              </game>
            </gameList>
            """);
        await File.WriteAllTextAsync(launchBoxPath, """
            <gameList>
              <game>
                <path>./Game.zip</path>
                <name>LaunchBox title</name>
                <desc>LaunchBox description</desc>
                <developer>LaunchBox developer</developer>
                <image>./covers/Game.jpg</image>
              </game>
            </gameList>
            """);

        var game = CreatePreviouslyScrapedGame(romPath);
        var logs = new List<string>();
        var service = CreateService(workspace.PlatformFolder, logs);

        var result = await service.PrepareAsync(
            [game], "LaunchBox", screenScraperPath, romRoot);

        Assert.NotNull(result);
        Assert.False(result.WasAlreadyActive);
        Assert.Equal(launchBoxPath, result.CurrentGamelistPath);
        Assert.Equal("LaunchBox title", game.Name);
        Assert.Equal("LaunchBox description", game.Description);
        Assert.Equal("LaunchBox developer", game.Developer);
        Assert.Equal(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(launchBoxPath)!, "covers", "Game.jpg")),
            game.Media["image"]);
        Assert.True(game.HasProviderMetadata);
        Assert.Contains(logs, message => message.Contains("LaunchBox", StringComparison.Ordinal));
    }

    [Fact]
    public async Task PrepareAsync_UsesPerGameStorageFolderOverride()
    {
        using var workspace = new TemporaryProviderWorkspace();
        var romRoot = Path.Combine(workspace.Path, "roms");
        var romPath = Path.Combine(romRoot, "Game.zip");
        Directory.CreateDirectory(romRoot);
        await File.WriteAllBytesAsync(romPath, [1, 2, 3]);

        var storageFolder = "arcade-subfolder-" + Guid.NewGuid().ToString("N");
        var targetPath = AppPaths.GetGamelistPath(storageFolder, "ScreenScraper");
        Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
        await File.WriteAllTextAsync(targetPath, """
            <gameList>
              <game><path>./Game.zip</path><name>Subfolder metadata</name><desc>Loaded</desc></game>
            </gameList>
            """);

        try
        {
            var game = new GameMetadata
            {
                RomPath = romPath, FileName = "Game.zip", PlatformId = "arcade",
                Name = "Original"
            };
            var service = CreateService("unused", []);

            var result = await service.PrepareAsync(
                [game], "ScreenScraper", "", romRoot,
                gameDataFolderNameOverride: storageFolder);

            Assert.NotNull(result);
            Assert.Equal(targetPath, result.CurrentGamelistPath);
            Assert.Equal("Subfolder metadata", game.Name);
            Assert.Equal("Loaded", game.Description);
        }
        finally
        {
            var platformPath = AppPaths.GetPlatformDirectory(storageFolder);
            if (Directory.Exists(platformPath))
                Directory.Delete(platformPath, recursive: true);
        }
    }

    [Fact]
    public async Task PrepareAsync_WhenRequestedWorkspaceIsAlreadyActive_DoesNotResetMetadata()
    {
        using var workspace = new TemporaryProviderWorkspace();
        var game = CreatePreviouslyScrapedGame(Path.Combine(workspace.Path, "Game.zip"));
        var originalMedia = new Dictionary<string, string>(game.Media);
        var activePath = AppPaths.GetGamelistPath(workspace.PlatformFolder, "ScreenScraper");
        var service = CreateService(workspace.PlatformFolder, []);

        var result = await service.PrepareAsync(
            [game], "ScreenScraper", activePath, workspace.Path);

        Assert.NotNull(result);
        Assert.True(result.WasAlreadyActive);
        Assert.Equal(activePath, result.CurrentGamelistPath);
        Assert.Equal("Previously scraped title", game.Name);
        Assert.Equal("Previously scraped description", game.Description);
        Assert.Equal("Previously scraped developer", game.Developer);
        Assert.Equal(originalMedia, game.Media);
        Assert.True(game.HasProviderMetadata);
    }

    [Fact]
    public async Task PrepareAsync_WhenNoPlatformCanBeResolved_ReturnsNullWithoutMutatingGames()
    {
        var game = CreatePreviouslyScrapedGame(Path.Combine(Path.GetTempPath(), "Game.zip"));
        var originalName = game.Name;
        var originalDescription = game.Description;
        var originalMedia = new Dictionary<string, string>(game.Media);
        var service = new ProviderWorkspaceService(
            new GamelistXmlStore(),
            _ => "",
            _ => "unused",
            _ => { });

        var result = await service.PrepareAsync(
            [game], "LaunchBox", "", Path.GetTempPath());

        Assert.Null(result);
        Assert.Equal(originalName, game.Name);
        Assert.Equal(originalDescription, game.Description);
        Assert.Equal(originalMedia, game.Media);
        Assert.True(game.HasProviderMetadata);
    }

    [Fact]
    public async Task PrepareAsync_WhenCancelledBeforeReset_LeavesGameMetadataUntouched()
    {
        using var workspace = new TemporaryProviderWorkspace();
        var game = CreatePreviouslyScrapedGame(Path.Combine(workspace.Path, "Game.zip"));
        var originalName = game.Name;
        var originalMedia = new Dictionary<string, string>(game.Media);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var service = CreateService(workspace.PlatformFolder, []);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.PrepareAsync(
                [game], "LaunchBox", "", workspace.Path, cancellation.Token));

        Assert.Equal(originalName, game.Name);
        Assert.Equal(originalMedia, game.Media);
        Assert.True(game.HasProviderMetadata);
    }

    private static ProviderWorkspaceService CreateService(
        string platformFolder, ICollection<string> logs) =>
        new(
            new GamelistXmlStore(),
            _ => "ps",
            _ => platformFolder,
            logs.Add);

    private static GameMetadata CreatePreviouslyScrapedGame(string romPath) =>
        new()
        {
            RomPath = romPath,
            FileName = "Game.zip",
            PlatformId = "ps",
            Name = "Previously scraped title",
            Description = "Previously scraped description",
            Developer = "Previously scraped developer",
            Publisher = "Previously scraped publisher",
            ReleaseDate = "1995-01-01",
            Genre = "Action",
            Players = "1",
            Rating = "0.8",
            Source = "ScreenScraper",
            HasProviderMetadata = true,
            Media = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["image"] = Path.Combine(Path.GetTempPath(), "old-cover.png")
            }
        };

    private sealed class TemporaryProviderWorkspace : IDisposable
    {
        public TemporaryProviderWorkspace()
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(), "GMM-provider-workspace-" + Guid.NewGuid().ToString("N"));
            PlatformFolder = "test-provider-workspace-" + Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }
        public string PlatformFolder { get; }

        public void Dispose()
        {
            var platformPath = AppPaths.GetPlatformDirectory(PlatformFolder);
            if (Directory.Exists(platformPath))
                Directory.Delete(platformPath, recursive: true);
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
    }
}
