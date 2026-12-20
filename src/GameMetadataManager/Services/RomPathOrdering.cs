using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Keeps ROMs stored in platform subdirectories together before ROMs placed
/// directly in the selected root folder.
/// </summary>
public static class RomPathOrdering
{
    public static IReadOnlyList<GameMetadata> OrderSubdirectoriesFirst(
        IEnumerable<GameMetadata> games, string? romRootPath)
    {
        var items = games.ToArray();
        if (items.Length < 2 || string.IsNullOrWhiteSpace(romRootPath))
            return items;

        var root = Path.GetFullPath(romRootPath);
        return items
            .Select((game, index) =>
            {
                var relativePath = GetRelativePath(game, root);
                return (Game: game, Index: index, RelativePath: relativePath,
                    IsSubdirectory: IsSubdirectoryPath(relativePath));
            })
            .OrderBy(item => item.IsSubdirectory ? 0 : 1)
            .ThenBy(item => item.RelativePath, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Index)
            .Select(item => item.Game)
            .ToArray();
    }

    private static string GetRelativePath(GameMetadata game, string root)
    {
        var romPath = string.IsNullOrWhiteSpace(game.RomPath) ? game.FileName : game.RomPath;
        if (string.IsNullOrWhiteSpace(romPath))
            return "";

        var fullPath = Path.GetFullPath(Path.IsPathRooted(romPath)
            ? romPath
            : Path.Combine(root, romPath));
        return Path.GetRelativePath(root, fullPath);
    }

    private static bool IsSubdirectoryPath(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath) ||
            relativePath.Equals("..", StringComparison.Ordinal) ||
            relativePath.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
            relativePath.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal))
            return false;

        return !string.IsNullOrEmpty(Path.GetDirectoryName(relativePath));
    }
}
