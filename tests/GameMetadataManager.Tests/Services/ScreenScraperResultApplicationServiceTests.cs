using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class ScreenScraperResultApplicationServiceTests
{
    [Fact]
    public void Apply_UpdatesProviderMetadataAndScreenScraperIdentity()
    {
        var game = new GameMetadata();
        var media = new ScreenScraperMediaAsset("box-2d", "https://example.test/cover.png", "us", "en", "png");
        var result = Result() with { MediaAssets = [media] };

        var outcome = ScreenScraperResultApplicationService.Apply(
            game, result, "system-42", new AppSettings());

        Assert.False(outcome.NamePreserved);
        Assert.False(outcome.DescriptionPreserved);
        Assert.Equal("Provider title", game.Name);
        Assert.Equal("Provider synopsis", game.Description);
        Assert.Equal("Studio", game.Developer);
        Assert.Equal("Publisher", game.Publisher);
        Assert.Equal("1994-05-06", game.ReleaseDate);
        Assert.Equal("Action", game.Genre);
        Assert.Equal("1-2", game.Players);
        Assert.Equal("0.8", game.Rating);
        Assert.True(game.HasProviderMetadata);
        Assert.Equal("game-123", game.ScreenScraperGameId);
        Assert.Equal("system-42", game.ScreenScraperSystemId);
        Assert.Equal("ScreenScraper", game.Source);
        Assert.Equal([media], game.ScreenScraperMediaAssets);
    }

    [Fact]
    public void Apply_PreservesLocalizedNameAndSynopsisButStillAppliesOtherMetadata()
    {
        var game = new GameMetadata
        {
            Name = "本地化名称",
            Description = "本地化简介",
            HasLocalizedName = true,
            HasLocalizedDescription = true
        };

        var outcome = ScreenScraperResultApplicationService.Apply(
            game, Result(), "system-1", new AppSettings());

        Assert.True(outcome.NamePreserved);
        Assert.True(outcome.DescriptionPreserved);
        Assert.Equal("本地化名称", game.Name);
        Assert.Equal("本地化简介", game.Description);
        Assert.Equal("Studio", game.Developer);
        Assert.Equal("Publisher", game.Publisher);
    }

    [Fact]
    public void Apply_OverwriteExistingReplacesLocalizedNameAndSynopsis()
    {
        var game = new GameMetadata
        {
            Name = "本地化名称",
            Description = "本地化简介",
            HasLocalizedName = true,
            HasLocalizedDescription = true
        };

        var outcome = ScreenScraperResultApplicationService.Apply(
            game, Result(), "system-1", new AppSettings(), overwriteExisting: true);

        Assert.False(outcome.NamePreserved);
        Assert.False(outcome.DescriptionPreserved);
        Assert.Equal("Provider title", game.Name);
        Assert.Equal("Provider synopsis", game.Description);
    }

    [Fact]
    public void Apply_WhenMetadataCategoryDisabled_OnlyUpdatesScreenScraperIdentityAndMedia()
    {
        var game = new GameMetadata
        {
            Name = "Existing title",
            Description = "Existing synopsis",
            Developer = "Existing studio",
            Rating = "0.6",
            HasProviderMetadata = true
        };
        var settings = new AppSettings();
        settings.SourceDataCategories["ScreenScraper"] = ["image", "screenshot"];
        var media = new ScreenScraperMediaAsset("ss", "https://example.test/screen.jpg", "", "", "jpg");

        ScreenScraperResultApplicationService.Apply(
            game, Result() with { MediaAssets = [media] }, "system-9", settings);

        Assert.Equal("Existing title", game.Name);
        Assert.Equal("Existing synopsis", game.Description);
        Assert.Equal("Existing studio", game.Developer);
        Assert.Equal("0.6", game.Rating);
        Assert.True(game.HasProviderMetadata);
        Assert.Equal("game-123", game.ScreenScraperGameId);
        Assert.Equal("system-9", game.ScreenScraperSystemId);
        Assert.Equal("ScreenScraper", game.Source);
        Assert.Equal([media], game.ScreenScraperMediaAssets);
    }

    [Fact]
    public void Apply_DoesNotEraseExistingMetadataWhenProviderFieldsAreEmpty()
    {
        var game = new GameMetadata
        {
            Name = "Existing title",
            Description = "Existing synopsis",
            Developer = "Existing studio",
            Publisher = "Existing publisher",
            ReleaseDate = "2001",
            Genre = "Puzzle",
            Players = "2",
            Rating = "0.7"
        };
        var emptyResult = new ScreenScraperGame(
            "game-456", "", "", "", "", "", "", "", "", [],
            Array.Empty<ScreenScraperMediaAsset>());

        ScreenScraperResultApplicationService.Apply(
            game, emptyResult, "system-2", new AppSettings());

        Assert.Equal("Existing title", game.Name);
        Assert.Equal("Existing synopsis", game.Description);
        Assert.Equal("Existing studio", game.Developer);
        Assert.Equal("Existing publisher", game.Publisher);
        Assert.Equal("2001", game.ReleaseDate);
        Assert.Equal("Puzzle", game.Genre);
        Assert.Equal("2", game.Players);
        Assert.Equal("0.7", game.Rating);
        Assert.False(game.HasProviderMetadata);
    }

    [Theory]
    [InlineData("0", "0.0")]
    [InlineData("1", "0.1")]
    [InlineData("10", "0.5")]
    [InlineData("19", "1.0")]
    [InlineData("20", "1.0")]
    [InlineData("10.9", "0.5")]
    [InlineData("11", "0.6")]
    [InlineData("-1", "")]
    [InlineData("20.1", "")]
    [InlineData("not-a-score", "")]
    public void NormalizeRating_ConvertsScreenScraperScoreOutOfTwenty(string input, string expected)
    {
        Assert.Equal(expected, ScreenScraperResultApplicationService.NormalizeRating(input));
    }

    [Fact]
    public void Apply_RejectsNullArguments()
    {
        var game = new GameMetadata();
        var result = Result();
        var settings = new AppSettings();

        Assert.Throws<ArgumentNullException>(() =>
            ScreenScraperResultApplicationService.Apply(null!, result, "system", settings));
        Assert.Throws<ArgumentNullException>(() =>
            ScreenScraperResultApplicationService.Apply(game, null!, "system", settings));
        Assert.Throws<ArgumentNullException>(() =>
            ScreenScraperResultApplicationService.Apply(game, result, "system", null!));
    }

    private static ScreenScraperGame Result() => new(
        "game-123",
        "Provider title",
        "Studio",
        "Publisher",
        "1-2",
        "16",
        "Provider synopsis",
        "1994-05-06",
        "Action",
        [],
        Array.Empty<ScreenScraperMediaAsset>());
}
