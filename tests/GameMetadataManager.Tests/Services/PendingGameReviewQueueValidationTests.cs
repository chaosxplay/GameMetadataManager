using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class PendingGameReviewQueueValidationTests
{
    private static GameMetadata CreateGame(string id) => new()
    {
        Id = id,
        Name = "Validation Game",
        RomPath = "C:/roms/validation.zip",
        FileName = "validation.zip",
        PlatformId = "arcade"
    };

    private static PendingGameReviewCandidate Candidate(string id, string name) => new(
        id, name, "", "", "", "", "", "", "", "", "", [],
        new Dictionary<string, string>(), 0.8, name);

    [Theory]
    [InlineData("", "IGDB", "Game")]
    [InlineData("   ", "IGDB", "Game")]
    [InlineData("rom-1", "", "Game")]
    [InlineData("rom-1", "   ", "Game")]
    [InlineData("rom-1", "IGDB", "")]
    [InlineData("rom-1", "IGDB", "   ")]
    public void Enqueue_RejectsEntriesWithoutRequiredIdentity(
        string gameId, string provider, string searchTerm)
    {
        var queue = new PendingGameReviewQueue();

        var result = queue.Enqueue(CreateGame(gameId), provider, searchTerm, "arcade",
            [Candidate("1", "Candidate")]);

        Assert.Null(result);
        Assert.Empty(queue.Snapshot());
        Assert.Equal(0, queue.Count);
    }

    [Fact]
    public void Enqueue_RejectsNullGameAndCandidateSequence()
    {
        var queue = new PendingGameReviewQueue();

        Assert.Throws<ArgumentNullException>(() =>
            queue.Enqueue(null!, "IGDB", "Game", "arcade", []));
        Assert.Throws<ArgumentNullException>(() =>
            queue.Enqueue(CreateGame("rom-1"), "IGDB", "Game", "arcade", null!));
        Assert.Empty(queue.Snapshot());
    }

    [Fact]
    public void Enqueue_FiltersMalformedCandidatesAndDeduplicatesIdsIgnoringCase()
    {
        var queue = new PendingGameReviewQueue();
        var item = queue.Enqueue(CreateGame("rom-1"), "IGDB", "Game", "arcade",
        [
            Candidate("valid", "Valid Candidate"),
            Candidate("", "Missing ID"),
            Candidate("missing-name", " "),
            Candidate("VALID", "Duplicate Candidate"),
            Candidate("another", "Another Candidate")
        ]);

        Assert.NotNull(item);
        Assert.Equal(2, item!.Candidates.Count);
        Assert.Equal(new[] { "valid", "another" },
            item.Candidates.Select(candidate => candidate.Id));
        Assert.Equal("Valid Candidate", item.Candidates[0].Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void UpdateCandidates_LeavesPreviousSearchTermWhenReplacementIsBlank(string? replacementTerm)
    {
        var queue = new PendingGameReviewQueue();
        var item = queue.Enqueue(CreateGame("rom-1"), "IGDB", "Original Search", "arcade",
            [Candidate("old", "Old Candidate")]);

        Assert.True(queue.UpdateCandidates(item!.ReviewId,
            [Candidate("new", "New Candidate")], replacementTerm));

        Assert.True(queue.TryGet(item.ReviewId, out var updated));
        Assert.Equal("Original Search", updated!.SearchTerm);
        Assert.Equal("new", Assert.Single(updated.Candidates).Id);
    }

    [Fact]
    public void UpdateCandidates_RejectsNullCandidateSequenceWithoutChangingExistingEntry()
    {
        var queue = new PendingGameReviewQueue();
        var item = queue.Enqueue(CreateGame("rom-1"), "IGDB", "Original Search", "arcade",
            [Candidate("old", "Old Candidate")]);

        Assert.Throws<ArgumentNullException>(() =>
            queue.UpdateCandidates(item!.ReviewId, null!));

        Assert.True(queue.TryGet(item!.ReviewId, out var unchanged));
        Assert.Equal("Original Search", unchanged!.SearchTerm);
        Assert.Equal("old", Assert.Single(unchanged.Candidates).Id);
    }

    [Fact]
    public void RemoveForGame_IsCaseInsensitiveAndDoesNotRemoveOtherGames()
    {
        var queue = new PendingGameReviewQueue();
        queue.Enqueue(CreateGame("ROM-ONE"), "IGDB", "First", "arcade", []);
        queue.Enqueue(CreateGame("rom-two"), "IGDB", "Second", "arcade", []);

        Assert.Equal(1, queue.RemoveForGame("rom-one"));
        Assert.Equal("rom-two", Assert.Single(queue.Snapshot()).Game.Id);
    }
}
