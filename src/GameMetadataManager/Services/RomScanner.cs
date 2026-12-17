using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

public sealed class RomScanner
{
    private static readonly HashSet<string> IgnoredDirectories =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ".git", ".svn", ".hg", "backup", "backups", "screenshots", "media", "videos",
            "bios", "cheats", "covers", "images", "manuals", "marquees", "saves", "states",
            "thumbnails", "videos", ".cache", ".skyscraper", ".emulationstation"
        };

    public async Task<IReadOnlyList<GameMetadata>> ScanAsync(
        string folder, string? platformId = null, IProgress<int>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(folder))
            throw new DirectoryNotFoundException(GameMetadataManager.UiText.Format("RomScanner_Message_001", folder));

        var platform = PlatformDefinition.All.FirstOrDefault(p =>
            string.Equals(p.Id, platformId, StringComparison.OrdinalIgnoreCase));
        var extensions = platform?.Extensions.ToHashSet(StringComparer.OrdinalIgnoreCase)
            ?? PlatformDefinition.All.SelectMany(p => p.Extensions).ToHashSet(StringComparer.OrdinalIgnoreCase);
        // ZIP is a container format, not a platform-specific ROM extension.
        // Accept it in every selected platform folder; inspect its contents
        // below when automatic platform detection is possible.
        extensions.Add(".zip");

        // Avoid following directory junctions/symlinks (which can create loops or scan
        // unrelated storage) and skip folders the current account cannot access.
        var enumerationOptions = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint
        };
        var files = Directory.EnumerateFiles(folder, "*", enumerationOptions)
            .Where(path => !IsIgnored(path, folder) && extensions.Contains(Path.GetExtension(path)))
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var results = new List<GameMetadata>(files.Length);
        for (var i = 0; i < files.Length; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var path = files[i];
            var detected = platform ?? DetectPlatform(path);
            results.Add(new GameMetadata
            {
                RomPath = path,
                FileName = Path.GetFileName(path),
                Name = Path.GetFileNameWithoutExtension(path),
                PlatformId = detected?.Id ?? "unknown"
            });
            progress?.Report(files.Length == 0 ? 100 : (i + 1) * 100 / files.Length);
            if (i % 128 == 0) await Task.Yield();
        }
        return results;
    }

    private static bool IsIgnored(string path, string root)
    {
        var relative = Path.GetRelativePath(root, path);
        return relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .SkipLast(1).Any(IgnoredDirectories.Contains);
    }

    private static PlatformDefinition? DetectPlatform(string path)
    {
        var extension = Path.GetExtension(path);
        if (extension.Equals(".zip", StringComparison.OrdinalIgnoreCase))
            return RomArchiveSupport.TryDetectPlatform(path);

        // Extensions such as .bin, .iso and .cue belong to multiple systems.
        // Do not silently assign those ROMs to the first platform in the list.
        var matches = PlatformDefinition.All
            .Where(p => p.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
            .Take(2)
            .ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }
}
