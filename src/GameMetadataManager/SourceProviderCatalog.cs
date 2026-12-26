namespace GameMetadataManager;

internal sealed record SourceCategoryInfo(string Key, string Label);
internal sealed record SourceProviderInfo(
    string Name,
    bool IsAvailable,
    string UnavailableReason,
    string Description,
    IReadOnlyList<SourceCategoryInfo> Categories);

internal static class SourceProviderCatalog
{
    private static SourceCategoryInfo C(string key, string resourceKey) => new(key, resourceKey);

    // Provider and category descriptions are resource keys, never UI text literals.
    public static IReadOnlyList<SourceProviderInfo> All { get; } =
    [
        new("ScreenScraper", true, "", "SourceProvider_ScreenScraper", [
            C("metadata", "SourceCategory_Metadata"),
            C("image", "SourceCategory_Image"), C("box3d", "SourceCategory_Box3D"),
            C("screenshot", "SourceCategory_Screenshot"), C("titlescreen", "SourceCategory_Titlescreen"),
            C("fanart", "SourceCategory_Fanart"), C("flyer", "SourceCategory_Flyer"),
            C("wheel", "SourceCategory_Wheel"), C("wheel-hd", "SourceCategory_WheelHd"),
            C("wheel-tarcisios", "SourceCategory_WheelTarcisios"), C("marquee", "SourceCategory_Marquee"),
            C("steamgrid", "SourceCategory_SteamGrid"), C("overlay", "SourceCategory_Overlay"),
            C("bezel-16-9", "SourceCategory_Bezel"), C("video", "SourceCategory_Video"),
            C("manual", "SourceCategory_Manual"), C("physicalmedia", "SourceCategory_Support2D"),
            C("support-texture", "SourceCategory_PhysicalMediaTexture")
        ]),
        new("TheGamesDB", true, "", "SourceProvider_TheGamesDB", [
            C("metadata", "SourceCategory_Metadata"),
            C("image", "SourceCategory_Image"), C("screenshot", "SourceCategory_Screenshot"),
            C("titlescreen", "SourceCategory_Titlescreen"), C("fanart", "SourceCategory_Fanart"),
            C("logo", "SourceCategory_Logo"), C("wheel", "SourceCategory_Wheel"),
            C("marquee", "SourceCategory_Marquee"), C("banner", "SourceCategory_Banner")
        ]),
        new("LaunchBox", true, "", "SourceProvider_LaunchBox", [
            C("metadata", "SourceCategory_MetadataPlayers"),
            C("image", "SourceCategory_Image"), C("box3d", "SourceCategory_Box3D"), C("physicalmedia", "SourceCategory_PhysicalMedia"),
            C("screenshot", "SourceCategory_Screenshot"), C("titlescreen", "SourceCategory_Titlescreen"),
            C("wheel", "SourceCategory_Logo"), C("fanart", "SourceCategory_Fanart"), C("marquee", "SourceCategory_Banner")
        ]),
        new("ArcadeDB", true, "", "SourceProvider_ArcadeDB", [
            C("metadata", "SourceCategory_MetadataArcade"),
            C("image", "SourceCategory_Image"), C("screenshot", "SourceCategory_Screenshot"), C("decal", "SourceCategory_Decal"),
            C("marquee", "SourceCategory_Marquee"), C("fanart", "SourceCategory_MachineFanart"),
            C("video", "SourceCategory_Video"), C("manual", "SourceCategory_Manual")
        ]),
        new("GitHub Raw", true, "", "SourceProvider_GitHub_Raw", [
            C("image", "SourceCategory_Image"), C("screenshot", "SourceCategory_Screenshot"), C("titlescreen", "SourceCategory_Titlescreen"),
            C("wheel", "SourceCategory_Logo")
        ]),
        new("SteamGridDB", true, "", "SourceProvider_SteamGridDB", [
            C("steamgrid", "SourceCategory_Grid"), C("fanart", "SourceCategory_Hero"),
            C("wheel", "SourceCategory_Logo"), C("icon", "SourceCategory_Icon")
        ]),
        new("Steam", true, "", "SourceProvider_Steam", [
            C("metadata", "SourceCategory_Metadata"), C("image", "SourceCategory_Image"),
            C("screenshot", "SourceCategory_Screenshot"), C("fanart", "SourceCategory_Fanart")
        ]),
        new("GOG", true, "", "SourceProvider_GOG", [
            C("metadata", "SourceCategory_Metadata"), C("image", "SourceCategory_Image"),
            C("screenshot", "SourceCategory_Screenshot"), C("fanart", "SourceCategory_Fanart")
        ]),
        new("GameTDB", true, "", "SourceProvider_GameTDB", [
            C("image", "SourceCategory_Image")
        ]),
        new("IGDB", false, "SourceProvider_Unavailable_Unverified", "SourceProvider_IGDB", [
            C("metadata", "SourceCategory_Metadata"), C("image", "SourceCategory_Image"),
            C("screenshot", "SourceCategory_Screenshot"), C("fanart", "SourceCategory_Artwork")
        ]),
        new("MobyGames", false, "SourceProvider_Unavailable_Unverified", "SourceProvider_MobyGames", [
            C("metadata", "SourceCategory_MetadataPlayers"), C("image", "SourceCategory_Image"),
            C("screenshot", "SourceCategory_Screenshot")
        ]),
        new("HFSDB", false, "SourceProvider_Unavailable_NotIntegrated", "SourceProvider_HFSDB", [])
    ];

    public static IReadOnlyList<SourceProviderInfo> Available =>
        All.Where(source => source.IsAvailable).ToArray();

    public static SourceProviderInfo? Find(string name) =>
        All.FirstOrDefault(source => source.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    public static bool IsAvailable(string name) => Find(name)?.IsAvailable == true;

    /// <summary>Normalizes media category keys persisted by earlier GMM versions.</summary>
    public static string NormalizeMediaCategoryKey(string provider, string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return "";
        if (provider.Equals("ArcadeDB", StringComparison.OrdinalIgnoreCase) &&
            key.Equals("wheel", StringComparison.OrdinalIgnoreCase)) return "decal";
        if (provider.Equals("SteamGridDB", StringComparison.OrdinalIgnoreCase))
        {
            if (key.Equals("image", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("cover", StringComparison.OrdinalIgnoreCase)) return "steamgrid";
            if (key.Equals("marquee", StringComparison.OrdinalIgnoreCase)) return "icon";
        }
        if (key.Equals("cover", StringComparison.OrdinalIgnoreCase)) return "image";
        if (provider.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase))
        {
            if (key.Equals("support-2d", StringComparison.OrdinalIgnoreCase)) return "physicalmedia";
            // The former combined bezel option downloaded both variants. v1.5.0
            // retains only the supported 16:9 type.
            if (key.Equals("bezel", StringComparison.OrdinalIgnoreCase)) return "bezel-16-9";
        }
        return key;
    }
}
