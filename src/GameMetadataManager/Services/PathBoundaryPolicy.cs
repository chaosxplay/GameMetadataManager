namespace GameMetadataManager.Services;

/// <summary>
/// Provides path-boundary checks that do not confuse sibling paths sharing a prefix.
/// </summary>
public static class PathBoundaryPolicy
{
    public static bool IsSameOrDescendant(string? path, string? directory)
    {
        if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(directory))
            return false;

        var fullPath = Path.GetFullPath(path);
        var fullDirectory = Path.GetFullPath(directory);
        var relativePath = Path.GetRelativePath(fullDirectory, fullPath);

        return relativePath.Equals(".", StringComparison.Ordinal) ||
            (!Path.IsPathRooted(relativePath) &&
             !relativePath.Equals("..", StringComparison.Ordinal) &&
             !relativePath.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) &&
             !relativePath.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal));
    }
}
