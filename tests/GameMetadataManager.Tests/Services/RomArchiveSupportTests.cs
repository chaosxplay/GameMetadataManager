using System.IO.Compression;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class RomArchiveSupportTests
{
    [Fact]
    public void TryDetectPlatform_InfersPlatformFromUniqueContainedExtension()
    {
        using var temp = new TemporaryDirectory();
        var zipPath = Path.Combine(temp.Path, "game.zip");
        CreateZip(zipPath, ("nested/Game.arduboy", [1, 2, 3]));

        Assert.Equal("arduboy", RomArchiveSupport.TryDetectPlatform(zipPath)?.Id);
    }

    [Fact]
    public void TryDetectPlatform_MatchesContainedExtensionCaseInsensitivelyAndIgnoresMacMetadata()
    {
        using var temp = new TemporaryDirectory();
        var zipPath = Path.Combine(temp.Path, "game.zip");
        CreateZip(zipPath,
            ("__MACOSX/._Game.nes", [9, 9, 9]),
            ("folder/Game.ARDUBOY", [1, 2, 3]));

        Assert.Equal("arduboy", RomArchiveSupport.TryDetectPlatform(zipPath)?.Id);
    }

    [Fact]
    public void TryDetectPlatform_ReturnsNullWhenContainedExtensionIsAmbiguous()
    {
        using var temp = new TemporaryDirectory();
        var zipPath = Path.Combine(temp.Path, "game.zip");
        CreateZip(zipPath, ("Game.bin", [1, 2, 3]));

        Assert.Null(RomArchiveSupport.TryDetectPlatform(zipPath));
    }

    [Fact]
    public void TryDetectPlatform_ReturnsNullWhenArchiveContainsDifferentPlatforms()
    {
        using var temp = new TemporaryDirectory();
        var zipPath = Path.Combine(temp.Path, "mixed.zip");
        CreateZip(zipPath, ("Game.nes", [1]), ("Game.gba", [2]));

        Assert.Null(RomArchiveSupport.TryDetectPlatform(zipPath));
    }

    [Fact]
    public void TryDetectPlatform_ReturnsNullForInvalidZip()
    {
        using var temp = new TemporaryDirectory();
        var zipPath = Path.Combine(temp.Path, "not-a-zip.zip");
        File.WriteAllText(zipPath, "not a zip archive");

        Assert.Null(RomArchiveSupport.TryDetectPlatform(zipPath));
    }

    [Fact]
    public void GetSingleRomEntryFileName_ReturnsOnlyUsableRomEntryAndIgnoresMacMetadata()
    {
        using var temp = new TemporaryDirectory();
        var zipPath = Path.Combine(temp.Path, "game.zip");
        CreateZip(zipPath,
            ("__MACOSX/._Game.nes", [9, 9, 9]),
            ("metadata/readme.txt", [1]),
            ("roms/Game.nes", [1, 2, 3]));

        Assert.Equal("Game.nes", RomArchiveSupport.GetSingleRomEntryFileName(zipPath));
    }

    [Fact]
    public void GetSingleRomEntryFileName_IgnoresDsStoreAndDirectoryEntries()
    {
        using var temp = new TemporaryDirectory();
        var zipPath = Path.Combine(temp.Path, "game.zip");
        using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            archive.CreateEntry("empty-folder/");
            archive.CreateEntry(".DS_Store");
            var rom = archive.CreateEntry("roms/Game.NES");
            using var stream = rom.Open();
            stream.Write([1, 2, 3]);
        }

        Assert.Equal("Game.NES", RomArchiveSupport.GetSingleRomEntryFileName(zipPath));
    }

    [Fact]
    public void GetSingleRomEntryFileName_ReturnsNullForMultipleRomEntries()
    {
        using var temp = new TemporaryDirectory();
        var zipPath = Path.Combine(temp.Path, "set.zip");
        CreateZip(zipPath,
            ("GameA.nes", [1]),
            ("GameB.nes", [2]));

        Assert.Null(RomArchiveSupport.GetSingleRomEntryFileName(zipPath));
    }

    [Fact]
    public void GetSingleRomEntryFileName_ReturnsNullForNonZipFiles()
    {
        Assert.Null(RomArchiveSupport.GetSingleRomEntryFileName("Game.nes"));
    }

    [Fact]
    public async Task ReadEntryPrefixAsync_ReadsExactPrefixFromUniqueMatchingEntry()
    {
        using var temp = new TemporaryDirectory();
        var zipPath = Path.Combine(temp.Path, "game.zip");
        CreateZip(zipPath, ("folder/Game.nes", [10, 20, 30, 40]));

        var prefix = await RomArchiveSupport.ReadEntryPrefixAsync(zipPath, ".nes", 3);

        Assert.Equal(new byte[] { 10, 20, 30 }, prefix);
    }

    [Fact]
    public async Task ReadEntryPrefixAsync_MatchesExtensionCaseInsensitivelyAndIgnoresMacMetadata()
    {
        using var temp = new TemporaryDirectory();
        var zipPath = Path.Combine(temp.Path, "game.zip");
        CreateZip(zipPath,
            ("__MACOSX/._Game.nes", [9, 9, 9]),
            (".DS_Store", [8]),
            ("folder/Game.NES", [10, 20, 30, 40]));

        var prefix = await RomArchiveSupport.ReadEntryPrefixAsync(zipPath, ".nes", 3);

        Assert.Equal(new byte[] { 10, 20, 30 }, prefix);
    }

    [Fact]
    public async Task ReadEntryPrefixAsync_ReturnsNullWhenMatchingEntryIsAmbiguous()
    {
        using var temp = new TemporaryDirectory();
        var zipPath = Path.Combine(temp.Path, "set.zip");
        CreateZip(zipPath, ("GameA.nes", [1, 2]), ("GameB.nes", [3, 4]));

        Assert.Null(await RomArchiveSupport.ReadEntryPrefixAsync(zipPath, ".nes", 2));
    }

    [Fact]
    public async Task ReadEntryPrefixAsync_ReturnsNullWhenEntryIsTooShort()
    {
        using var temp = new TemporaryDirectory();
        var zipPath = Path.Combine(temp.Path, "game.zip");
        CreateZip(zipPath, ("Game.nes", [1, 2]));

        Assert.Null(await RomArchiveSupport.ReadEntryPrefixAsync(zipPath, ".nes", 3));
    }

    [Fact]
    public async Task ReadEntryPrefixAsync_ReturnsNullForMissingOrInvalidArchives()
    {
        using var temp = new TemporaryDirectory();
        var missingPath = Path.Combine(temp.Path, "missing.zip");
        var invalidPath = Path.Combine(temp.Path, "invalid.zip");
        File.WriteAllText(invalidPath, "not a zip archive");

        Assert.Null(await RomArchiveSupport.ReadEntryPrefixAsync(missingPath, ".nes", 2));
        Assert.Null(await RomArchiveSupport.ReadEntryPrefixAsync(invalidPath, ".nes", 2));
        Assert.Null(await RomArchiveSupport.ReadEntryPrefixAsync(invalidPath, ".nes", 2));
        Assert.Null(await RomArchiveSupport.ReadEntryPrefixAsync("Game.nes", ".nes", 2));
    }

    [Fact]
    public async Task ReadEntryPrefixAsync_PropagatesCancellation()
    {
        using var temp = new TemporaryDirectory();
        var zipPath = Path.Combine(temp.Path, "game.zip");
        CreateZip(zipPath, ("Game.nes", [1, 2, 3]));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            RomArchiveSupport.ReadEntryPrefixAsync(zipPath, ".nes", 2, cancellation.Token));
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
