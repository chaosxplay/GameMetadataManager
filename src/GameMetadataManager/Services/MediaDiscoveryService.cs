using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>Discovers media in canonical platform folders and provider-isolated Extras workspaces.</summary>
public sealed class MediaDiscoveryService
{
    private readonly Func<GameMetadata, string?> _platformIdResolver;
    private readonly Func<GameMetadata, string> _platformFolderResolver;
    private readonly Func<GameMetadata, string> _romRelativeDirectoryResolver;
    private readonly Func<string> _unknownProviderName;
    private readonly Action<string> _log;

    public MediaDiscoveryService(Func<GameMetadata, string?> platformIdResolver, Func<GameMetadata, string> platformFolderResolver,
        Func<GameMetadata, string> romRelativeDirectoryResolver, Func<string> unknownProviderName, Action<string> log)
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
        var platformFolder = _platformFolderResolver(game);
        // Unknown/mixed ROM roots have a valid shared storage folder even when
        // this individual game has no resolved platform ID. In that case we
        // must still scan the provider media directories under that shared root.
        if (string.IsNullOrWhiteSpace(platformId) && string.IsNullOrWhiteSpace(platformFolder))
            return DiscoverStoredMediaOnly(game, found);

        string platformRoot;
        try { platformRoot = AppPaths.GetPlatformDirectory(platformFolder); }
        catch { return DiscoverStoredMediaOnly(game, found); }
        var expectedRomDirectory = _romRelativeDirectoryResolver(game) ?? "";
        foreach (var item in game.Media.ToArray())
            if (!string.IsNullOrWhiteSpace(item.Value) && File.Exists(item.Value) &&
                IsMediaPathForRomDirectory(item.Value, platformRoot, expectedRomDirectory))
                found[item.Value] = (item.Key, item.Value, GetMediaProviderFromPath(item.Value, platformRoot));
        if (!Directory.Exists(platformRoot)) return found.Values.ToList();
        var baseName = Path.GetFileNameWithoutExtension(string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);
        if (string.IsNullOrWhiteSpace(baseName)) return found.Values.ToList();
        var safePrefix = baseName + "-";
        foreach (var provider in SourceProviderCatalog.All)
        {
            foreach (var category in provider.Categories.Where(c => !string.IsNullOrWhiteSpace(c.DirectoryName)))
            {
                var relativeRoot = category.DirectoryName!.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
                DiscoverFromRoot(Path.Combine(platformRoot, relativeRoot), platformRoot, expectedRomDirectory, baseName, safePrefix,
                    provider.Name, category.Key, found);
            }
        }
        // Miximages are generated only from main media and are stored once at the platform root.
        DiscoverFromRoot(Path.Combine(platformRoot, "miximages"), platformRoot, expectedRomDirectory,
            baseName, safePrefix, "ScreenScraper", "miximage", found);
        foreach (var item in found.Values)
            if (item.Provider.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase) || !game.Media.ContainsKey(item.Key))
                game.Media[item.Key] = item.Path;
        return found.Values.ToList();
    }

    private List<(string Key, string Path, string Provider)> DiscoverStoredMediaOnly(
        GameMetadata game, Dictionary<string, (string Key, string Path, string Provider)> found)
    {
        foreach (var item in game.Media.ToArray())
            if (!string.IsNullOrWhiteSpace(item.Value) && File.Exists(item.Value))
                found[item.Value] = (item.Key, item.Value, _unknownProviderName());
        return found.Values.ToList();
    }

    private void DiscoverFromRoot(string root, string platformRoot, string expectedRomDirectory, string baseName, string safePrefix,
        string provider, string key, Dictionary<string, (string Key, string Path, string Provider)> found)
    {
        if (!Directory.Exists(root)) return;
        try
        {
            foreach (var path in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                if (IsMediaPathForRomDirectory(path, platformRoot, expectedRomDirectory) &&
                    (Path.GetFileName(path).StartsWith(safePrefix, StringComparison.OrdinalIgnoreCase) ||
                     Path.GetFileNameWithoutExtension(path).Equals(baseName, StringComparison.OrdinalIgnoreCase)))
                    found[path] = (key, path, provider);
        }
        catch (Exception ex) { _log(UiText.Get("Legacy_0436") + root + " - " + ex.Message); }
    }

    public static bool IsMediaPathForRomDirectory(string mediaPath, string platformRoot, string expectedRomDirectory)
    {
        try
        {
            var root = Path.GetFullPath(platformRoot); var fullPath = Path.GetFullPath(mediaPath);
            var relative = Path.GetRelativePath(root, fullPath);
            if (Path.IsPathRooted(relative) || relative.Equals("..", StringComparison.Ordinal) ||
                relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal)) return true;
            var expected = NormalizeRelativeDirectory(expectedRomDirectory);
            var roots = SourceProviderCatalog.All.SelectMany(p => p.Categories).Where(c => !string.IsNullOrWhiteSpace(c.DirectoryName))
                .Select(c => c.DirectoryName!.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar))
                .Append("miximages")
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(x => x.Length);
            foreach (var categoryRoot in roots)
            {
                var fullCategoryRoot = Path.GetFullPath(Path.Combine(root, categoryRoot));
                if (!PathBoundaryPolicy.IsSameOrDescendant(fullPath, fullCategoryRoot)) continue;
                var relativeToCategory = Path.GetRelativePath(fullCategoryRoot, fullPath);
                return NormalizeRelativeDirectory(Path.GetDirectoryName(relativeToCategory)).Equals(expected, StringComparison.OrdinalIgnoreCase);
            }
            var segments = relative.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
            var mixIndex = Array.FindIndex(segments, s => s.Equals("miximages", StringComparison.OrdinalIgnoreCase));
            if (mixIndex >= 0)
                return mixIndex == 0 &&
                    NormalizeRelativeDirectory(string.Join(Path.DirectorySeparatorChar, segments.Skip(1).SkipLast(1)))
                        .Equals(expected, StringComparison.OrdinalIgnoreCase);
            return string.IsNullOrWhiteSpace(expected);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException) { return false; }
    }

    private static string NormalizeRelativeDirectory(string? value) =>
        (value ?? "").Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar)
            .Trim(Path.DirectorySeparatorChar);

    private string GetMediaProviderFromPath(string path, string platformRoot)
    {
        if (!PathBoundaryPolicy.IsSameOrDescendant(path, platformRoot)) return _unknownProviderName();
        var segments = Path.GetRelativePath(platformRoot, path).Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length > 0 && segments[0].Equals("miximages", StringComparison.OrdinalIgnoreCase)) return "ScreenScraper";
        if (segments.Length >= 2 && segments[0].Equals("Extras", StringComparison.OrdinalIgnoreCase)) return segments[1];
        if (segments.Length > 0 && SourceProviderCatalog.Find("ScreenScraper")!.Categories.Any(c =>
            c.DirectoryName?.Split('/')[0].Equals(segments[0], StringComparison.OrdinalIgnoreCase) == true)) return "ScreenScraper";
        if (segments.Length > 0 && SourceProviderCatalog.Find(segments[0]) is not null) return segments[0];
        return _unknownProviderName();
    }

    public static string InferMediaKey(string path, string provider, string sourceRoot)
    {
        if (string.IsNullOrWhiteSpace(sourceRoot)) throw new ArgumentException("A provider media root is required.", nameof(sourceRoot));
        var directory = Path.GetDirectoryName(Path.GetFullPath(path)) ?? sourceRoot;
        var relative = Path.GetRelativePath(Path.GetFullPath(sourceRoot), directory);
        var relativeSegments = relative.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);
        if (relativeSegments.Length > 0 && relativeSegments[0].Equals("miximages", StringComparison.OrdinalIgnoreCase))
            return "miximage";
        var match = SourceProviderCatalog.FindCategoryByRelativeDirectory(provider, relative);
        if (match is not null) return match.Key;
        var suffix = SourceProviderCatalog.Find(provider)?.Categories.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c.DirectoryName) &&
            c.DirectoryName!.EndsWith("/" + relative.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase));
        return suffix?.Key ?? InferUnknownMediaKey(path);
    }

    public static string InferMediaKey(string path, string? provider = null)
    {
        if (string.IsNullOrWhiteSpace(provider))
        {
            var dirs = (Path.GetDirectoryName(path) ?? "").Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
            return dirs.Any(s => s.Equals("miximage", StringComparison.OrdinalIgnoreCase) || s.Equals("miximages", StringComparison.OrdinalIgnoreCase))
                ? "miximage" : InferUnknownMediaKey(path);
        }
        var segments = (Path.GetDirectoryName(path) ?? "").Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
        if (segments.Any(segment => segment.Equals("miximages", StringComparison.OrdinalIgnoreCase)) &&
            !segments.Any(segment => segment.Equals("Extras", StringComparison.OrdinalIgnoreCase)))
            return "miximage";
        var extras = Array.FindIndex(segments, s => s.Equals("Extras", StringComparison.OrdinalIgnoreCase));
        if (extras >= 0 && extras + 1 < segments.Length && segments[extras + 1].Equals(provider, StringComparison.OrdinalIgnoreCase))
        {
            var relative = string.Join(Path.DirectorySeparatorChar.ToString(), segments.Skip(extras + 2));
            var category = SourceProviderCatalog.FindCategoryByRelativeDirectory(provider, relative)
                ?? SourceProviderCatalog.Find(provider)?.Categories.FirstOrDefault(item =>
                    !string.IsNullOrWhiteSpace(item.DirectoryName) &&
                    item.DirectoryName!.EndsWith("/" + relative.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase));
            return category?.Key ?? InferUnknownMediaKey(path);
        }
        var direct = string.Join(Path.DirectorySeparatorChar.ToString(), segments);
        return SourceProviderCatalog.FindCategoryByRelativeDirectory(provider, direct)?.Key ?? InferUnknownMediaKey(path);
    }

    private static string InferUnknownMediaKey(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".mp4" or ".mkv" or ".avi" or ".mov" or ".webm" ? "video" :
        Path.GetExtension(path).ToLowerInvariant() is ".pdf" or ".txt" or ".doc" or ".docx" ? "manual" : "media";
}
