using System.Net;
using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Downloads one prioritized candidate artwork image into an operation-scoped temporary directory.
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
            var assets = candidate.MediaAssets
                .Where(asset => GetArtworkPriority(asset.Type) >= 0)
                .OrderBy(asset => GetArtworkPriority(asset.Type))
                .ToArray();
            if (assets.Length == 0)
            {
                // Preserve candidates that never had artwork; only strip unsupported remote assets.
                results[index] = candidate.MediaAssets.Count == 0
                    ? candidate
                    : candidate with { MediaAssets = [] };
                continue;
            }

            foreach (var asset in assets)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    byte[] bytes;
                    if (Uri.TryCreate(asset.Url, UriKind.Absolute, out var uri) &&
                        uri is not null && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                    {
                        using var response = await httpClient.GetAsync(
                            asset.Url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                        if (response.StatusCode != HttpStatusCode.OK ||
                            response.Content.Headers.ContentLength is > MaximumImageBytes)
                            continue;
                        bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
                    }
                    else if (File.Exists(asset.Url))
                    {
                        var info = new FileInfo(asset.Url);
                        if (info.Length > MaximumImageBytes) continue;
                        bytes = await File.ReadAllBytesAsync(asset.Url, cancellationToken);
                    }
                    else
                    {
                        continue;
                    }

                    if (bytes.Length == 0 || bytes.Length > MaximumImageBytes ||
                        !TryGetImageExtension(bytes, out var extension))
                        continue;

                    var filePath = Path.Combine(_directory, $"candidate-{index + 1:D3}.{extension}");
                    await File.WriteAllBytesAsync(filePath, bytes, cancellationToken);
                    var cachedArtwork = asset with { Url = filePath };
                    results[index] = candidate with { MediaAssets = [cachedArtwork] };
                    break;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException or IOException or UnauthorizedAccessException)
                {
                    // Try the next artwork type when this asset is unavailable.
                }
            }

            if (results[index] is null)
                results[index] = candidate with { MediaAssets = [] };
        }

        return results;
    }

    private static int GetArtworkPriority(string type) => type.Trim().ToLowerInvariant() switch
    {
        "titlescreen" or "title" or "title-screen" or "sstitle" => 0,
        "image" or "cover" or "boxart" or "box-2d" or "box2d" => 1,
        "ss" or "screenshot" or "snap" => 2,
        "logo" or "clearlogo" => 3,
        _ => -1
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
