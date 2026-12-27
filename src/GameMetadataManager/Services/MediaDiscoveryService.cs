using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Discovers media files belonging to a game in the current provider workspaces.
/// Provider category and directory semantics come from SourceProviderCatalog.
/// </summary>
public sealed class MediaDiscoveryService
{
    private static readonly HashSet<string> MediaFolders =
        SourceProviderCatalog.AllMediaFolderSegments.ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> ScreenScraperFolders =
        SourceProviderCatalog.ScreenScraperRootFolders.ToHashSet(StringComparer.OrdinalIgnoreCase);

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
                found[item.Value] = (item.Key, item.Value, provider);
            }
        }

        if (string.IsNullOrWhiteSpace(platformId) || string.IsNullOrWhiteSpace(platformRoot) ||
            !Directory.Exists(platformRoot))
            return found.Values.ToList();

        var baseName = Path.GetFileNameWithoutExtension(
            string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);
        if (string.IsNullOrWhiteSpace(baseName)) return found.Values.ToList();
        var safePrefix = baseName + "-";

        var providerRoots = Directory.EnumerateDirectories(platformRoot)
            .Select(folder => (Provider: Path.GetFileName(folder), Root: folder))
            .Where(item => !ScreenScraperFolders.Contains(item.Provider))
            .ToArray();

        var screenScraperFiles = ScreenScraperFolders
            .SelectMany(folder => Directory.Exists(Path.Combine(platformRoot, folder))
                ? Directory.EnumerateFiles(Path.Combine(platformRoot, folder), "*", SearchOption.AllDirectories)
                : Enumerable.Empty<string>());

        foreach (var path in screenScraperFiles)
        {
            if (!IsMediaPathForRomDirectory(path, platformRoot, expectedRomDirectory))
                continue;
            if (!MatchesGameFileName(path, baseName, safePrefix))
                continue;

            found[path] = (InferMediaKey(path, "ScreenScraper", platformRoot), path, "ScreenScraper");
        }

        foreach (var source in providerRoots)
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
                if (!IsMediaPathForRomDirectory(path, platformRoot, expectedRomDirectory) ||
                    !MatchesGameFileName(path, baseName, safePrefix))
                    continue;

                found[path] = (InferMediaKey(path, source.Provider, source.Root), path, source.Provider);
            }
        }

        foreach (var item in found.Values)
        {
            if (item.Provider.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase) ||
                !game.Media.ContainsKey(item.Key))
                game.Media[item.Key] = item.Path;
        }
        return found.Values.ToList();
    }

    private static bool MatchesGameFileName(string path, string baseName, string safePrefix)
    {
        var fileName = Path.GetFileName(path);
        return fileName.StartsWith(safePrefix, StringComparison.OrdinalIgnoreCase) ||
            Path.GetFileNameWithoutExtension(fileName).Equals(baseName, StringComparison.OrdinalIgnoreCase);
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
            return first is "." or "" || ScreenScraperFolders.Contains(first)
                ? "ScreenScraper"
                : first;
        }
        return _unknownProviderName();
    }

    public static string InferMediaKey(string path, string provider, string sourceRoot)
    {
        if (string.IsNullOrWhiteSpace(sourceRoot))
            throw new ArgumentException("A provider workspace root is required.", nameof(sourceRoot));

        var directory = Path.GetDirectoryName(Path.GetFullPath(path)) ?? sourceRoot;
        var relativeDirectory = Path.GetRelativePath(Path.GetFullPath(sourceRoot), directory);
        if (relativeDirectory.Equals("miximages", StringComparison.OrdinalIgnoreCase) ||
            relativeDirectory.StartsWith("miximages" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return "miximage";

        return SourceProviderCatalog.FindCategoryByRelativeDirectory(provider, relativeDirectory)?.Key
            ?? InferUnknownMediaKey(path);
    }

    public static string InferMediaKey(string path, string? provider = null)
    {
        if (string.IsNullOrWhiteSpace(provider))
        {
            var directoryNames = (Path.GetDirectoryName(path) ?? "")
                .Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                    StringSplitOptions.RemoveEmptyEntries);
            return directoryNames.Any(name => name.Equals("miximage", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("miximages", StringComparison.OrdinalIgnoreCase))
                ? "miximage"
                : InferUnknownMediaKey(path);
        }

        var directorySegments = (Path.GetDirectoryName(path) ?? "")
            .Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                StringSplitOptions.RemoveEmptyEntries);
        var providerIndex = provider.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase)
            ? -1
            : Array.FindIndex(directorySegments, segment =>
                segment.Equals(provider, StringComparison.OrdinalIgnoreCase));
        var relativeSegments = directorySegments.Skip(providerIndex + 1);
        var relativeDirectory = string.Join(Path.DirectorySeparatorChar.ToString(), relativeSegments);
        return SourceProviderCatalog.FindCategoryByRelativeDirectory(provider, relativeDirectory)?.Key
            ?? InferUnknownMediaKey(path);
    }

    private static string InferUnknownMediaKey(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".mp4" or ".mkv" or ".avi" or ".mov" or ".webm"
            ? "video"
            : Path.GetExtension(path).ToLowerInvariant() is ".pdf" or ".txt" or ".doc" or ".docx"
                ? "manual"
                : "media";
}
