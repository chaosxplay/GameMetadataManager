using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class ProviderCandidateMatchingServiceTests
{
    [Fact]
    public async Task SearchCandidatesAsync_SearchesEveryTitleVariantAndDeduplicatesIdsCaseInsensitively()
    {
        var calls = new List<string>();
        var logs = new List<string>();
        var service = CreateService(logs);
        var game = new GameMetadata { Name = "Sonic the Hedgehog" };

        var result = await service.SearchCandidatesAsync(
            game,
            "Sonic the Hedgehog (USA)",
            "nes",
            (term, _) =>
            {
                calls.Add(term);
                IReadOnlyList<string> matches = calls.Count == 1
                    ? ["shared", "first-only", ""]
                    : ["SHARED", "second-only", ""];
                return Task.FromResult(matches);
            },
            item => item,
            item => item,
            CancellationToken.None);

        Assert.Equal(["Sonic the Hedgehog USA", "Sonic the Hedgehog"], calls);
        Assert.Equal(["shared", "first-only", "", "second-only", ""], result);
        Assert.Equal(2, logs.Count);
    }

    [Fact]
    public async Task SearchCandidatesAsync_PropagatesCancellationBeforeNextSearchTerm()
    {
        using var cancellation = new CancellationTokenSource();
        var calls = new List<string>();
        var service = CreateService();
        var game = new GameMetadata { Name = "Sonic the Hedgehog" };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.SearchCandidatesAsync(
                game,
                "Sonic the Hedgehog (USA)",
                "nes",
                (term, _) =>
                {
                    calls.Add(term);
                    cancellation.Cancel();
                    return Task.FromResult<IReadOnlyList<string>>(["candidate"]);
                },
                item => item,
                item => item,
                cancellation.Token));

        Assert.Single(calls);
    }

    [Fact]
    public void SelectCandidate_ReturnsNull_WhenCandidateListIsEmpty()
    {
        var resolverCalled = false;
        var service = new ProviderCandidateMatchingService(
            _ => { },
            (_, _) =>
            {
                resolverCalled = true;
                return "candidate-1";
            });

        var result = service.SelectCandidate([], "Sonic", "ScreenScraper", null, new GameMetadata());

        Assert.Null(result);
        Assert.False(resolverCalled);
    }

    [Fact]
    public void SelectCandidate_UsesStoredManualSelectionBeforeAutomaticMatching()
    {
        var selected = Candidate("candidate-jp", "Sonic the Hedgehog (Japan)");
        var automaticExact = Candidate("candidate-us", "Sonic the Hedgehog");
        var logs = new List<string>();
        var service = new ProviderCandidateMatchingService(
            logs.Add,
            (_, provider) =>
            {
                Assert.Equal("ScreenScraper", provider);
                return "CANDIDATE-JP";
            });

        var result = service.SelectCandidate(
            [automaticExact, selected],
            "Sonic the Hedgehog",
            "ScreenScraper",
            ["Sonic the Hedgehog"],
            new GameMetadata { Name = "Sonic the Hedgehog" });

        Assert.Same(selected, result);
        Assert.Single(logs);
    }

    [Fact]
    public void SelectCandidate_DoesNotFallBackToAutomaticMatch_WhenStoredSelectionIsMissing()
    {
        var exact = Candidate("candidate-us", "Sonic the Hedgehog");
        var logs = new List<string>();
        var service = new ProviderCandidateMatchingService(
            logs.Add,
            (_, _) => "deleted-candidate");

        var result = service.SelectCandidate(
            [exact],
            "Sonic the Hedgehog",
            "ScreenScraper",
            ["Sonic the Hedgehog"],
            new GameMetadata { Name = "Sonic the Hedgehog" });

        Assert.Null(result);
        Assert.Single(logs);
    }

    [Fact]
    public void SelectCandidate_SelectsOnlyOneUniqueExactMatch()
    {
        var exact = Candidate("candidate-1", "Sonic the Hedgehog");
        var fuzzy = Candidate("candidate-2", "Sonic Hedgehog Adventure");
        var service = CreateService();

        var result = service.SelectCandidate(
            [fuzzy, exact],
            "Sonic the Hedgehog",
            "ScreenScraper",
            ["Sonic the Hedgehog"],
            null);

        Assert.Same(exact, result);
    }

    [Fact]
    public void SelectCandidate_SkipsAmbiguousAndFuzzyOnlyResults()
    {
        var us = Candidate("us", "Sonic the Hedgehog");
        var jp = Candidate("jp", "Sonic the Hedgehog");
        var logs = new List<string>();
        var service = CreateService(logs);

        var ambiguous = service.SelectCandidate(
            [us, jp], "Sonic the Hedgehog", "ScreenScraper",
            ["Sonic the Hedgehog"], null);
        var fuzzy = service.SelectCandidate(
            [Candidate("fuzzy", "Sonic Hedgehog Adventure")],
            "Sonic the Hedgehog", "ScreenScraper",
            ["Sonic the Hedgehog"], null);

        Assert.Null(ambiguous);
        Assert.Null(fuzzy);
        Assert.Equal(4, logs.Count);
    }

    [Fact]
    public void Constructor_RejectsNullCallbacks()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new ProviderCandidateMatchingService(null!, (_, _) => null));
        Assert.Throws<ArgumentNullException>(() =>
            new ProviderCandidateMatchingService(_ => { }, null!));
    }

    private static ProviderCandidateMatchingService CreateService(List<string>? logs = null) =>
        new((logs ?? []).Add, (_, _) => null);

    private static ScreenScraperGame Candidate(string id, string name) =>
        new(
            id, name, "", "", "", "", "", "", "",
            [], Array.Empty<ScreenScraperMediaAsset>());
}
