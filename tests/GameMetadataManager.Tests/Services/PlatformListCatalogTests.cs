using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class PlatformListCatalogTests
{
    [Fact]
    public void Create_ContainsEverySupportedPlatformExactlyOnceInScrapingCategoryOrder()
    {
        var choices = PlatformListCatalog.Create(key => $"localized:{key}", "Choose platform");

        Assert.Equal("Choose platform", choices[0].Name);
        Assert.False(choices[0].IsHeader);

        var platformChoices = choices.Where(choice => !choice.IsHeader && choice.Id.Length > 0).ToArray();
        Assert.Equal(PlatformDefinition.All.Count, platformChoices.Length);
        Assert.Equal(
            PlatformDefinition.All.Select(platform => platform.Id).OrderBy(id => id, StringComparer.OrdinalIgnoreCase),
            platformChoices.Select(choice => choice.Id).OrderBy(id => id, StringComparer.OrdinalIgnoreCase));
        Assert.Equal(
            platformChoices.Length,
            platformChoices.Select(choice => choice.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        var expectedCategoryOrder = new[]
        {
            "PlatformCategory_Arcade",
            "PlatformCategory_Nintendo",
            "PlatformCategory_Sega",
            "PlatformCategory_Sony",
            "PlatformCategory_Microsoft",
            "PlatformCategory_OtherConsoles",
            "PlatformCategory_Computers",
            "PlatformCategory_OtherEmerging"
        }.Where(key => PlatformDefinition.All.Any(platform =>
            PlatformResolutionService.GetPlatformCategoryKey(platform.Id) == key));

        Assert.Equal(
            expectedCategoryOrder.Select(key => $"localized:{key}"),
            choices.Where(choice => choice.IsHeader).Select(choice => choice.Name));

        var allChoices = choices.ToArray();
        for (var index = 0; index < allChoices.Length; index++)
        {
            if (!allChoices[index].IsHeader) continue;

            var categoryPlatforms = allChoices.Skip(index + 1)
                .TakeWhile(choice => !choice.IsHeader)
                .ToArray();

            Assert.NotEmpty(categoryPlatforms);
            Assert.All(categoryPlatforms, choice => Assert.NotEmpty(choice.Id));
            Assert.Equal(
                categoryPlatforms.Select(choice => choice.Name).OrderBy(
                    name => name, StringComparer.CurrentCultureIgnoreCase),
                categoryPlatforms.Select(choice => choice.Name));
        }
    }

    [Fact]
    public void Create_WithUnrecognizedOption_ShowsItAfterAutoDetectAndBeforeCategories()
    {
        var choices = PlatformListCatalog.Create(
            key => key, "Auto-detect", includeUnrecognizedPlatform: true);

        Assert.Equal("Auto-detect", choices[0].Name);
        Assert.True(choices[1].IsUnrecognized);
        Assert.Equal("unknown", choices[1].Id);
        Assert.Equal("Platform_Unrecognized", choices[1].Name);
        Assert.True(choices[2].IsHeader);
    }

    [Fact]
    public void CreatePlatformChoices_ContainsTheSameCategorizedPlatformsWithoutPlaceholders()
    {
        var scrapeChoices = PlatformListCatalog.Create(
            key => key, "Auto-detect", includeUnrecognizedPlatform: true);
        var fuzzyChoices = PlatformListCatalog.CreatePlatformChoices(key => key);

        Assert.Equal(
            scrapeChoices.Where(choice => !choice.IsHeader && !choice.IsUnrecognized && choice.Id.Length > 0)
                .Select(choice => (choice.Id, choice.Name)),
            fuzzyChoices.Where(choice => !choice.IsHeader).Select(choice => (choice.Id, choice.Name)));
        Assert.DoesNotContain(fuzzyChoices, choice => choice.IsUnrecognized);
        Assert.DoesNotContain(fuzzyChoices, choice => choice.Id.Length == 0 && !choice.IsHeader);
        Assert.Equal(
            scrapeChoices.Where(choice => choice.IsHeader).Select(choice => choice.Name),
            fuzzyChoices.Where(choice => choice.IsHeader).Select(choice => choice.Name));
    }

    [Fact]
    public void Create_UsesOnlyThePlaceholderTextAsSelectorSpecificContent()
    {
        var scraping = PlatformListCatalog.Create(key => key, "Scraping placeholder");
        var localization = PlatformListCatalog.Create(key => key, "Translation placeholder");

        Assert.Equal(
            scraping.Skip(1).Select(choice => (choice.Id, choice.Name, choice.IsHeader)),
            localization.Skip(1).Select(choice => (choice.Id, choice.Name, choice.IsHeader)));
        Assert.Equal("Scraping placeholder", scraping[0].Name);
        Assert.Equal("Translation placeholder", localization[0].Name);
    }
}
