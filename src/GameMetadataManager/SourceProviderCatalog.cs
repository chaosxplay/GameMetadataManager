namespace GameMetadataManager;

internal sealed record SourceCategoryInfo(
    string Key,
    string Label,
    string? DirectoryName,
    string? MainMediaKey,
    bool RequiresMediaClassification = false);

internal sealed record SourceProviderInfo(
    string Name,
    bool IsAvailable,
    string UnavailableReason,
    string Description,
    IReadOnlyList<SourceCategoryInfo> Categories);

internal static class SourceProviderCatalog
{
    private static SourceCategoryInfo C(
        string key, string resourceKey, string directoryName, string? mainMediaKey,
        bool requiresMediaClassification = false) =>
        new(key, resourceKey, directoryName, mainMediaKey, requiresMediaClassification);

    private static SourceCategoryInfo M(string resourceKey) =>
        new("metadata", resourceKey, null, null);

    // DirectoryName is relative to the provider workspace. MainMediaKey is the
    // canonical ScreenScraper category that an explicit "update to main media"
    // operation may target. These are intentionally independent values.
    public static IReadOnlyList<SourceProviderInfo> All { get; } =
    [
        new("ScreenScraper", true, "", "SourceProvider_ScreenScraper", [
            M("SourceCategory_Metadata"),
            C("image", "SourceCategory_Image", "covers", "image"),
            C("box3d", "SourceCategory_Box3D", "3dboxes", "box3d"),
            C("screenshot", "SourceCategory_Screenshot", "screenshots", "screenshot"),
            C("titlescreen", "SourceCategory_Titlescreen", "titlescreens", "titlescreen"),
            C("fanart", "SourceCategory_Fanart", "fanart", "fanart"),
            C("wheel", "SourceCategory_Wheel", "marquees", "wheel"),
            C("wheel-carbon", "SourceCategory_WheelCarbon", "Extras/wheel-carbon", "wheel-carbon"),
            C("wheel-steel", "SourceCategory_WheelSteel", "Extras/wheel-steel", "wheel-steel"),
            C("steamgrid", "SourceCategory_SteamGrid", "Extras/steamgrid", "steamgrid"),
            C("bezel-16-9", "SourceCategory_Bezel", "Extras/bezel", "bezel-16-9"),
            C("video", "SourceCategory_Video", "videos", "video"),
            C("manual", "SourceCategory_Manual", "manuals", "manual"),
            C("physicalmedia", "SourceCategory_Support2D", "physicalmedia", "physicalmedia"),
            C("support-texture", "SourceCategory_PhysicalMediaTexture", "Extras/support-texture", "support-texture")
        ]),
        new("TheGamesDB", true, "", "SourceProvider_TheGamesDB", [
            M("SourceCategory_Metadata"),
            C("image", "SourceCategory_Image", "images", "image"),
            C("screenshot", "SourceCategory_Screenshot", "screenshots", "screenshot"),
            C("titlescreen", "SourceCategory_Titlescreen", "titlescreens", "titlescreen"),
            C("fanart", "SourceCategory_Fanart", "fanart", "fanart"),
            C("logo", "SourceCategory_Logo", "logos", "wheel"),
            C("wheel", "SourceCategory_Wheel", "wheels", "wheel"),
            C("marquee", "SourceCategory_Marquee", "marquees", null),
            C("banner", "SourceCategory_Banner", "banners", null)
        ]),
        new("LaunchBox", true, "", "SourceProvider_LaunchBox", [
            M("SourceCategory_MetadataPlayers"),
            C("image", "SourceCategory_Image", "images", "image"),
            C("box3d", "SourceCategory_Box3D", "3dboxes", "box3d"),
            C("physicalmedia", "SourceCategory_PhysicalMedia", "physicalmedia", null, true),
            C("screenshot", "SourceCategory_Screenshot", "screenshots", "screenshot"),
            C("titlescreen", "SourceCategory_Titlescreen", "titlescreens", "titlescreen"),
            C("wheel", "SourceCategory_Logo", "logos", "wheel"),
            C("fanart", "SourceCategory_Fanart", "fanart", "fanart"),
            C("marquee", "SourceCategory_Banner", "banners", null)
        ]),
        new("ArcadeDB", true, "", "SourceProvider_ArcadeDB", [
            M("SourceCategory_MetadataArcade"),
            C("image", "SourceCategory_Image", "images", "image"),
            C("screenshot", "SourceCategory_Screenshot", "screenshots", "screenshot"),
            C("decal", "SourceCategory_Decal", "decals", null),
            C("marquee", "SourceCategory_Marquee", "marquees", null),
            C("fanart", "SourceCategory_MachineFanart", "fanart", null, true),
            C("video", "SourceCategory_Video", "videos", "video"),
            C("manual", "SourceCategory_Manual", "manuals", "manual")
        ]),
        new("GitHub Raw", true, "", "SourceProvider_GitHub_Raw", [
            C("image", "SourceCategory_Image", "images", "image"),
            C("screenshot", "SourceCategory_Screenshot", "screenshots", "screenshot"),
            C("titlescreen", "SourceCategory_Titlescreen", "titlescreens", "titlescreen"),
            C("wheel", "SourceCategory_Logo", "logos", "wheel")
        ]),
        new("SteamGridDB", true, "", "SourceProvider_SteamGridDB", [
            C("steamgrid", "SourceCategory_Grid", "grids", "steamgrid"),
            C("fanart", "SourceCategory_Hero", "heroes", "fanart"),
            C("wheel", "SourceCategory_Logo", "logos", "wheel"),
            C("icon", "SourceCategory_Icon", "icons", null)
        ]),
        new("Steam", true, "", "SourceProvider_Steam", [
            M("SourceCategory_Metadata"),
            C("image", "SourceCategory_Image", "images", "image"),
            C("screenshot", "SourceCategory_Screenshot", "screenshots", "screenshot"),
            C("fanart", "SourceCategory_Fanart", "fanart", "fanart")
        ]),
        new("GOG", true, "", "SourceProvider_GOG", [
            M("SourceCategory_Metadata"),
            C("image", "SourceCategory_Image", "images", "image"),
            C("screenshot", "SourceCategory_Screenshot", "screenshots", "screenshot"),
            C("fanart", "SourceCategory_Fanart", "fanart", "fanart")
        ]),
        new("GameTDB", true, "", "SourceProvider_GameTDB", [
            C("image", "SourceCategory_Image", "images", "image")
        ]),
        new("IGDB", false, "SourceProvider_Unavailable_Unverified", "SourceProvider_IGDB", [
            M("SourceCategory_Metadata"),
            C("image", "SourceCategory_Image", "images", "image"),
            C("screenshot", "SourceCategory_Screenshot", "screenshots", "screenshot"),
            C("fanart", "SourceCategory_Artwork", "artworks", "fanart")
        ]),
        new("MobyGames", false, "SourceProvider_Unavailable_Unverified", "SourceProvider_MobyGames", [
            M("SourceCategory_MetadataPlayers"),
            C("image", "SourceCategory_Image", "images", "image"),
            C("screenshot", "SourceCategory_Screenshot", "screenshots", "screenshot")
        ]),
        new("HFSDB", false, "SourceProvider_Unavailable_NotIntegrated", "SourceProvider_HFSDB", [])
    ];

