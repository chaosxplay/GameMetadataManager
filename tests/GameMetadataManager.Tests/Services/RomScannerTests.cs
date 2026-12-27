using System.IO.Compression;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class RomScannerTests
{
    [Fact]
    public async Task ScanAsync_RecursesAndFiltersBySelectedPlatform()
    {
        using var temp = new TemporaryDirectory();
        WriteFile(temp.Path, "GameA.nes");
        WriteFile(temp.Path, Path.Combine("cps1", "GameB.zip"));
        WriteFile(temp.Path, Path.Combine("cps1", "NotNes.gba"));
        WriteFile(temp.Path, Path.Combine("media", "ignored.nes"));
        WriteFile(temp.Path, Path.Combine(".cache", "cached.nes"));

        var games = await new RomScanner().ScanAsync(temp.Path, "fc");

        Assert.Equal(2, games.Count);
        Assert.Equal(
            new[] { "GameA.nes", "GameB.zip" }.OrderBy(name => name, StringComparer.OrdinalIgnoreCase),
            games.Select(game => game.FileName).OrderBy(name => name, StringComparer.OrdinalIgnoreCase));
        Assert.All(games, game => Assert.Equal("fc", game.PlatformId));
        Assert.Contains(games, game => game.RomPath.EndsWith(
            Path.Combine("cps1", "GameB.zip"), StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ScanAsync_PreservesRootAndNestedRomsWithTheSameFileName()
    {
        using var temp = new TemporaryDirectory();
        WriteFile(temp.Path, "GameB.zip");
        WriteFile(temp.Path, Path.Combine("cps1", "GameB.zip"));

        var games = await new RomScanner().ScanAsync(temp.Path, "arcade");

        Assert.Equal(2, games.Count);
        Assert.All(games, game =>
        {
            Assert.Equal("GameB.zip", game.FileName);
            Assert.Equal("arcade", game.PlatformId);
        });
        Assert.Contains(games, game => Path.GetRelativePath(temp.Path, game.RomPath) == "GameB.zip");
        Assert.Contains(games, game => Path.GetRelativePath(temp.Path, game.RomPath) ==
            Path.Combine("cps1", "GameB.zip"));
        Assert.Equal(2, games.Select(game => game.RomPath)
            .Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Theory]
    [InlineData("media")]
    [InlineData("MEDIA")]
    [InlineData("videos")]
    [InlineData("backup")]
    [InlineData("screenshots")]
    [InlineData("bios")]
    [InlineData("cheats")]
    [InlineData("covers")]
    [InlineData("downloaded_images")]
    [InlineData("DOWNLOADED_IMAGES")]
    [InlineData("images")]
    [InlineData("manuals")]
    [InlineData("marquees")]
    [InlineData("saves")]
    [InlineData("states")]
    [InlineData("thumbnails")]
    [InlineData(".cache")]
    [InlineData(".git")]
    [InlineData(".svn")]
    [InlineData(".hg")]
    [InlineData(".skyscraper")]
    [InlineData(".emulationstation")]
    public async Task ScanAsync_IgnoresKnownMediaAndSupportDirectories(string ignoredDirectory)
    {
        using var temp = new TemporaryDirectory();
        WriteFile(temp.Path, Path.Combine("games", "Game.nes"));
        WriteFile(temp.Path, Path.Combine("games", ignoredDirectory, "not-a-rom.nes"));

        var games = await new RomScanner().ScanAsync(temp.Path, "fc");

        var game = Assert.Single(games);
        Assert.Equal("Game.nes", game.FileName);
    }

    [Fact]
    public void PlatformCatalog_OnlyPico8AndTic80DeclarePngAsARomExtension()
    {
        var platforms = PlatformDefinition.All
            .Where(platform => platform.Extensions.Contains(".png", StringComparer.OrdinalIgnoreCase))
            .Select(platform => platform.Id)
            .OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        Assert.Equal(new[] { "pico8", "tic80" }, platforms);
    }

    [Fact]
    public async Task ScanAsync_ExcludesArtworkPngButKeepsPico8AndTic80CartridgesInTheirPlatformFolders()
    {
        using var temp = new TemporaryDirectory();
        WriteFile(temp.Path, "Game.nes");
        WriteFile(temp.Path, "cover.png");
        WriteFile(temp.Path, Path.Combine("pico8", "Cartridge.png"));
        WriteFile(temp.Path, Path.Combine("tic80", "Game.png"));
        WriteFile(temp.Path, Path.Combine("images", "screenshot.png"));

        var games = await new RomScanner().ScanAsync(temp.Path);

        Assert.Equal(new[] { "Cartridge.png", "Game.nes", "Game.png" },
            games.Select(game => game.FileName).OrderBy(name => name, StringComparer.OrdinalIgnoreCase));
        Assert.Contains(games, game => game.PlatformId == "pico8");
        Assert.Contains(games, game => game.PlatformId == "tic80");
        Assert.DoesNotContain(games, game => game.FileName.Equals("cover.png", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(games, game => game.FileName.Equals("screenshot.png", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ScanAsync_ReportsProgressForEachDiscoveredRom()
    {
        using var temp = new TemporaryDirectory();
        WriteFile(temp.Path, "A.nes");
        WriteFile(temp.Path, "B.nes");

        var progress = new RecordingProgress<int>();
        var games = await new RomScanner().ScanAsync(temp.Path, "fc", progress);

        Assert.Equal(2, games.Count);
        Assert.Equal(new[] { 50, 100 }, progress.Values);
    }

    [Fact]
    public async Task ScanAsync_ObservesCancellation()
    {
        using var temp = new TemporaryDirectory();
        WriteFile(temp.Path, "Game.nes");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new RomScanner().ScanAsync(temp.Path, "fc", cancellationToken: cancellation.Token));
    }

    [Fact]
    public async Task ScanAsync_ObservesCancellationDuringProgressCallbacks()
    {
        using var temp = new TemporaryDirectory();
        WriteFile(temp.Path, "A.nes");
        WriteFile(temp.Path, "B.nes");
        using var cancellation = new CancellationTokenSource();
        var progress = new RecordingProgress<int>(cancellation.Cancel);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new RomScanner().ScanAsync(temp.Path, "fc", progress, cancellation.Token));

        Assert.Equal(new[] { 50 }, progress.Values);
    }

    [Fact]
    public async Task ScanAsync_ThrowsForMissingDirectory()
    {
        using var temp = new TemporaryDirectory();
        var missing = Path.Combine(temp.Path, "missing");

        await Assert.ThrowsAsync<DirectoryNotFoundException>(() =>
            new RomScanner().ScanAsync(missing));
    }

    [Fact]
    public async Task ScanAsync_DetectsUniquePlatformFromExtensionWhenNoPlatformIsSelected()
    {
        using var temp = new TemporaryDirectory();
        WriteFile(temp.Path, "Game.arduboy");

        var games = await new RomScanner().ScanAsync(temp.Path);

        var game = Assert.Single(games);
        Assert.Equal("arduboy", game.PlatformId);
    }

    [Fact]
    public async Task ScanAsync_LeavesAmbiguousExtensionUnknownWhenNoPlatformIsSelected()
    {
        using var temp = new TemporaryDirectory();
        WriteFile(temp.Path, "Game.bin");

        var games = await new RomScanner().ScanAsync(temp.Path);

        var game = Assert.Single(games);
        Assert.Equal("unknown", game.PlatformId);
    }

    [Fact]
    public async Task ScanAsync_DetectsPlatformFromSingleRomInsideZipWhenNoPlatformIsSelected()
    {
        using var temp = new TemporaryDirectory();
        var archivePath = Path.Combine(temp.Path, "Game.zip");
        using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("nested/Game.arduboy");
            using var stream = entry.Open();
            stream.Write([1, 2, 3]);
        }

        var games = await new RomScanner().ScanAsync(temp.Path);

        var game = Assert.Single(games);
        Assert.Equal("arduboy", game.PlatformId);
        Assert.Equal("Game.zip", game.FileName);
    }

    private static void WriteFile(string root, string relativePath)
    {
        var path = Path.Combine(root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, []);
    }

    private sealed class RecordingProgress<T>(Action? onReport = null) : IProgress<T>
    {
        public List<T> Values { get; } = [];

        public void Report(T value)
        {
            Values.Add(value);
            onReport?.Invoke();
        }
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "GMM.Tests", Guid.NewGuid().ToString("N"));

        public TemporaryDirectory() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            if (Directory.Exists(Path)) Directory.Delete(Path, recursive: true);
        }
    }
}
