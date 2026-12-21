using System.IO.Compression;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class GameNameMatcherSearchTermsTests
{
    [Fact]
    public void BuildSearchTerms_CombinesFallbackRomFilenameAndMetadataNameInStableDistinctOrder()
    {
        using var temp = new TemporaryDirectory();
        var game = new GameMetadata
        {
            RomPath = Path.Combine(temp.Path, "Game_B.zip"),
            FileName = "Game_B.zip",
            Name = "Game B"
        };

        var terms = GameNameMatcher.BuildSearchTerms(
            game, "Game B (USA)", "nes");

        Assert.Equal(["Game B USA", "Game B"], terms);
    }

    [Fact]
    public void BuildSearchTerms_UsesSingleRomEntryFilenameAsSearchFallback()
    {
        using var temp = new TemporaryDirectory();
        var archivePath = Path.Combine(temp.Path, "Archive.zip");
        CreateZip(archivePath, ("nested/Inner Game.nes", [1, 2, 3]));
        var game = new GameMetadata
        {
            RomPath = archivePath,
            FileName = "Archive.zip",
            Name = "Localized Game Name"
        };

        var terms = GameNameMatcher.BuildSearchTerms(game, "", "nes");

        Assert.Equal(
            ["Archive", "Inner Game", "Localized Game Name"],
            terms);
    }

    [Fact]
    public void BuildSearchTerms_DoesNotUseInnerNamesFromMultiRomArchives()
    {
        using var temp = new TemporaryDirectory();
        var archivePath = Path.Combine(temp.Path, "ArcadeSet.zip");
        CreateZip(archivePath,
            ("roms/Inner Game A.nes", [1]),
            ("roms/Inner Game B.nes", [2]));
        var game = new GameMetadata
        {
            RomPath = archivePath,
            FileName = "ArcadeSet.zip",
            Name = "Arcade Set"
        };

        var terms = GameNameMatcher.BuildSearchTerms(game, "", "arcade");

        Assert.Contains("ArcadeSet", terms);
        Assert.Contains("Arcade Set", terms);
        Assert.DoesNotContain("Inner Game A", terms);
        Assert.DoesNotContain("Inner Game B", terms);
    }

    private static void CreateZip(
        string path, params (string EntryName, byte[] Data)[] entries)
    {
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var item in entries)
        {
            var entry = archive.CreateEntry(item.EntryName);
            using var stream = entry.Open();
            stream.Write(item.Data);
        }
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
