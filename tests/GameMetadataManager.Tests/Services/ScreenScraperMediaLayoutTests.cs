using GameMetadataManager;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class ScreenScraperMediaLayoutTests
{
    [Theory]
    [InlineData("image", "box-2D", "covers")]
    [InlineData("box3d", "box-3D", "3dboxes")]
    [InlineData("screenshot", "ss", "screenshots")]
    [InlineData("titlescreen", "sstitle", "titlescreens")]
    [InlineData("fanart", "fanart", "fanart")]
    [InlineData("wheel", "wheel", "marquees")]
    [InlineData("wheel-carbon", "wheel-carbon", "Extras/ScreenScraper/wheel-carbon")]
    [InlineData("wheel-steel", "wheel-steel", "Extras/ScreenScraper/wheel-steel")]
    [InlineData("steamgrid", "steamgrid", "Extras/ScreenScraper/steamgrid")]
    [InlineData("bezel-16-9", "bezel-16-9", "Extras/ScreenScraper/bezel")]
    [InlineData("video", "video", "videos")]
    [InlineData("manual", "manuel", "manuals")]
    [InlineData("physicalmedia", "support-2D", "physicalmedia")]
    [InlineData("support-texture", "support-texture", "Extras/ScreenScraper/support-texture")]
    public void RetainedMediaType_MapsToItsConfirmedDirectory(
        string key, string apiName, string directoryName)
    {
        var definition = Assert.Single(ScreenScraperMediaDefinition.All,
            item => item.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
        var category = SourceProviderCatalog.FindCategory("ScreenScraper", key);

        Assert.NotNull(category);
        Assert.Equal(apiName, definition.ApiName);
        Assert.Equal(directoryName, category!.DirectoryName);
        Assert.Equal(key, category.MainMediaKey);

        var root = Path.Combine(Path.GetTempPath(), "GMM-ScreenScraper-Layout");
        var mediaPath = Path.Combine(new[] { root }.Concat(
            directoryName.Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Append("sample" + Path.GetExtension("sample." + definition.Format))).ToArray());

        Assert.Equal(key, MediaDiscoveryService.InferMediaKey(
            mediaPath, "ScreenScraper", root));
        Assert.Same(category, SourceProviderCatalog.FindCategoryByRelativeDirectory(
            "ScreenScraper", directoryName));
    }

    [Fact]
    public void RetainedMediaDefinitions_ContainExactlyTheFourteenApprovedTypes()
    {
        Assert.Equal(14, ScreenScraperMediaDefinition.All.Count);
        Assert.Equal(14, SourceProviderCatalog.Find("ScreenScraper")!.Categories
            .Count(category => category.DirectoryName is not null));
    }

    [Fact]
    public void RootMediaDirectories_UseTheConfirmedScreenScraperLayout()
    {
        var expected = new[]
        {
            "covers", "3dboxes", "screenshots", "titlescreens", "fanart",
            "marquees", "videos", "manuals", "physicalmedia", "Extras", "miximages"
        };

        foreach (var directory in expected)
            Assert.Contains(directory, SourceProviderCatalog.ScreenScraperRootFolders);
    }
}
