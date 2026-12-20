using System.Text.Json;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class MetadataJsonStoreTests
{
    [Fact]
    public async Task SaveAndLoadAsync_PreservesMetadataAndProviderSpecificValues()
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, "cache", "games.json");
        var game = new GameMetadata
        {
            Id = "game-1",
            RomPath = Path.Combine(temp.Path, "roms", "cps1", "GameB.zip"),
            FileName = "GameB.zip",
            PlatformId = "arcade",
            Name = "Game B",
            Description = "Description",
            Source = "ScreenScraper",
            HasProviderMetadata = true,
            Media = new Dictionary<string, string>
            {
                ["image"] = "covers/cps1/GameB.png",
                ["video"] = "videos/cps1/GameB.mp4"
            },
            SourceGameIds = new Dictionary<string, string>
            {
                ["ScreenScraper"] = "123",
                ["TheGamesDB"] = "456"
            }
        };

        var store = new MetadataJsonStore();
        await store.SaveAsync(path, [game]);
        var loaded = Assert.Single(await store.LoadAsync(path));

        Assert.Equal(game.Id, loaded.Id);
        Assert.Equal(game.RomPath, loaded.RomPath);
        Assert.Equal(game.PlatformId, loaded.PlatformId);
        Assert.Equal(game.Name, loaded.Name);
        Assert.Equal(game.Description, loaded.Description);
        Assert.Equal(game.Source, loaded.Source);
        Assert.True(loaded.HasProviderMetadata);
        Assert.Equal(game.Media, loaded.Media);
        Assert.Equal(game.SourceGameIds, loaded.SourceGameIds);
    }

    [Fact]
    public async Task LoadAsync_RepairsMissingIdentityAndNullDictionaries()
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, "games.json");
        var json = """
            [
              {
                "Id": "",
                "Name": "Game",
                "Media": null,
                "SourceGameIds": null
              }
            ]
            """;
        await File.WriteAllTextAsync(path, json);

        var loaded = Assert.Single(await new MetadataJsonStore().LoadAsync(path));

        Assert.False(string.IsNullOrWhiteSpace(loaded.Id));
        Assert.NotNull(loaded.Media);
        Assert.NotNull(loaded.SourceGameIds);
        Assert.Empty(loaded.Media);
        Assert.Empty(loaded.SourceGameIds);
    }

    [Fact]
    public async Task SaveAsync_CreatesParentDirectoryAndWritesValidJson()
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, "nested", "cache.json");

        await new MetadataJsonStore().SaveAsync(path,
            [new GameMetadata { Id = "game-2", Name = "Another Game" }]);

        Assert.True(File.Exists(path));
        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(path));
        Assert.Equal("game-2", document.RootElement[0].GetProperty("Id").GetString());
    }

    [Fact]
    public async Task SaveAsync_WhenEnumerationFails_PreservesExistingFileAndCleansTemporaryFile()
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, "games.json");
        const string originalJson = "[{\\"Id\\":\\"existing\\",\\"Name\\":\\"Existing Game\\"}]";
        await File.WriteAllTextAsync(path, originalJson);

        static IEnumerable<GameMetadata> FailingGames()
        {
            yield return new GameMetadata { Id = "replacement", Name = "Replacement Game" };
            throw new InvalidOperationException("Synthetic enumeration failure.");
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new MetadataJsonStore().SaveAsync(path, FailingGames()));

        Assert.Equal(originalJson, await File.ReadAllTextAsync(path));
        Assert.Empty(Directory.GetFiles(temp.Path, ".games.json.*.tmp"));
    }

    [Fact]
    public async Task SaveAsync_WhenCanceled_PreservesExistingFileAndCleansTemporaryFile()
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, "games.json");
        const string originalJson = "[{\\"Id\\":\\"existing\\",\\"Name\\":\\"Existing Game\\"}]";
        await File.WriteAllTextAsync(path, originalJson);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new MetadataJsonStore().SaveAsync(path,
                [new GameMetadata { Id = "replacement", Name = "Replacement Game" }],
                cancellation.Token));

        Assert.Equal(originalJson, await File.ReadAllTextAsync(path));
        Assert.Empty(Directory.GetFiles(temp.Path, ".games.json.*.tmp"));
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "GMM.Tests", Guid.NewGuid().ToString("N"));

        public TemporaryDirectory() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
    }
}
