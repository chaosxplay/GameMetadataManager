using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Discovers media files belonging to a game in its provider-specific workspace.
/// This service does not create or manipulate UI controls.
/// </summary>
public sealed class MediaDiscoveryService
{
    private static readonly HashSet<string> MediaFolders = new(
        ["covers", "3dboxes", "physicalmedia", "screenshots", "titlescreens", "marquees", "fanart", "videos", "manuals", "miximages", "Extras", "wheels", "marquees", "bezels", "image", "box3d", "screenshot", "titlescreen", "wheel", "logo", "marquee", "banner", "decal", "icon", "steamgrid", "video", "manual"],
        StringComparer.OrdinalIgnoreCase);

    private readonly Func<GameMetadata, string?> _platformIdResolver;
    private readonly Func<GameMetadata, string> _platformFolderResolver;
    private readonly Func<GameMetadata, string> _romRelativeDirectoryResolver;
    private readonly Func<string> _unknownProviderName;
    private readonly Action<string> _log;

    public MediaDiscoveryService(
        Func<GameMetadata, string?> platformIdResolver,
        Func<GameMetadata, string> platformFolderResolver,
        Func<GameMetadata, string> romRelativeDirectoryResolver,
        Func<string> unknownProviderName,
        Action<string> log)
    {
        _platformIdResolver = platformIdResolver ?? throw new ArgumentNullException(nameof(platformIdResolver));
        _platformFolderResolver = platformFolderResolver ?? throw new ArgumentNullException(nameof(platformFolderResolver));
        _romRelativeDirectoryResolver = romRelativeDirectoryResolver ?? throw new ArgumentNullException(nameof(romRelativeDirectoryResolver));
        _unknownProviderName = unknownProviderName ?? throw new ArgumentNullException(nameof(unknownProviderName));
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    public List<(string Key, string Path, string Provider)> DiscoverGameMediaFiles(GameMetadata game)
    {
        var found = new Dictionary<string, (string Key, string Path, string Provider)>(StringComparer.OrdinalIgnoreCase);
        var platformId = _platformIdResolver(game);
        var platformRoot = "";
        if (!string.IsNullOrWhiteSpace(platformId))
        {
            try { platformRoot = AppPaths.GetPlatformDirectory(_platformFolderResolver(game)); }
            catch { }
        }
        var expectedRomDirectory = _romRelativeDirectoryResolver(game);

        foreach (var item in game.Media.ToArray())
        {
            if (!string.IsNullOrWhiteSpace(item.Value) && File.Exists(item.Value) &&
                (string.IsNullOrWhiteSpace(platformRoot) ||
                 IsMediaPathForRomDirectory(item.Value, platformRoot, expectedRomDirectory)))
            {
                var provider = GetMediaProviderFromPath(item.Value, platformRoot, game);
                var mediaKey = provider.Equals("ArcadeDB", StringComparison.OrdinalIgnoreCase) &&
                    item.Key.Equals("wheel", StringComparison.OrdinalIgnoreCase) ? "decal" :
                    provider.Equals("SteamGridDB", StringComparison.OrdinalIgnoreCase) &&
                    (item.Key.Equals("image", StringComparison.OrdinalIgnoreCase) ||
                     item.Key.Equals("cover", StringComparison.OrdinalIgnoreCase)) ? "steamgrid" :
                    provider.Equals("SteamGridDB", StringComparison.OrdinalIgnoreCase) &&
                    item.Key.Equals("marquee", StringComparison.OrdinalIgnoreCase) ? "icon" : item.Key;
                if (!mediaKey.Equals(item.Key, StringComparison.OrdinalIgnoreCase))
                    game.Media.Remove(item.Key);
                game.Media[mediaKey] = item.Value;
                found[item.Value] = (mediaKey, item.Value, provider);
            }
        }

        if (string.IsNullOrWhiteSpace(platformId) || string.IsNullOrWhiteSpace(platformRoot) ||
            !Directory.Exists(platformRoot))
            return found.Values.ToList();

        var baseName = Path.GetFileNameWithoutExtension(
            string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);
        if (string.IsNullOrWhiteSpace(baseName)) return found.Values.ToList();
        var safePrefix = baseName + "-";
        var scanRoots = new List<(string Provider, string Root)>();
        foreach (var folder in Directory.EnumerateDirectories(platformRoot))
        {
            var name = Path.GetFileName(folder);
            if (!MediaFolders.Contains(name)) scanRoots.Add((name, folder));
        }

        var screenScraperFiles = MediaFolders
            .SelectMany(folder => Directory.Exists(Path.Combine(platformRoot, folder))
                ? Directory.EnumerateFiles(Path.Combine(platformRoot, folder), "*", SearchOption.AllDirectories)
                : Enumerable.Empty<string>());
        foreach (var path in screenScraperFiles)
        {
            if (!IsMediaPathForRomDirectory(path, platformRoot, expectedRomDirectory))
                continue;
            var fileName = Path.GetFileName(path);
            if (fileName.StartsWith(safePrefix, StringComparison.OrdinalIgnoreCase) ||
                Path.GetFileNameWithoutExtension(fileName).Equals(baseName, StringComparison.OrdinalIgnoreCase))
                found[path] = (InferMediaKey(path, "ScreenScraper"), path, "ScreenScraper");
        }

        foreach (var source in scanRoots)
        {
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(source.Root, "*", SearchOption.AllDirectories).ToArray(); }
            catch (Exception ex)
            {
                _log(UiText.Get("Legacy_0436") + source.Root + " - " + ex.Message);
                continue;
            }
            foreach (var path in files)
            {
                if (!IsMediaPathForRomDirectory(path, platformRoot, expectedRomDirectory))
                    continue;
                var fileName = Path.GetFileName(path);
                if (!fileName.StartsWith(safePrefix, StringComparison.OrdinalIgnoreCase) &&
                    !Path.GetFileNameWithoutExtension(fileName).Equals(baseName, StringComparison.OrdinalIgnoreCase))
                    continue;
                found[path] = (InferMediaKey(path, source.Provider), path, source.Provider);
            }
        }

        foreach (var item in found.Values)
            game.Media[item.Key] = item.Path;
        return found.Values.ToList();
    }

