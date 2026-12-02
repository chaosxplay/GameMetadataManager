using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

public sealed class RomScanner
{
    private static readonly HashSet<string> IgnoredDirectories =
        new(StringComparer.OrdinalIgnoreCase) { ".git", "backup", "backups", "screenshots", "media", "videos" };

    public async Task<IReadOnlyList<GameMetadata>> ScanAsync(
        string folder, string? platformId = null, IProgress<int>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(folder))
            throw new DirectoryNotFoundException($"目录不存在：{folder}");

        var platform = PlatformDefinition.All.FirstOrDefault(p =>
            string.Equals(p.Id, platformId, StringComparison.OrdinalIgnoreCase));
        var extensions = platform?.Extensions.ToHashSet(StringComparer.OrdinalIgnoreCase)
            ?? PlatformDefinition.All.SelectMany(p => p.Extensions).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var files = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Where(path => !IsIgnored(path, folder) && extensions.Contains(Path.GetExtension(path)))
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var results = new List<GameMetadata>(files.Length);
        for (var i = 0; i < files.Length; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var path = files[i];
            var detected = platform ?? DetectPlatform(Path.GetExtension(path));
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

    private static PlatformDefinition? DetectPlatform(string extension) =>
        PlatformDefinition.All.FirstOrDefault(p => p.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase));
}
