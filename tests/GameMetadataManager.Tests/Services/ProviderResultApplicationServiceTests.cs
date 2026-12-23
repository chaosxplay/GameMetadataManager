using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class ProviderResultApplicationServiceTests
{
    [Fact]
    public void Apply_PreservesCjkNameAndDescriptionWhileApplyingOtherMetadata()
    {
        var game = new GameMetadata
        {
            Name = "中文游戏名称",
            Description = "这是本地化简介",
            Developer = "旧开发商"
        };

        var outcome = ProviderResultApplicationService.Apply(
            game, "LaunchBox", Result(), new AppSettings());

        Assert.True(outcome.NamePreserved);
        Assert.True(outcome.DescriptionPreserved);
        Assert.Equal("中文游戏名称", game.Name);
        Assert.Equal("这是本地化简介", game.Description);
        Assert.Equal("New Studio", game.Developer);
        Assert.Equal("New Publisher", game.Publisher);
        Assert.Equal("1998-01-02", game.ReleaseDate);
        Assert.Equal("Action", game.Genre);
        Assert.Equal("1-2", game.Players);
        Assert.Equal("0.8", game.Rating);
        Assert.True(game.HasProviderMetadata);
    }

    [Fact]
    public void Apply_PreservesExplicitlyLocalizedLatinText()
    {
        var game = new GameMetadata
        {
            Name = "Localized title",
            Description = "Translated description",
            HasLocalizedName = true,
            HasLocalizedDescription = true
        };

        var outcome = ProviderResultApplicationService.Apply(
            game, "LaunchBox", Result(), new AppSettings());

        Assert.True(outcome.NamePreserved);
        Assert.True(outcome.DescriptionPreserved);
        Assert.Equal("Localized title", game.Name);
        Assert.Equal("Translated description", game.Description);
    }

    [Fact]
    public void Apply_OverwriteExistingReplacesLocalizedText()
    {
        var game = new GameMetadata
        {
            Name = "本地名称",
            Description = "本地简介",
            HasLocalizedName = true,
            HasLocalizedDescription = true
        };

        var outcome = ProviderResultApplicationService.Apply(
            game, "LaunchBox", Result(), new AppSettings(), overwriteExisting: true);

        Assert.False(outcome.NamePreserved);
        Assert.False(outcome.DescriptionPreserved);
        Assert.Equal("Provider title", game.Name);
        Assert.Equal("Provider description", game.Description);
    }

    [Fact]
    public void Apply_WhenMetadataCategoryDisabled_OnlyUpdatesProviderIdentity()
    {
        var game = new GameMetadata
        {
            Name = "Existing title",
            Description = "Existing description",
            Developer = "Existing studio",
            Rating = "0.5"
        };
        var settings = new AppSettings();
        settings.SourceDataCategories["LaunchBox"] = ["image", "screenshot"];

        ProviderResultApplicationService.Apply(game, "LaunchBox", Result(), settings);

        Assert.Equal("Existing title", game.Name);
        Assert.Equal("Existing description", game.Description);
        Assert.Equal("Existing studio", game.Developer);
        Assert.Equal("0.5", game.Rating);
        Assert.False(game.HasProviderMetadata);
        Assert.Equal("launchbox-id", game.SourceGameIds["LaunchBox"]);
        Assert.Equal("LaunchBox", game.Source);
    }

    [Fact]
    public void Apply_UpdatesOnlyNonEmptyMetadataAndKeepsOtherProviderIds()
    {
        var game = new GameMetadata
        {
            Name = "Existing title",
            Description = "Existing description",
            Developer = "Existing studio",
            Publisher = "Existing publisher",
            ReleaseDate = "2000",
            Genre = "Puzzle",
            Players = "1",
            Rating = "0.6",
            Source = "ScreenScraper"
        };
        game.SourceGameIds["ScreenScraper"] = "ss-123";
        var result = new ExternalScrapeResult(
            "launchbox-id", "", " ", "", "", "", "", "", "",
            new Dictionary<string, string>());

        ProviderResultApplicationService.Apply(game, "LaunchBox", result, new AppSettings());

        Assert.Equal("Existing title", game.Name);
        Assert.Equal("Existing description", game.Description);
        Assert.Equal("Existing studio", game.Developer);
        Assert.Equal("Existing publisher", game.Publisher);
        Assert.Equal("2000", game.ReleaseDate);
        Assert.Equal("Puzzle", game.Genre);
        Assert.Equal("1", game.Players);
        Assert.Equal("0.6", game.Rating);
        Assert.False(game.HasProviderMetadata);
        Assert.Equal("ss-123", game.SourceGameIds["ScreenScraper"]);
        Assert.Equal("launchbox-id", game.SourceGameIds["LaunchBox"]);
        Assert.Equal("LaunchBox", game.Source);
    }

    [Theory]
    [InlineData("80", "0.8")]
    [InlineData("0.84", "0.8")]
    [InlineData("0.85", "0.9")]
    [InlineData("1", "1.0")]
    [InlineData("100", "1.0")]
    [InlineData("0", "0.0")]
    [InlineData("-1", "")]
    [InlineData("101", "")]
    [InlineData("not-a-rating", "")]
    public void Apply_NormalizesProviderRating(string input, string expected)
    {
        var game = new GameMetadata();
        var result = Result() with { Rating = input };

        ProviderResultApplicationService.Apply(game, "LaunchBox", result, new AppSettings());

        Assert.Equal(expected, game.Rating);
    }

    private static ExternalScrapeResult Result() => new(
        "launchbox-id",
        "Provider title",
        "Provider description",
        "New Studio",
        "New Publisher",
        "1998-01-02",
        "Action",
        "1-2",
        "80",
        new Dictionary<string, string>());
}
