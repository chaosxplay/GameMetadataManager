namespace GameMetadataManager.Services;

public static class AppPaths
{
    private static readonly Lazy<string> Root = new(ResolveRootDirectory);

    public static string RootDirectory => Root.Value;
    public static string ConfDirectory => Path.Combine(RootDirectory, "conf");
    public static string GameDataDirectory => Path.Combine(RootDirectory, "GameData");
    public static string RomNameCnDirectory => Path.Combine(RootDirectory, "RomNameCN");
    public static string SettingsFilePath => Path.Combine(ConfDirectory, "gui-settings.json");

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
            "video" or "videos" => "videos",
            "manual" or "manuals" => "manuals",
            _ => "media"
        };

    private static string ResolveRootDirectory() =>
        Path.GetFullPath(AppContext.BaseDirectory);
}
