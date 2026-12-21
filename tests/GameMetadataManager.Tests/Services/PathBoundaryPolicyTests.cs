using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class PathBoundaryPolicyTests
{
    [Fact]
    public void IsSameOrDescendant_AcceptsDirectoryItself()
    {
        var directory = Path.Combine(Path.GetTempPath(), "GMM", "GameData", "arcade");

        Assert.True(PathBoundaryPolicy.IsSameOrDescendant(directory, directory));
    }

    [Theory]
    [InlineData("ScreenScraper/gamelist.xml")]
    [InlineData("ScreenScraper/covers/game.png")]
    [InlineData("LaunchBox/gamelist.xml")]
    public void IsSameOrDescendant_AcceptsNestedPaths(string relativePath)
    {
        var directory = Path.Combine(Path.GetTempPath(), "GMM", "GameData", "arcade");
        var path = Path.Combine(directory, relativePath.Replace('/', Path.DirectorySeparatorChar));

        Assert.True(PathBoundaryPolicy.IsSameOrDescendant(path, directory));
    }

    [Theory]
    [InlineData("arcade-backup/gamelist.xml")]
    [InlineData("arcade2/ScreenScraper/gamelist.xml")]
    public void IsSameOrDescendant_RejectsSiblingDirectoriesWithSharedPrefix(string relativePath)
    {
        var gameData = Path.Combine(Path.GetTempPath(), "GMM", "GameData");
        var directory = Path.Combine(gameData, "arcade");
        var path = Path.Combine(gameData, relativePath.Replace('/', Path.DirectorySeparatorChar));

        Assert.False(PathBoundaryPolicy.IsSameOrDescendant(path, directory));
    }

    [Fact]
    public void IsSameOrDescendant_RejectsParentAndUnrelatedPaths()
    {
        var directory = Path.Combine(Path.GetTempPath(), "GMM", "GameData", "arcade");
        var parent = Path.GetDirectoryName(directory)!;
        var unrelated = Path.Combine(Path.GetTempPath(), "Other", "gamelist.xml");

        Assert.False(PathBoundaryPolicy.IsSameOrDescendant(parent, directory));
        Assert.False(PathBoundaryPolicy.IsSameOrDescendant(unrelated, directory));
    }

    [Fact]
    public void IsSameOrDescendant_RejectsBlankPaths()
    {
        Assert.False(PathBoundaryPolicy.IsSameOrDescendant(null, "C:\\GameData"));
        Assert.False(PathBoundaryPolicy.IsSameOrDescendant("C:\\GameData\\arcade", null));
        Assert.False(PathBoundaryPolicy.IsSameOrDescendant(" ", "C:\\GameData"));
    }
}
