using System.Drawing;

namespace GameMetadataManager.Services;

/// <summary>
/// Reads and decodes preview images away from the WinForms UI thread.
/// A small concurrency limit avoids saturating storage and memory when a
/// provider has many large artwork files.
/// </summary>
public sealed class ScrapePreviewImageLoader
{
    private static readonly SemaphoreSlim DecodeSlots = new(4, 4);

    public async Task<Image> LoadAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        await DecodeSlots.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var bytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
            return await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var stream = new MemoryStream(bytes, writable: false);
                using var source = Image.FromStream(stream);
                return new Bitmap(source);
            }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            DecodeSlots.Release();
        }
    }
}
