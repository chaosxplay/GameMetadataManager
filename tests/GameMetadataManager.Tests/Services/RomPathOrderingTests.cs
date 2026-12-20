using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class RomPathOrderingTests
{
    [Fact]
    public void OrderSubdirectoriesFirst_PlacesEveryNestedRomBeforeRootLevelRoms()
    {
        using var temp = new TemporaryDirectory();
        var root = Path.Combine(temp.Path, "roms");
        var rootA = CreateGame(root, "Zelda.nes");
        var nestedCps2 = CreateGame(root, Path.Combine("cps2", "GameB.zip"));
        var rootB = CreateGame(root, "Mario.nes");
        var nestedCps1 = CreateGame(root, Path.Combine("cps1", "vertical", "GameA.zip"));

        var ordered = RomPathOrdering.OrderSubdirectoriesFirst(
            [rootA, nestedCps2, rootB, nestedCps1], root);

        Assert.Equal(
            new[]
            {
                Path.Combine("cps1", "vertical", "GameA.zip"),
                Path.Combine("cps2", "GameB.zip"),
                "Mario.nes",
                "Zelda.nes"
            },
            ordered.Select(game => Path.GetRelativePath(root, game.RomPath)));
    }

    [Fact]
    public void OrderSubdirectoriesFirst_PreservesInputOrderWhenRomRootIsNotAvailable()
    {
        var first = new GameMetadata { RomPath = "Zelda.nes", FileName = "Zelda.nes" };
        var second = new GameMetadata { RomPath = Path.Combine("cps1", "GameA.zip"), FileName = "GameA.zip" };

        var ordered = RomPathOrdering.OrderSubdirectoriesFirst([first, second], null);

        Assert.Same(first, ordered[0]);
        Assert.Same(second, ordered[1]);
    }

    private static GameMetadata CreateGame(string root, string relativePath)
    {
        var path = Path.Combine(root, relativePath);
        return new GameMetadata
        {
            RomPath = path,
            FileName = Path.GetFileName(path),
            Name = Path.GetFileNameWithoutExtension(path)
        };
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "GMM.Tests", Guid.NewGuid().ToString("N"));

        public TemporaryDirectory() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
    }
}
