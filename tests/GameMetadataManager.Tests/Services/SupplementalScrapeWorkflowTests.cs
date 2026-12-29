using System.Net;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class SupplementalScrapeWorkflowTests
{
    [Fact]
    public void ToCandidate_MapsProviderFieldsAndNormalizesOnlySupportedHttpArtwork()
    {
        var game = new ScreenScraperGame(
            "candidate-1",
            "Example Game",
            "Example Developer",
            "Example Publisher",
            "1-2",
            "0.8",
            "Description",
            "1994-05-12",
            "Action",
            ["Alternate Title"],
            [
                new ScreenScraperMediaAsset("sstitle", "https://example.test/title.png", "", "", ""),
                new ScreenScraperMediaAsset("box-2d", "https://example.test/cover.png", "", "", ""),
                new ScreenScraperMediaAsset("ss", "https://example.test/screenshot.png", "", "", ""),
                new ScreenScraperMediaAsset("screenshot", "https://example.test/second-screenshot.png", "", "", ""),
                new ScreenScraperMediaAsset("wheel", "https://example.test/logo.png", "", "", ""),
                new ScreenScraperMediaAsset("fanart", "file:///local/fanart.png", "", "", ""),
                new ScreenScraperMediaAsset("unknown", "https://example.test/unknown.png", "", "", "")
            ],
            "USA",
            "English",
            "fuzzy",
            "Example Game",
            0.91,
            0.42);

        var result = SupplementalCandidatePreviewService.ToCandidate(game);

        Assert.Equal("candidate-1", result.Id);
        Assert.Equal("Example Game", result.Name);
        Assert.Equal("Example Developer", result.Developer);
        Assert.Equal("Example Publisher", result.Publisher);
        Assert.Equal("1994-05-12", result.ReleaseDate);
        Assert.Equal("USA", result.Region);
        Assert.Equal("English", result.Language);
        Assert.Equal(new[] { "Alternate Title" }, result.AlternateNames);
        Assert.Equal(0.91, result.MatchScore);
        Assert.Equal("Example Game", result.MatchedTitle);
        Assert.Equal("https://example.test/title.png", result.MediaUrls["titlescreen"]);
        Assert.Equal("https://example.test/cover.png", result.MediaUrls["image"]);
        Assert.Equal("https://example.test/screenshot.png", result.MediaUrls["screenshot"]);
        Assert.Equal("https://example.test/logo.png", result.MediaUrls["logo"]);
        Assert.Equal(4, result.MediaUrls.Count);
    }

    [Fact]
    public void ToCandidate_MapsSteamGridDbGridArtworkToPreviewImage()
    {
        var game = new ScreenScraperGame(
            "steamgrid-1", "SteamGrid Game", "", "", "", "", "", "", "", [],
            [new ScreenScraperMediaAsset("steamgrid", "https://example.test/grid.png", "", "", "")]);

        var result = SupplementalCandidatePreviewService.ToCandidate(game);

        Assert.Equal("https://example.test/grid.png", result.MediaUrls["image"]);
    }

    [Fact]
    public void ToReviewMediaAssets_MapsScreenshotAliasAndRejectsNonHttpUrls()
    {
        var media = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["screenshot"] = "https://example.test/screenshot.jpg",
            ["cover"] = "https://example.test/cover.png",
            ["local"] = "file:///tmp/local.png",
            ["ftp"] = "ftp://example.test/image.png"
        };

        var result = SupplementalCandidateSearchService.ToReviewMediaAssets(media);

        Assert.Equal(2, result.Count);
        Assert.Contains(result, item =>
            item.Type == "ss" && item.Url == "https://example.test/screenshot.jpg");
        Assert.Contains(result, item =>
            item.Type == "cover" && item.Url == "https://example.test/cover.png");
    }

    [Fact]
    public async Task ExternalProviderBatch_ContinuesAfterPerGameFailureAndNotFound()
    {
        var games = new[]
        {
            new GameMetadata { Name = "Temporary Failure" },
            new GameMetadata { Name = "No Match" }
        };
        var lookupOrder = new List<string>();
        var progress = new List<int>();
        var gameStatuses = new List<string>();
        var logs = new List<string>();
        var service = new ExternalProviderBatchService();

        var result = await service.ExecuteAsync(
            games,
            "MobyGames",
            (game, index, _) =>
            {
                lookupOrder.Add(game.Name);
                if (index == 0)
                    throw new InvalidOperationException("temporary provider error");
                return Task.FromResult(new ExternalProviderLookupOutcome("No Match", null));
            },
            (_, _, _) => Task.CompletedTask,
            (game, current, total) => gameStatuses.Add($"{game.Name}:{current}/{total}"),
            progress.Add,
            logs.Add,
            CancellationToken.None);

        Assert.Equal(new[] { "Temporary Failure", "No Match" }, lookupOrder);
        Assert.Equal(0, result.Succeeded);
        Assert.Equal(1, result.NotFound);
        Assert.Single(result.Failures);
        Assert.Contains("Temporary Failure", result.Failures[0]);
        Assert.False(result.Cancelled);
        Assert.Equal(new[] { 1, 2 }, progress);
        Assert.Equal(new[] { "Temporary Failure:1/2", "No Match:2/2" }, gameStatuses);
        Assert.Contains(logs, message => message.Contains("No Match", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ExternalProviderBatch_PreservesCompletedWorkWhenCancelledBetweenGames()
    {
        using var cancellation = new CancellationTokenSource();
        var games = new[]
        {
            new GameMetadata { Name = "First" },
            new GameMetadata { Name = "Second" }
        };
        var lookupOrder = new List<string>();
        var progress = new List<int>();
        var service = new ExternalProviderBatchService();

        var result = await service.ExecuteAsync(
            games,
            "MobyGames",
            (game, _, _) =>
            {
                lookupOrder.Add(game.Name);
                cancellation.Cancel();
                return Task.FromResult(new ExternalProviderLookupOutcome("First", null));
            },
            (_, _, _) => Task.CompletedTask,
            (_, _, _) => { },
            progress.Add,
            _ => { },
            cancellation.Token);

        Assert.Equal(new[] { "First" }, lookupOrder);
        Assert.Equal(1, result.NotFound);
        Assert.True(result.Cancelled);
        Assert.Equal(new[] { 1 }, progress);
    }

    [Fact]
    public async Task ExternalProviderBatch_StopsAfterAuthenticationFailure()
    {
        var games = new[]
        {
            new GameMetadata { Name = "Unauthorized" },
            new GameMetadata { Name = "Must Not Run" }
        };
        var lookupOrder = new List<string>();
        var progress = new List<int>();
        var service = new ExternalProviderBatchService();

        var result = await service.ExecuteAsync(
            games,
            "MobyGames",
            (game, _, _) =>
            {
                lookupOrder.Add(game.Name);
                throw new HttpRequestException(
                    "Unauthorized", null, HttpStatusCode.Unauthorized);
            },
            (_, _, _) => Task.CompletedTask,
            (_, _, _) => { },
            progress.Add,
            _ => { },
            CancellationToken.None);

        Assert.Equal(new[] { "Unauthorized" }, lookupOrder);
        Assert.Single(result.Failures);
        Assert.Equal(0, result.NotFound);
        Assert.False(result.Cancelled);
        Assert.Equal(new[] { 1 }, progress);
    }

    [Fact]
    public async Task ExternalProviderBatch_EmptySelectionReturnsEmptyResult()
    {
        var service = new ExternalProviderBatchService();
        var lookupCalled = false;

        var result = await service.ExecuteAsync(
            [],
            "MobyGames",
            (_, _, _) =>
            {
                lookupCalled = true;
                return Task.FromResult(new ExternalProviderLookupOutcome("", null));
            },
            (_, _, _) => Task.CompletedTask,
            (_, _, _) => { },
            _ => { },
            _ => { },
            CancellationToken.None);

        Assert.False(lookupCalled);
        Assert.Equal(0, result.Succeeded);
        Assert.Equal(0, result.NotFound);
        Assert.Empty(result.Failures);
        Assert.False(result.Cancelled);
    }
}
