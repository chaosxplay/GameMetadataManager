using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Downloads provider media and manages provider-local media files.
/// UI presentation and batch orchestration remain owned by MainForm.
/// </summary>
public sealed class MediaDownloadService
{
    private readonly Func<GameMetadata, string> _platformFolderResolver;
    private readonly Func<GameMetadata, string> _relativeRomDirectoryResolver;
    private readonly Action<string> _log;

    public MediaDownloadService(
        Func<GameMetadata, string> platformFolderResolver,
        Func<GameMetadata, string> relativeRomDirectoryResolver,
        Action<string> log)
    {
        _platformFolderResolver = platformFolderResolver ?? throw new ArgumentNullException(nameof(platformFolderResolver));
        _relativeRomDirectoryResolver = relativeRomDirectoryResolver ?? throw new ArgumentNullException(nameof(relativeRomDirectoryResolver));
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    public async Task DownloadConfiguredMediaAsync(
        GameMetadata game, AppSettings settings, ScreenScraperClient client,
        CancellationToken cancellationToken = default, bool overwriteExisting = false)
    {
        if (string.IsNullOrWhiteSpace(game.ScreenScraperGameId) ||
            string.IsNullOrWhiteSpace(game.ScreenScraperSystemId))
            return;

        var selectedKeys = settings.SourceMediaCategories.TryGetValue("ScreenScraper", out var savedCategories)
            ? savedCategories.Select(key => SourceProviderCatalog.NormalizeMediaCategoryKey("ScreenScraper", key))
                .ToHashSet(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(["image", "box3d", "physicalmedia", "screenshot", "titlescreen"], StringComparer.OrdinalIgnoreCase);
        var mediaItems = ScreenScraperMediaDefinition.All
            .Where(media => selectedKeys.Contains(media.Key))
            .ToArray();
        if (mediaItems.Length == 0) return;

        var romFileName = string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName;
        var fileBaseName = Path.GetFileNameWithoutExtension(romFileName);

        foreach (var media in mediaItems)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var mediaFolder = AppPaths.GetMediaDirectory(
                _platformFolderResolver(game), "ScreenScraper", media.Key,
                _relativeRomDirectoryResolver(game));
            Directory.CreateDirectory(mediaFolder);

            // A gamelist may currently point to media downloaded by another provider.
            // Only files inside ScreenScraper's own media directory count as its cache.
            var existingPath = game.Media.TryGetValue(media.Key, out var storedPath)
                ? FindStoredMediaFile(mediaFolder, storedPath)
                : null;
            existingPath ??= FindExistingMediaFile(mediaFolder, romFileName, media.Key);
            if (!overwriteExisting && existingPath is not null)
            {
                game.Media[media.Key] = existingPath;
                _log(UiText.Format("MainForm_Message_052", game.Name, media.Key));
                continue;
            }

            try
            {
                var result = await client.DownloadMediaAsync(
                    media, mediaFolder, fileBaseName, game.ScreenScraperMediaAssets,
                    cancellationToken, overwriteExisting);
                if (result.Downloaded)
                {
                    if (overwriteExisting)
                        RemoveReplacedMediaFile(existingPath, result.FilePath);
                    game.Media[media.Key] = result.FilePath;
                    _log(UiText.Format("MainForm_Message_053", game.Name, media.Key));
                }
                else
                {
                    _log(UiText.Format("MainForm_Message_054", game.Name, media.Key, result.Message));
                }
            }
            catch (ScreenScraperQuotaException ex)
            {
                _log(UiText.Format("MainForm_Message_055", ex.Message));
                throw;
            }
            catch (HttpRequestException ex) when (ex.StatusCode is
                System.Net.HttpStatusCode.TooManyRequests or
                (System.Net.HttpStatusCode)430 or
                (System.Net.HttpStatusCode)431)
            {
                _log(UiText.Format("MainForm_Message_055", ex.Message));
                throw;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _log(UiText.Format("MainForm_Message_056", game.Name, media.Key, ex.Message));
            }
            await Task.Delay(1200, cancellationToken);
        }
    }

    public async Task DownloadExternalProviderMediaAsync(
        GameMetadata game, string provider, IReadOnlyDictionary<string, string> mediaUrls,
        AppSettings settings, HttpClient http, CancellationToken cancellationToken,
        bool overwriteExisting = false)
    {
        var selected = settings.SourceMediaCategories.TryGetValue(provider, out var saved)
            ? saved.Select(key => SourceProviderCatalog.NormalizeMediaCategoryKey(provider, key))
                .ToHashSet(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(provider switch
            {
                "LaunchBox" => ["image", "box3d", "physicalmedia", "screenshot", "titlescreen", "wheel", "fanart"],
                "GitHub Raw" => ["image", "screenshot", "titlescreen"],
                "SteamGridDB" => ["steamgrid", "fanart", "wheel", "icon"],
                "Steam" or "GOG" => ["image", "screenshot", "fanart"],
                "GameTDB" => ["image"],
                _ => ["image", "screenshot"]
            }, StringComparer.OrdinalIgnoreCase);
        if (selected.Contains("cover")) selected.Add("image");
        var fileBaseName = Path.GetFileNameWithoutExtension(
            string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);

        foreach (var mediaKey in selected)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!mediaUrls.TryGetValue(mediaKey, out var url) || string.IsNullOrWhiteSpace(url))
                continue;

            var folder = AppPaths.GetMediaDirectory(
                _platformFolderResolver(game), provider, mediaKey,
                _relativeRomDirectoryResolver(game));
            Directory.CreateDirectory(folder);
            var existing = game.Media.TryGetValue(mediaKey, out var stored)
                ? FindStoredMediaFile(folder, stored)
                : null;
            existing ??= FindExistingMediaFile(folder, fileBaseName, mediaKey);
            if (!overwriteExisting && existing is not null)
            {
                game.Media[mediaKey] = existing;
                continue;
            }

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                uri.Scheme is not ("http" or "https"))
            {
                _log(UiText.Format("MainForm_Message_112", provider, game.Name, mediaKey));
                continue;
            }

            try
            {
                if (provider.Equals("ArcadeDB", StringComparison.OrdinalIgnoreCase))
                    await Task.Delay(1000, cancellationToken);
                using var response = await http.GetAsync(uri,
                    HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    _log(UiText.Format("MainForm_Message_113", provider, game.Name, mediaKey, (int)response.StatusCode));
                    continue;
                }

                var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
                if (bytes.Length == 0) continue;
                var extension = Path.GetExtension(uri.AbsolutePath);
                if (string.IsNullOrWhiteSpace(extension))
                    extension = response.Content.Headers.ContentType?.MediaType switch
                    {
                        "image/jpeg" => ".jpg",
                        "image/png" => ".png",
                        "video/mp4" => ".mp4",
                        "application/pdf" => ".pdf",
                        _ => ".bin"
                    };
                var mediaSuffix = GetMediaFileSuffix(mediaKey);
                var path = Path.Combine(folder,
                    SanitizeExternalFileName(fileBaseName) + mediaSuffix + extension);
                await File.WriteAllBytesAsync(path, bytes, cancellationToken);
                if (overwriteExisting)
                    RemoveReplacedMediaFile(existing, path);
                game.Media[mediaKey] = path;
                _log(UiText.Format("MainForm_Message_114", provider, game.Name, mediaKey));
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                _log(UiText.Format("MainForm_Message_115", provider, game.Name, mediaKey, ex.Message));
            }
        }
    }

    // Provider-local lookup prevents another source's cached file from satisfying this source.
    public static string? FindStoredMediaFile(string mediaFolder, string storedPath)
    {
        if (string.IsNullOrWhiteSpace(mediaFolder) || string.IsNullOrWhiteSpace(storedPath))
            return null;

        try
        {
            var fullFolder = Path.GetFullPath(mediaFolder);
            var fullPath = Path.GetFullPath(storedPath);
            var relativePath = Path.GetRelativePath(fullFolder, fullPath);
            if (Path.IsPathRooted(relativePath) ||
                relativePath.Equals("..", StringComparison.Ordinal) ||
                relativePath.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                relativePath.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal))
                return null;

            return File.Exists(fullPath) && new FileInfo(fullPath).Length > 0
                ? fullPath
                : null;
        }
        catch
        {
            return null;
        }
    }

    public static string? FindExistingMediaFile(string mediaFolder, string romFileName, string mediaKey)
    {
        if (!Directory.Exists(mediaFolder)) return null;
        var baseName = Path.GetFileNameWithoutExtension(romFileName);
        var invalid = Path.GetInvalidFileNameChars();
        var safeBaseName = new string(baseName.Select(ch =>
            invalid.Contains(ch) || ch is '/' or '\\' ? '_' : ch).ToArray()).Trim();
        var safeMediaKey = new string(mediaKey.Select(ch =>
            invalid.Contains(ch) || ch is '/' or '\\' ? '_' : ch).ToArray()).Trim();
        var safeName = string.IsNullOrWhiteSpace(safeBaseName) ? "game" : safeBaseName;
        if (mediaKey.Equals("bezel", StringComparison.OrdinalIgnoreCase))
        {
            var fourByThree = Directory.EnumerateFiles(mediaFolder, safeName + "-bezel-4-3.*")
                .FirstOrDefault(path => new FileInfo(path).Length > 0);
            var sixteenByNine = Directory.EnumerateFiles(mediaFolder, safeName + "-bezel-16-9.*")
                .FirstOrDefault(path => new FileInfo(path).Length > 0);
            return fourByThree is not null && sixteenByNine is not null ? fourByThree : null;
        }
        var mediaSuffix = GetMediaFileSuffix(mediaKey);
        var currentPattern = safeName + mediaSuffix + ".*";
        var currentMatch = Directory.EnumerateFiles(mediaFolder, currentPattern)
            .Where(path => new FileInfo(path).Length > 0)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
        if (currentMatch is not null) return currentMatch;

        // Backward compatibility: recognize files created by older GMM builds
        // that appended the media category to the ROM filename.
        var legacyPattern = safeName + "-" + (string.IsNullOrWhiteSpace(safeMediaKey) ? "media" : safeMediaKey) + ".*";
        return Directory.EnumerateFiles(mediaFolder, legacyPattern)
            .Where(path => new FileInfo(path).Length > 0)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
    }

    private static string GetMediaFileSuffix(string mediaKey)
    {
        var screenScraperDefinition = ScreenScraperMediaDefinition.All.FirstOrDefault(item =>
            item.Key.Equals(mediaKey, StringComparison.OrdinalIgnoreCase));
        if (screenScraperDefinition is not null)
            return screenScraperDefinition.FileNameSuffix;

        return mediaKey.ToLowerInvariant() switch
        {
            "logo" => "-logo",
            "banner" => "-banner",
            "decal" => "-decal",
            "icon" => "-icon",
            _ => ""
        };
    }

    public static void RemoveReplacedMediaFile(string? previousPath, string replacementPath)
    {
        if (string.IsNullOrWhiteSpace(previousPath) ||
            previousPath.Equals(replacementPath, StringComparison.OrdinalIgnoreCase))
            return;

        try
        {
            if (File.Exists(previousPath))
                File.Delete(previousPath);
        }
        catch (Exception ex)
        {
            // The replacement is already saved and referenced. A stale file
            // cleanup failure must not turn a successful download into an error.
            System.Diagnostics.Debug.WriteLine(
                $"Unable to remove replaced media '{previousPath}': {ex.Message}");
        }
    }

    public static string SanitizeExternalFileName(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var safe = new string(value.Select(ch =>
            invalid.Contains(ch) || ch is '/' or '\\' ? '_' : ch).ToArray()).Trim();
        return string.IsNullOrWhiteSpace(safe) ? "game" : safe;
    }
}
