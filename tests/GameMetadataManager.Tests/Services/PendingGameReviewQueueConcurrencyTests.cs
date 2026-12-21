using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class PendingGameReviewQueueConcurrencyTests
{
    private static GameMetadata CreateGame(string id, string romPath) => new()
    {
        Id = id,
        Name = "Test Game",
        RomPath = romPath,
        FileName = Path.GetFileName(romPath),
        PlatformId = "arcade"
    };

    private static PendingGameReviewCandidate Candidate(string id) => new(
        id, $"Candidate {id}", "", "", "", "", "", "", "", "", "", [],
        new Dictionary<string, string>(), 0.9, $"Candidate {id}");

    [Fact]
    public void Enqueue_KeepsSameBasenameInDifferentRomDirectoriesSeparate()
    {
        var queue = new PendingGameReviewQueue();
        var rootRom = CreateGame("root-rom", "C:/roms/arcade/captcommj.zip");
        var subfolderRom = CreateGame("subfolder-rom", "C:/roms/arcade/cps1/captcommj.zip");

        var rootReview = queue.Enqueue(rootRom, "IGDB", "Captain Commando", "arcade",
            [Candidate("root-candidate")]);
        var subfolderReview = queue.Enqueue(subfolderRom, "IGDB", "Captain Commando", "arcade",
            [Candidate("subfolder-candidate")]);

        Assert.NotNull(rootReview);
        Assert.NotNull(subfolderReview);
        Assert.Equal(2, queue.Count);
        Assert.Equal(
            new[] { "root-rom", "subfolder-rom" },
            queue.Snapshot().Select(item => item.Game.Id).OrderBy(id => id).ToArray());

        Assert.True(queue.Remove(rootReview!.ReviewId));
        var remaining = Assert.Single(queue.Snapshot());
        Assert.Equal("subfolder-rom", remaining.Game.Id);
        Assert.Equal("subfolder-candidate", Assert.Single(remaining.Candidates).Id);
    }

    [Fact]
    public void Enqueue_NormalizesProviderIdentityWhenReplacingEntry()
    {
        var queue = new PendingGameReviewQueue();
        var game = CreateGame("rom-1", "C:/roms/game.zip");

        var first = queue.Enqueue(game, " IGDB ", " Original title ", " arcade ",
            [Candidate("first")]);
        var second = queue.Enqueue(game, "igdb", " Revised title ", "arcade",
            [Candidate("second")]);

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.NotEqual(first!.ReviewId, second!.ReviewId);
        var item = Assert.Single(queue.Snapshot());
        Assert.Equal("igdb", item.Provider);
        Assert.Equal("Revised title", item.SearchTerm);
        Assert.Equal("arcade", item.PlatformId);
        Assert.Equal("second", Assert.Single(item.Candidates).Id);
    }

    [Fact]
    public void Snapshot_RemainsStableAfterQueueChanges()
    {
        var queue = new PendingGameReviewQueue();
        queue.Enqueue(CreateGame("rom-1", "C:/roms/one.zip"),
            "IGDB", "One", "arcade", [Candidate("one")]);

        var snapshot = queue.Snapshot();
        queue.Enqueue(CreateGame("rom-2", "C:/roms/two.zip"),
            "IGDB", "Two", "arcade", [Candidate("two")]);

        Assert.Single(snapshot);
        Assert.Equal("rom-1", snapshot[0].Game.Id);
        Assert.Equal(2, queue.Count);
    }

    [Fact]
    public void ConcurrentEnqueue_ForSameGameAndProvider_LeavesOneConsistentEntry()
    {
        var queue = new PendingGameReviewQueue();
        var game = CreateGame("rom-1", "C:/roms/game.zip");

        Parallel.For(0, 64, index =>
        {
            queue.Enqueue(game, "IGDB", $"Search {index}", "arcade",
                [Candidate(index.ToString())]);
        });

        var item = Assert.Single(queue.Snapshot());
        Assert.Equal(1, queue.Count);
        Assert.StartsWith("Search ", item.SearchTerm);
        Assert.Single(item.Candidates);
        Assert.False(string.IsNullOrWhiteSpace(item.Candidates[0].Id));
    }

    [Fact]
    public void ConcurrentEnqueue_ForDistinctGames_PreservesEveryReview()
    {
        var queue = new PendingGameReviewQueue();

        Parallel.For(0, 48, index =>
        {
            var game = CreateGame($"rom-{index}", $"C:/roms/game-{index}.zip");
            queue.Enqueue(game, index % 2 == 0 ? "IGDB" : "MobyGames",
                $"Game {index}", "arcade", [Candidate($"candidate-{index}")]);
        });

        var snapshot = queue.Snapshot();
        Assert.Equal(48, snapshot.Count);
        Assert.Equal(48, snapshot.Select(item => item.Game.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }
}
