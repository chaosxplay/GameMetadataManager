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

    // ScreenScraper owns the platform-level main workspace; other providers remain isolated.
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
        string? relativeRomDirectory = null) =>
        AppendRomRelativeDirectory(
            Path.Combine(GetSourceDirectory(platformId, sourceName),
                GetMediaSubdirectory(mediaKey, sourceName)),
            relativeRomDirectory);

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
        var key = mediaKey.ToLowerInvariant();
        if (sourceName.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase))
        {
            return key switch
            {
                "image" or "cover" or "covers" => "covers",
                "box3d" or "3dboxes" => "3dboxes",
                "fanart" => "fanart",
                "manual" or "manuals" => "manuals",
                "wheel" or "marquee" or "marquees" => "marquees",
                "physicalmedia" or "support-2d" => "physicalmedia",
                "screenshot" or "screenshots" => "screenshots",
                "titlescreen" or "titlescreens" => "titlescreens",
                "video" or "videos" => "videos",
                "steamgrid" => Path.Combine("Extras", "steamgrid"),
                "wheel-carbon" => Path.Combine("Extras", "wheel-carbon"),
                "wheel-steel" => Path.Combine("Extras", "wheel-steel"),
                "bezel" or "bezel-16-9" => Path.Combine("Extras", "bezel"),
                "support-texture" => Path.Combine("Extras", "support-texture"),
                "miximage" or "miximages" => "miximages",
                _ => "media"
            };
        }

        return key switch
        {
            "image" or "cover" or "covers" or "steamgrid" => "covers",
            "box3d" or "3dboxes" => "3dboxes",
            "physicalmedia" or "support-2d" or "support-texture" => "physicalmedia",
            "miximage" or "miximages" => "miximages",
            "screenshot" or "screenshots" => "screenshots",
            "titlescreen" or "titlescreens" => "titlescreens",
            "wheel" or "wheel-hd" or "wheel-tarcisios" or "logo" or "wheels" => "wheels",
            "decal" or "icon" => key,
            "marquee" or "banner" or "marquees" => "marquees",
            "fanart" or "flyer" => "fanart",
            "overlay" or "bezel" or "bezel-16-9" => "bezels",
            "video" or "videos" => "videos",
            "manual" or "manuals" => "manuals",
            _ => key
        };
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
