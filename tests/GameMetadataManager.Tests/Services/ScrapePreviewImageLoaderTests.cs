using System.Drawing;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class ScrapePreviewImageLoaderTests
{
    [Fact]
    public async Task LoadAsync_ReadsAndDecodesImageWithoutRequiringCallerThread()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".png");
        try
        {
            using (var source = new Bitmap(32, 24))
                source.Save(path, System.Drawing.Imaging.ImageFormat.Png);

            var loader = new ScrapePreviewImageLoader();
            using var loaded = await loader.LoadAsync(path);

            Assert.Equal(32, loaded.Width);
            Assert.Equal(24, loaded.Height);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public async Task LoadAsync_ObservesCancellationBeforeStarting()
    {
        var loader = new ScrapePreviewImageLoader();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => loader.LoadAsync("not-read.png", cancellation.Token));
    }
}
