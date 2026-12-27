namespace GameMetadataManager.Services;

public static class AppPaths
{
    private static readonly Lazy<string> Root = new(ResolveRootDirectory);

    public static string RootDirectory => Root.Value;
    public static string ConfDirectory => Path.Combine(RootDirectory, "conf");
    public static string GameDataDirectory => Path.Combine(RootDirectory, "GameData");
    public static string RomNameCnDirectory => Path.Combine(RootDirectory, "RomNameCN");
    public static string SettingsFilePath => Path.Combine(ConfDirectory, "gui-settings.json");

    public static string GetPlatformDirectory(string platformId) =>
        Path.Combine(GameDataDirectory, SanitizeDirectoryName(platformId));

    // Provider gamelist workspaces: ScreenScraper uses the platform root; other providers keep separate folders.
    // Media storage is resolved independently from SourceProviderCatalog under the platform media root.
    public static string GetSourceDirectory(string platformId, string sourceName)
    {
        var platformDirectory = GetPlatformDirectory(platformId);
        return sourceName.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase)
            ? platformDirectory
            : Path.Combine(platformDirectory, SanitizeDirectoryName(sourceName));
    }

    public static string GetGamelistPath(string platformId, string sourceName = "ScreenScraper") =>
        Path.Combine(GetSourceDirectory(platformId, sourceName), "gamelist.xml");

    public static string GetMediaDirectory(string platformId, string sourceName, string mediaKey,
        string? relativeRomDirectory = null)
    {
        var subdirectory = GetMediaSubdirectory(mediaKey, sourceName);
        var mediaRoot = string.Equals(mediaKey, "miximage", StringComparison.OrdinalIgnoreCase)
            ? sourceName.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase)
                ? GetPlatformDirectory(platformId)
                : GetProviderMediaRoot(platformId, sourceName)
            : GetPlatformDirectory(platformId);
        return AppendRomRelativeDirectory(Path.Combine(mediaRoot, subdirectory), relativeRomDirectory);
    }

    public static string GetProviderMediaRoot(string platformId, string providerName) =>
        Path.Combine(GetPlatformDirectory(platformId), "Extras", SanitizeDirectoryName(providerName));

    public static string AppendRomRelativeDirectory(string mediaDirectory, string? relativeRomDirectory)
    {
        var fullBase = Path.GetFullPath(mediaDirectory);
        if (string.IsNullOrWhiteSpace(relativeRomDirectory)) return fullBase;

        var normalized = relativeRomDirectory.Replace('\\', Path.DirectorySeparatorChar)
            .Replace('/', Path.DirectorySeparatorChar);
        if (Path.IsPathRooted(normalized))
            throw new ArgumentException("ROM subdirectory must be relative.", nameof(relativeRomDirectory));

        var segments = normalized.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
        if (segments.Any(segment => segment is "." or ".."))
            throw new ArgumentException("ROM subdirectory cannot contain traversal segments.", nameof(relativeRomDirectory));

        var result = Path.GetFullPath(Path.Combine(fullBase, Path.Combine(segments)));
        var prefix = Path.TrimEndingDirectorySeparator(fullBase) + Path.DirectorySeparatorChar;
        if (!result.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("ROM subdirectory is outside the media directory.", nameof(relativeRomDirectory));
        return result;
    }

    private static string SanitizeDirectoryName(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Equals("unknown", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException(GameMetadataManager.UiText.Get("AppPaths_InvalidProviderOrPlatformFolder"), nameof(value));
        var safe = new string(value.Trim().Select(ch =>
            Path.GetInvalidFileNameChars().Contains(ch) || ch is '/' or '\\' ? '_' : ch).ToArray());
        if (string.IsNullOrWhiteSpace(safe))
            throw new ArgumentException(GameMetadataManager.UiText.Get("AppPaths_InvalidFolderName"), nameof(value));
        if (safe is "." or "..")
            throw new ArgumentException("Folder name cannot be a relative path segment.", nameof(value));
        return safe;
    }

    public static void EnsureDirectories()
    {
        Directory.CreateDirectory(ConfDirectory);
        Directory.CreateDirectory(GameDataDirectory);
        Directory.CreateDirectory(RomNameCnDirectory);
    }

    public static string GetMediaSubdirectory(string mediaKey) =>
        GetMediaSubdirectory(mediaKey, "ScreenScraper");

    public static string GetMediaSubdirectory(string mediaKey, string sourceName)
    {
        if (string.Equals(mediaKey, "miximage", StringComparison.OrdinalIgnoreCase))
            return "miximages";

        var category = SourceProviderCatalog.FindCategory(sourceName, mediaKey);
        if (category?.DirectoryName is not { Length: > 0 } directoryName)
            throw new ArgumentException(
                $"Media category '{mediaKey}' is not defined for provider '{sourceName}'.",
                nameof(mediaKey));

        return directoryName.Replace('/', Path.DirectorySeparatorChar)
            .Replace('\\', Path.DirectorySeparatorChar);
    }

    private static string ResolveRootDirectory()
    {
        var applicationDirectory = AppContext.BaseDirectory;
        var parent = Directory.GetParent(Path.TrimEndingDirectorySeparator(applicationDirectory))?.FullName;
        if (!string.IsNullOrWhiteSpace(parent) && File.Exists(Path.Combine(parent, "GMM.exe")))
            return parent;

        return Path.GetFullPath(applicationDirectory);
    }
}