    public static bool IsMediaPathForRomDirectory(
        string mediaPath, string platformRoot, string expectedRomDirectory)
    {
        try
        {
            var root = Path.GetFullPath(platformRoot);
            var fullPath = Path.GetFullPath(mediaPath);
            var relative = Path.GetRelativePath(root, fullPath);
            if (Path.IsPathRooted(relative) ||
                relative.Equals("..", StringComparison.Ordinal) ||
                relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal))
                return true;

            var segments = relative.Split(
                [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                StringSplitOptions.RemoveEmptyEntries);
            var mediaCategoryIndex = Array.FindIndex(segments, segment => MediaFolders.Contains(segment));
            if (mediaCategoryIndex < 0)
                return string.IsNullOrWhiteSpace(expectedRomDirectory);

            var categoryDepth = segments[mediaCategoryIndex].Equals("Extras", StringComparison.OrdinalIgnoreCase) ? 2 : 1;
            var actualDirectorySegments = segments.Skip(mediaCategoryIndex + categoryDepth).SkipLast(1);
            var actualDirectory = string.Join(Path.DirectorySeparatorChar.ToString(), actualDirectorySegments);
            var expected = (expectedRomDirectory ?? "")
                .Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar)
                .Trim(Path.DirectorySeparatorChar);
            return actualDirectory.Equals(expected, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            return false;
        }
    }

