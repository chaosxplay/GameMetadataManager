using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Shared ROM/gamelist path operations used by scanning, media handling and XML views.
/// This service deliberately has no dependency on WinForms controls.
/// </summary>
public static class GamelistWorkspaceService
{
    public static string NormalizeRomPathForComparison(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        try
        {
            return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            return path.Replace('\\', '/').TrimStart('.', '/');
        }
    }

    public static string GetGameRomDisplayPath(GameMetadata game, string romRootFolder)
    {
        var romPath = game.RomPath;
        if (string.IsNullOrWhiteSpace(romPath))
            romPath = game.FileName;

        string relativePath;
        if (!string.IsNullOrWhiteSpace(romRootFolder) && Path.IsPathRooted(romPath))
        {
            try
            {
                var root = Path.GetFullPath(romRootFolder);
                var fullRomPath = Path.GetFullPath(romPath);
                relativePath = Path.GetRelativePath(root, fullRomPath);
                if (Path.IsPathRooted(relativePath) ||
                    relativePath.Equals("..", StringComparison.Ordinal) ||
                    relativePath.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                    relativePath.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal))
                    relativePath = game.FileName;
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
            {
                relativePath = game.FileName;
            }
        }
        else if (!Path.IsPathRooted(romPath))
        {
            relativePath = romPath;
        }
        else
        {
            relativePath = game.FileName;
        }

        relativePath = relativePath.Replace('/', '\\');
        if (relativePath.StartsWith(".\\", StringComparison.Ordinal))
            return relativePath;
        return ".\\" + relativePath.TrimStart('\\');
    }

    public static string GetGameRomRelativeDirectory(GameMetadata game, string romRootFolder)
    {
        if (string.IsNullOrWhiteSpace(romRootFolder) || string.IsNullOrWhiteSpace(game.RomPath))
            return "";

        try
        {
            var root = Path.GetFullPath(romRootFolder);
            var romPath = Path.GetFullPath(game.RomPath);
            var relative = Path.GetRelativePath(root, romPath);
            if (Path.IsPathRooted(relative) ||
                relative.Equals("..", StringComparison.Ordinal) ||
                relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal))
                return "";

            return Path.GetDirectoryName(relative) ?? "";
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            return "";
        }
    }

    public static IReadOnlyList<GameMetadata> GetGamesInDisplayOrder(
        IReadOnlyCollection<GameMetadata> games, string romRootFolder) =>
        RomPathOrdering.OrderSubdirectoriesFirst(games, romRootFolder);

    public static string GetGameRomPathForGamelistLookup(string romPath, string romRootFolder)
    {
        if (string.IsNullOrWhiteSpace(romPath)) return "";

        try
        {
            if (!string.IsNullOrWhiteSpace(romRootFolder) && Path.IsPathRooted(romPath))
            {
                var relative = Path.GetRelativePath(Path.GetFullPath(romRootFolder), Path.GetFullPath(romPath));
                if (!Path.IsPathRooted(relative) &&
                    !relative.Equals("..", StringComparison.Ordinal) &&
                    !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) &&
                    !relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal))
                    return NormalizeGamelistRomPath(relative);
            }

            if (!Path.IsPathRooted(romPath))
                return NormalizeGamelistRomPath(romPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            // The caller logs path diagnostics with the associated gamelist operation.
        }

        return NormalizeGamelistRomPath(Path.GetFileName(romPath));
    }

    public static bool PathsReferToSameRom(string xmlRomPath, string expectedRelativePath)
    {
        if (string.IsNullOrWhiteSpace(xmlRomPath) || string.IsNullOrWhiteSpace(expectedRelativePath))
            return false;

        return NormalizeGamelistRomPath(xmlRomPath)
            .Equals(expectedRelativePath, StringComparison.OrdinalIgnoreCase);
    }

    public static string NormalizeGamelistRomPath(string path)
    {
        var normalized = path.Trim().Replace('\\', '/');
        while (normalized.StartsWith("./", StringComparison.Ordinal))
            normalized = normalized[2..];
        return normalized.TrimStart('/');
    }
}