    public static IReadOnlyList<SourceProviderInfo> Available =>
        All.Where(source => source.IsAvailable).ToArray();

    public static SourceProviderInfo? Find(string name) =>
        All.FirstOrDefault(source => source.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    public static SourceCategoryInfo? FindCategory(string provider, string key) =>
        Find(provider)?.Categories.FirstOrDefault(category =>
            category.Key.Equals(key, StringComparison.OrdinalIgnoreCase));

    public static SourceCategoryInfo? FindCategoryByDirectory(string provider, string directoryName) =>
        Find(provider)?.Categories.FirstOrDefault(category =>
            category.DirectoryName?.Replace('\\', '/').Equals(
                directoryName.Replace('\\', '/').Trim('/'), StringComparison.OrdinalIgnoreCase) == true);

    public static SourceCategoryInfo? FindCategoryByRelativeDirectory(string provider, string relativeDirectory)
    {
        var relative = relativeDirectory.Replace('\\', '/').Trim('/');
        return Find(provider)?.Categories
            .Where(category => !string.IsNullOrWhiteSpace(category.DirectoryName))
            .Where(category =>
            {
                var directory = category.DirectoryName!.Replace('\\', '/').Trim('/');
                return relative.Equals(directory, StringComparison.OrdinalIgnoreCase) ||
                    relative.StartsWith(directory + "/", StringComparison.OrdinalIgnoreCase);
            })
            .OrderByDescending(category => category.DirectoryName!.Length)
            .FirstOrDefault();
    }

    public static string? GetMainMediaCategory(string provider, string key) =>
        FindCategory(provider, key)?.MainMediaKey;

    public static bool CanUpdateToMainMedia(string provider, string key) =>
        GetMainMediaCategory(provider, key) is not null;

    public static bool IsAvailable(string name) => Find(name)?.IsAvailable == true;

    public static IReadOnlySet<string> ScreenScraperRootFolders { get; } =
        Find("ScreenScraper")!.Categories
            .Where(category => !string.IsNullOrWhiteSpace(category.DirectoryName))
            .Select(category => category.DirectoryName!.Split('/')[0])
            .Append("miximages")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public static IReadOnlySet<string> AllMediaFolderSegments { get; } =
        All.SelectMany(source => source.Categories)
            .Where(category => !string.IsNullOrWhiteSpace(category.DirectoryName))
            .SelectMany(category => category.DirectoryName!.Split('/'))
            .Append("miximages")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
}
