using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class PendingGameReviewQueueTests
{
    private static GameMetadata CreateGame(string id) => new()
    {
        Id = id,
        Name = "Test Game",
        RomPath = "C:/roms/Test Game.zip",
        FileName = "Test Game.zip",
        PlatformId = "arcade"
    };

    private static PendingGameReviewCandidate Candidate(string id, string name) => new(
        id, name, "", "", "", "", "", "", "", "", "", [],
        new Dictionary<string, string>(), 0.9, name);

    [Fact]
    public void Enqueue_RetainsGameProviderAndCandidates()
    {
        var queue = new PendingGameReviewQueue();
        var game = CreateGame("rom-1");
        var item = queue.Enqueue(game, "ScreenScraper", "Test Game", "arcade",
            [Candidate("1", "Test Game"), Candidate("2", "Test Game (World)")]);

        Assert.NotNull(item);
        Assert.Same(game, item!.Game);
        Assert.Equal("ScreenScraper", item.Provider);
        Assert.Equal("arcade", item.PlatformId);
        Assert.Equal(2, item.Candidates.Count);
        Assert.Equal(1, queue.Count);
    }

    [Fact]
    public void Enqueue_ReplacesExistingGameProviderEntry()
    {
        var queue = new PendingGameReviewQueue();
        var game = CreateGame("rom-1");
        var first = queue.Enqueue(game, "IGDB", "Test Game", "arcade",
            [Candidate("1", "Test Game")]);
        var second = queue.Enqueue(game, "IGDB", "Test Game", "arcade",
            [Candidate("2", "Test Game 2")]);

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.NotEqual(first!.ReviewId, second!.ReviewId);
        Assert.Equal(1, queue.Count);
        Assert.Equal("2", Assert.Single(queue.Snapshot()).Candidates[0].Id);
    }

    [Fact]
    public void Enqueue_KeepsDifferentProvidersAsSeparateReviewItems()
    {
        var queue = new PendingGameReviewQueue();
        var game = CreateGame("rom-1");

        queue.Enqueue(game, "IGDB", "Test Game", "arcade",
            [Candidate("igdb-1", "Test Game")]);
        queue.Enqueue(game, "MobyGames", "Test Game", "arcade",
            [Candidate("moby-1", "Test Game")]);

        Assert.Equal(2, queue.Count);
    }

    [Fact]
    public void Enqueue_DeduplicatesCandidatesByProviderId()
    {
        var queue = new PendingGameReviewQueue();
        var item = queue.Enqueue(CreateGame("rom-1"), "IGDB", "Test Game", "arcade",
            [Candidate("same", "First title"), Candidate("SAME", "Duplicate title")]);

        Assert.Single(item!.Candidates);
        Assert.Equal("First title", item.Candidates[0].Name);
    }

    [Fact]
    public void Enqueue_RetainsNoCandidateSearchForSecondStage()
    {
        var queue = new PendingGameReviewQueue();
        var item = queue.Enqueue(CreateGame("rom-1"), "IGDB", "Unmatched Title", "arcade", []);

        Assert.NotNull(item);
        Assert.Empty(item!.Candidates);
        Assert.Equal(1, queue.Count);
        Assert.Null(queue.Enqueue(CreateGame("rom-2"), "", "Test Game", "arcade",
            [Candidate("1", "Test Game")]));
    }

    [Fact]
    public void UpdateCandidates_CanRetainEmptyResultsAndUpdateSearchTerm()
    {
        var queue = new PendingGameReviewQueue();
        var item = queue.Enqueue(CreateGame("rom-1"), "IGDB", "Original Title", "arcade",
            [Candidate("1", "Old Candidate")]);

        Assert.True(queue.UpdateCandidates(item!.ReviewId, [], "Revised Search"));
        Assert.True(queue.TryGet(item.ReviewId, out var refreshed));
        Assert.Empty(refreshed!.Candidates);
        Assert.Equal("Revised Search", refreshed.SearchTerm);
    }

    [Fact]
    public void RemoveAndRemoveForGame_RemoveOnlyRequestedEntries()
    {
        var queue = new PendingGameReviewQueue();
        var firstGame = CreateGame("rom-1");
        var first = queue.Enqueue(firstGame, "IGDB", "Test Game", "arcade",
            [Candidate("1", "Test Game")]);
        queue.Enqueue(firstGame, "MobyGames", "Test Game", "arcade",
            [Candidate("2", "Test Game")]);
        queue.Enqueue(CreateGame("rom-2"), "IGDB", "Other Game", "arcade",
            [Candidate("3", "Other Game")]);

        Assert.True(queue.Remove(first!.ReviewId));
        Assert.Equal(2, queue.Count);
        Assert.Equal(1, queue.RemoveForGame("rom-1"));
        Assert.Single(queue.Snapshot());
        Assert.Equal("rom-2", queue.Snapshot()[0].Game.Id);
    }

    [Fact]
    public void UpdateCandidates_ReplacesCandidateSnapshotForExistingTask()
    {
        var queue = new PendingGameReviewQueue();
        var item = queue.Enqueue(CreateGame("rom-1"), "Steam", "Test Game", "windows",
            [Candidate("1", "Test Game")]);
        var updated = Candidate("1", "Test Game") with
        {
            MediaUrls = new Dictionary<string, string> { ["screenshot"] = "https://example.test/shot.png" }
        };

        Assert.True(queue.UpdateCandidates(item!.ReviewId, [updated]));
        Assert.True(queue.TryGet(item.ReviewId, out var refreshed));
        Assert.Equal("https://example.test/shot.png", refreshed!.Candidates[0].MediaUrls["screenshot"]);
        Assert.False(queue.UpdateCandidates("missing", [updated]));
    }

    [Fact]
    public void MoveToEnd_DefersTaskBehindOtherPendingReviews()
    {
        var queue = new PendingGameReviewQueue();
        var first = queue.Enqueue(CreateGame("rom-1"), "IGDB", "First", "arcade", []);
        queue.Enqueue(CreateGame("rom-2"), "IGDB", "Second", "arcade", []);

        Assert.True(queue.MoveToEnd(first!.ReviewId));
        Assert.Equal("rom-2", queue.Snapshot()[0].Game.Id);
        Assert.False(queue.MoveToEnd("missing"));
    }

    [Fact]
    public void Clear_RemovesAllQueuedTasks()
    {
        var queue = new PendingGameReviewQueue();
        queue.Enqueue(CreateGame("rom-1"), "IGDB", "Test Game", "arcade",
            [Candidate("1", "Test Game")]);
        queue.Enqueue(CreateGame("rom-2"), "MobyGames", "Other Game", "arcade",
            [Candidate("2", "Other Game")]);

        Assert.Equal(2, queue.Clear());
        Assert.Equal(0, queue.Count);
        Assert.Empty(queue.Snapshot());
    }

    [Fact]
    public void TryGet_ReturnsQueuedItemByReviewId()
    {
        var queue = new PendingGameReviewQueue();
        var item = queue.Enqueue(CreateGame("rom-1"), "IGDB", "Test Game", "arcade",
            [Candidate("1", "Test Game")]);

        Assert.True(queue.TryGet(item!.ReviewId, out var found));
        Assert.Same(item, found);
        Assert.False(queue.TryGet("missing", out _));
    }
}
