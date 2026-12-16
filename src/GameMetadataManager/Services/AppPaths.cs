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

    // Every metadata provider stores its gamelist and media in an isolated folder.
    public static string GetSourceDirectory(string platformId, string sourceName)
    {
        var platformDirectory = GetPlatformDirectory(platformId);
        return Path.Combine(platformDirectory, SanitizeDirectoryName(sourceName));
    }

    public static string GetGamelistPath(string platformId, string sourceName = "ScreenScraper") =>
        Path.Combine(GetSourceDirectory(platformId, sourceName), "gamelist.xml");

    // Shared translated descriptions are stored once per platform, independently
    // of provider-specific gamelists.
    public static string GetLocalizedDescriptionsPath(string platformId) =>
        Path.Combine(GetPlatformDirectory(platformId), "Translations", "gamelist.xml");

    public static string GetMediaDirectory(string platformId, string sourceName, string mediaKey) =>
        Path.Combine(GetSourceDirectory(platformId, sourceName), GetMediaSubdirectory(mediaKey));

    private static string SanitizeDirectoryName(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Equals("unknown", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException(GameMetadataManager.UiText.Get("AppPaths_InvalidProviderOrPlatformFolder"), nameof(value));
        var safe = new string(value.Trim().Select(ch =>
            Path.GetInvalidFileNameChars().Contains(ch) || ch is '/' or '\\' ? '_' : ch).ToArray());
        if (string.IsNullOrWhiteSpace(safe))
            throw new ArgumentException(GameMetadataManager.UiText.Get("AppPaths_InvalidFolderName"), nameof(value));
        return safe;
    }

    public static void EnsureDirectories()
    {
        Directory.CreateDirectory(ConfDirectory);
        Directory.CreateDirectory(GameDataDirectory);
        Directory.CreateDirectory(RomNameCnDirectory);
    }

    public static string GetMediaSubdirectory(string mediaKey) =>
        mediaKey.ToLowerInvariant() switch
        {
            "image" or "cover" or "covers" => "covers",
            "screenshot" or "screenshots" => "screenshots",
            "titlescreen" or "titlescreens" => "titlescreens",
            "wheel" or "wheels" => "wheels",
            "marquee" or "marquees" => "marquees",
            "fanart" => "fanart",
            "bezel" or "bezel-4-3" or "bezel-16-9" => "bezels",
            "video" or "videos" => "videos",
            "manual" or "manuals" => "manuals",
            _ => "media"
        };

    private static string ResolveRootDirectory()
    {
        var applicationDirectory = AppContext.BaseDirectory;
        var parent = Directory.GetParent(Path.TrimEndingDirectorySeparator(applicationDirectory))?.FullName;
        if (!string.IsNullOrWhiteSpace(parent) && File.Exists(Path.Combine(parent, "GMM.exe")))
            return parent;

        return Path.GetFullPath(applicationDirectory);
    }
}
