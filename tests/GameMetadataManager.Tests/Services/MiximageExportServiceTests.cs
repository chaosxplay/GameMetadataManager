using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class MiximageExportServiceTests
{
    private readonly MiximageExportService _service = new();

    [Fact]
    public async Task ExportAsync_CopiesIntoEsDeSystemMiximagesAndPreservesRomSubdirectory()
    {
        using var temp = new TemporaryDirectory();
        var source = Path.Combine(temp.Path, "GMM", "ScreenScraper", "miximages", "cps1", "Game.png");
        var mediaRoot = Path.Combine(temp.Path, "downloaded_media");
        Directory.CreateDirectory(Path.GetDirectoryName(source)!);
        Directory.CreateDirectory(mediaRoot);
        var content = new byte[] { 1, 2, 3, 4, 5 };
        await File.WriteAllBytesAsync(source, content);

        var result = await _service.ExportAsync(
            source, mediaRoot, "arcade", "cps1", overwriteExisting: false);

        var expected = Path.Combine(mediaRoot, "arcade", "miximages", "cps1", "Game.png");
        Assert.Equal(MiximageExportStatus.Exported, result.Status);
        Assert.Equal(Path.GetFullPath(expected), Path.GetFullPath(result.DestinationPath));
        Assert.Equal(content, await File.ReadAllBytesAsync(expected));
    }

    [Fact]
    public async Task ExportAsync_SkipsExistingDestinationWhenOverwriteIsDisabled()
    {
        using var temp = new TemporaryDirectory();
        var source = Path.Combine(temp.Path, "source.png");
        var mediaRoot = Path.Combine(temp.Path, "downloaded_media");
        var destination = Path.Combine(mediaRoot, "arcade", "miximages", "Game.png");
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        await File.WriteAllBytesAsync(source, [1, 2, 3]);
        await File.WriteAllBytesAsync(destination, [9, 8, 7]);

        var result = await _service.ExportAsync(source, mediaRoot, "arcade", null, overwriteExisting: false);

        Assert.Equal(MiximageExportStatus.SkippedExisting, result.Status);
        Assert.Equal(new byte[] { 9, 8, 7 }, await File.ReadAllBytesAsync(destination));
    }

    [Fact]
    public async Task ExportAsync_OverwritesExistingDestinationWhenEnabled()
    {
        using var temp = new TemporaryDirectory();
        var source = Path.Combine(temp.Path, "source.png");
        var mediaRoot = Path.Combine(temp.Path, "downloaded_media");
        var destination = Path.Combine(mediaRoot, "arcade", "miximages", "Game.png");
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        await File.WriteAllBytesAsync(source, [1, 2, 3]);
        await File.WriteAllBytesAsync(destination, [9, 8, 7]);

        var result = await _service.ExportAsync(source, mediaRoot, "arcade", null, overwriteExisting: true);

        Assert.Equal(MiximageExportStatus.Exported, result.Status);
        Assert.Equal(new byte[] { 1, 2, 3 }, await File.ReadAllBytesAsync(destination));
    }

    [Fact]
    public async Task ExportAsync_RejectsRomRelativePathTraversal()
    {
        using var temp = new TemporaryDirectory();
        var source = Path.Combine(temp.Path, "source.png");
        var mediaRoot = Path.Combine(temp.Path, "downloaded_media");
        Directory.CreateDirectory(mediaRoot);
        await File.WriteAllBytesAsync(source, [1, 2, 3]);

        var result = await _service.ExportAsync(source, mediaRoot, "arcade", Path.Combine("..", "..", "escape"), overwriteExisting: false);

        Assert.Equal(MiximageExportStatus.Failed, result.Status);
        Assert.False(File.Exists(Path.Combine(temp.Path, "escape", "source.png")));
    }

    [Fact]
    public async Task ExportAsync_RejectsPlatformFolderTraversal()
    {
        using var temp = new TemporaryDirectory();
        var source = Path.Combine(temp.Path, "source.png");
        var mediaRoot = Path.Combine(temp.Path, "downloaded_media");
        Directory.CreateDirectory(mediaRoot);
        await File.WriteAllBytesAsync(source, [1, 2, 3]);

        var result = await _service.ExportAsync(source, mediaRoot, "..", null, overwriteExisting: false);

        Assert.Equal(MiximageExportStatus.Failed, result.Status);
    }

    [Fact]
    public async Task ExportAsync_RequiresAnExistingMediaRoot()
    {
        using var temp = new TemporaryDirectory();
        var source = Path.Combine(temp.Path, "source.png");
        await File.WriteAllBytesAsync(source, [1, 2, 3]);

        var result = await _service.ExportAsync(
            source, Path.Combine(temp.Path, "missing"), "arcade", null, overwriteExisting: false);

        Assert.Equal(MiximageExportStatus.Failed, result.Status);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), $"gmm-miximage-export-{Guid.NewGuid():N}");

        public TemporaryDirectory() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            if (Directory.Exists(Path)) Directory.Delete(Path, recursive: true);
        }
    }
}
