using System.Net;
using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Downloads candidate screenshots into an operation-scoped temporary directory.
/// The caller owns this instance and must dispose it when supplemental scraping ends.
/// </summary>
public sealed class CandidateScreenshotCache : IDisposable
{
    private const int MaximumImageBytes = 12 * 1024 * 1024;
    private readonly string _directory;
    private bool _disposed;

    public string DirectoryPath => _directory;

    public CandidateScreenshotCache(string? temporaryRoot = null)
    {
        var root = string.IsNullOrWhiteSpace(temporaryRoot)
            ? Path.Combine(Path.GetTempPath(), "GMM", "CandidateScreenshots")
            : Path.GetFullPath(temporaryRoot);
        _directory = Path.Combine(root, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    public async Task<IReadOnlyList<ScreenScraperGame>> CacheAsync(
        IReadOnlyList<ScreenScraperGame> candidates,
        HttpClient httpClient,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(httpClient);
        ObjectDisposedException.ThrowIf(_disposed, this);

        var results = new ScreenScraperGame[candidates.Count];
        for (var index = 0; index < candidates.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var candidate = candidates[index];
            var assets = candidate.MediaAssets.ToArray();
            var screenshotIndex = Array.FindIndex(assets, asset =>
                IsScreenshotAsset(asset) &&
                Uri.TryCreate(asset.Url, UriKind.Absolute, out var uri) &&
                uri is not null && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps));

            if (screenshotIndex < 0)
            {
                results[index] = candidate;
                continue;
            }

            try
            {
                using var response = await httpClient.GetAsync(
                    assets[screenshotIndex].Url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                if (response.StatusCode != HttpStatusCode.OK ||
                    response.Content.Headers.ContentLength is > MaximumImageBytes)
                {
                    results[index] = WithoutScreenshot(candidate, assets, screenshotIndex);
                    continue;
                }

                var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
                if (bytes.Length == 0 || bytes.Length > MaximumImageBytes ||
                    !TryGetImageExtension(bytes, out var extension))
                {
                    results[index] = WithoutScreenshot(candidate, assets, screenshotIndex);
                    continue;
                }

                var filePath = Path.Combine(_directory, $"candidate-{index + 1:D3}.{extension}");
                await File.WriteAllBytesAsync(filePath, bytes, cancellationToken);
                var cachedScreenshot = assets[screenshotIndex] with { Url = filePath };
                results[index] = candidate with
                {
                    MediaAssets = assets.Where(asset => !IsScreenshotAsset(asset))
                        .Append(cachedScreenshot).ToArray()
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException or IOException or UnauthorizedAccessException)
            {
                results[index] = WithoutScreenshot(candidate, assets, screenshotIndex);
            }
        }

        return results;
    }

    private static bool IsScreenshotAsset(ScreenScraperMediaAsset asset) =>
        asset.Type.Equals("ss", StringComparison.OrdinalIgnoreCase) ||
        asset.Type.Equals("screenshot", StringComparison.OrdinalIgnoreCase);

    private static ScreenScraperGame WithoutScreenshot(
        ScreenScraperGame candidate, ScreenScraperMediaAsset[] assets, int screenshotIndex) =>
        candidate with
        {
            MediaAssets = assets.Where(asset => !IsScreenshotAsset(asset)).ToArray()
        };

    private static bool TryGetImageExtension(byte[] bytes, out string extension)
    {
        extension = "";
        if (bytes.Length >= 8 &&
            bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
            extension = "png";
        else if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            extension = "jpg";
        else if (bytes.Length >= 6 &&
                 (System.Text.Encoding.ASCII.GetString(bytes, 0, 6) is "GIF87a" or "GIF89a"))
            extension = "gif";
        else if (bytes.Length >= 2 && bytes[0] == (byte)'B' && bytes[1] == (byte)'M')
            extension = "bmp";

        return extension.Length > 0;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try
        {
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, recursive: true);
            var parent = Path.GetDirectoryName(_directory);
            if (!string.IsNullOrWhiteSpace(parent) &&
                Directory.Exists(parent) && !Directory.EnumerateFileSystemEntries(parent).Any())
                Directory.Delete(parent);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
