using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class ProviderGamelistPathPolicyTests
{
    [Fact]
    public void IsProviderGamelistPath_RecognizesEveryCatalogProvider()
    {
        foreach (var provider in SourceProviderCatalog.All)
        {
            var path = AppPaths.GetGamelistPath("arcade", provider.Name);

            Assert.True(
                ProviderGamelistPathPolicy.IsProviderGamelistPath(path, ["arcade"]),
                $"Expected provider path to be recognized: {provider.Name}");
        }
    }

    [Fact]
    public void IsProviderGamelistPath_UsesExactGitHubRawProviderFolderName()
    {
        var actualProviderPath = AppPaths.GetGamelistPath("arcade", "GitHub Raw");
        var legacyMisspelledPath = AppPaths.GetGamelistPath("arcade", "GitHubRaw");

        Assert.True(ProviderGamelistPathPolicy.IsProviderGamelistPath(actualProviderPath, ["arcade"]));
        Assert.False(ProviderGamelistPathPolicy.IsProviderGamelistPath(legacyMisspelledPath, ["arcade"]));
    }

    [Fact]
    public void IsProviderGamelistPath_RecognizesCurrentCustomPlatformFolder()
    {
        var path = AppPaths.GetGamelistPath("custom-arcade-folder", "ScreenScraper");

        Assert.True(ProviderGamelistPathPolicy.IsProviderGamelistPath(
            path, ["arcade"], "custom-arcade-folder"));
    }

    [Fact]
    public void IsProviderGamelistPath_RecognizesPerGameStorageFolderFromMixedDirectory()
    {
        var path = AppPaths.GetGamelistPath("cps1", "ScreenScraper");

        Assert.True(ProviderGamelistPathPolicy.IsProviderGamelistPath(
            path, ["arcade"], additionalDataFolders: ["cps1", "mame"]));
    }

    [Fact]
    public void IsProviderGamelistPath_RejectsBlankAndUnrelatedPaths()
    {
        Assert.False(ProviderGamelistPathPolicy.IsProviderGamelistPath(null, ["arcade"]));
        Assert.False(ProviderGamelistPathPolicy.IsProviderGamelistPath(" ", ["arcade"]));
        Assert.False(ProviderGamelistPathPolicy.IsProviderGamelistPath(
            Path.Combine(Path.GetTempPath(), "gamelist.xml"), ["arcade"]));
    }
}