    private string GetMediaProviderFromPath(string path, string platformRoot, GameMetadata game)
    {
        if (string.IsNullOrEmpty(platformRoot))
        {
            try { platformRoot = AppPaths.GetPlatformDirectory(_platformFolderResolver(game)); }
            catch { }
        }
        var directory = Path.GetDirectoryName(path) ?? "";
        if (!string.IsNullOrEmpty(platformRoot) &&
            PathBoundaryPolicy.IsSameOrDescendant(directory, platformRoot))
        {
            var relative = Path.GetRelativePath(platformRoot, directory);
            var first = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
            return first is "." or "" || MediaFolders.Contains(first)
                ? "ScreenScraper"
                : first;
        }
        return _unknownProviderName();
    }

    public static string InferMediaKey(string path, string? provider = null)
    {
        var directory = new DirectoryInfo(Path.GetDirectoryName(path) ?? "");
        var folder = "";
        while (directory is not null)
        {
            if (MediaFolders.Contains(directory.Name))
            {
                folder = directory.Name.ToLowerInvariant();
                break;
            }
            directory = directory.Parent;
        }

        var name = Path.GetFileNameWithoutExtension(path);
        bool HasSuffix(string suffix) => name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase);
        if (folder.Equals("extras", StringComparison.OrdinalIgnoreCase))
        {
            var extrasRelative = Path.GetRelativePath(directory!.FullName, path);
            var parent = extrasRelative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0].ToLowerInvariant();
            return parent switch
            {
                "steamgrid" => "steamgrid",
                "wheel-carbon" => "wheel-carbon",
                "wheel-steel" => "wheel-steel",
                "bezel" => "bezel-16-9",
                "support-texture" => "support-texture",
                _ => "media"
            };
        }
        return folder switch
        {
            "image" => provider?.Equals("SteamGridDB", StringComparison.OrdinalIgnoreCase) == true ? "steamgrid" : "image",
            "box3d" => "box3d",
            "screenshot" => "screenshot",
            "titlescreen" => "titlescreen",
            "wheel" => provider?.Equals("ArcadeDB", StringComparison.OrdinalIgnoreCase) == true ? "decal" : "wheel",
            "logo" => "logo",
            "marquee" => "marquee",
            "banner" => "banner",
            "decal" => "decal",
            "icon" => "icon",
            "steamgrid" => "steamgrid",
            "video" => "video",
            "manual" => "manual",
            "covers" => HasSuffix("-steamgrid") ||
                provider?.Equals("SteamGridDB", StringComparison.OrdinalIgnoreCase) == true ? "steamgrid" : "image",
            "3dboxes" => "box3d",
            "physicalmedia" => HasSuffix("-support-texture") ? "support-texture" :
                "physicalmedia",
            "screenshots" => "screenshot",
            "titlescreens" => "titlescreen",
            "wheels" => HasSuffix("-wheel-carbon") ? "wheel-carbon" :
                HasSuffix("-wheel-steel") ? "wheel-steel" :
                HasSuffix("-logo") ? "logo" :
                provider?.Equals("ArcadeDB", StringComparison.OrdinalIgnoreCase) == true ? "decal" : "wheel",
            "marquees" => HasSuffix("-banner") ? "banner" :
                provider?.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase) == true ? "wheel" :
                provider?.Equals("SteamGridDB", StringComparison.OrdinalIgnoreCase) == true ? "icon" : "marquee",
            "fanart" => "fanart",
            "bezels" => HasSuffix("-bezel-16-9") ? "bezel-16-9" : "media",
            "videos" => "video",
            "manuals" => "manual",
            "miximages" => "miximage",
            "extras" => HasSuffix("-decal") ? "decal" : HasSuffix("-icon") ? "icon" : "media",
            _ => Path.GetExtension(path).ToLowerInvariant() is ".mp4" or ".mkv" or ".avi" or ".mov" or ".webm" ? "video" :
                 Path.GetExtension(path).ToLowerInvariant() is ".pdf" or ".txt" or ".doc" or ".docx" ? "manual" : "media"
        };
    }
}
