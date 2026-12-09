namespace GameMetadataManager;

internal sealed record SourceCategoryInfo(string Key, string Label);

internal sealed record SourceProviderInfo(
    string Name,
    bool IsAvailable,
    string UnavailableReason,
    IReadOnlyList<SourceCategoryInfo> Categories);

internal static class SourceProviderCatalog
{
    private static SourceCategoryInfo C(string key, string label) => new(key, label);

    public static IReadOnlyList<SourceProviderInfo> All { get; } =
    [
        new("ScreenScraper", true, "", [
            C("metadata", "游戏基本资料（名称、简介、开发商、发行商、日期、类型、评分等）"),
            C("image", "游戏封面"), C("screenshot", "游戏截图"), C("titlescreen", "标题画面"),
            C("wheel", "Wheel 标志"), C("marquee", "Marquee 标志"), C("fanart", "Fan Art 背景图"),
            C("video", "游戏预览视频"), C("manual", "游戏说明书")
        ]),
        new("TheGamesDB", true, "", [
            C("metadata", "游戏基本资料（名称、简介、开发商、发行商、日期、类型、评分等）"),
            C("image", "游戏封面"), C("screenshot", "游戏截图"), C("titlescreen", "标题画面"),
            C("wheel", "Logo 标志"), C("marquee", "Banner 标志"), C("fanart", "Fan Art 背景图")
        ]),
        new("ArcadeDB", true, "", [
            C("metadata", "游戏基本资料（名称、简介、制造商、年份、类型、玩家人数、评分等）"),
            C("image", "游戏封面"), C("screenshot", "游戏截图"), C("wheel", "Decal / Wheel 标志"),
            C("marquee", "Marquee 标志"), C("fanart", "机台 / Fan Art 图片"),
            C("video", "游戏预览视频"), C("manual", "游戏说明书")
        ]),
        new("IGDB", true, "", [
            C("metadata", "游戏基本资料（名称、简介、开发商、发行商、日期、类型、评分等）"),
            C("image", "游戏封面"), C("screenshot", "游戏截图"), C("fanart", "Artwork 背景图")
        ]),
        new("MobyGames", true, "", [
            C("metadata", "游戏基本资料（名称、简介、开发商、发行商、日期、类型、玩家人数、评分等）"),
            C("image", "游戏封面"), C("screenshot", "游戏截图")
        ]),
        new("GitHub Raw", true, "", [
            C("image", "游戏封面"), C("screenshot", "游戏截图"), C("titlescreen", "标题画面"),
            C("wheel", "Logo 标志")
        ]),
        new("GameTDB", true, "", [ C("image", "游戏封面") ]),
        new("LaunchBox", true, "", [
            C("metadata", "游戏基本资料（名称、简介、开发商、发行商、日期、类型、玩家人数、评分等）"),
            C("image", "游戏封面"), C("screenshot", "游戏截图"), C("titlescreen", "标题画面"),
            C("wheel", "Clear Logo 标志"), C("fanart", "Fan Art 背景图"), C("marquee", "Banner 标志")
        ]),
        new("GOG", true, "", [
            C("metadata", "游戏基本资料（名称、简介、开发商、发行商、日期、类型等）"),
            C("image", "游戏封面"), C("screenshot", "游戏截图"), C("fanart", "背景图")
        ]),
        new("Steam", true, "", [
            C("metadata", "游戏基本资料（名称、简介、开发商、发行商、日期、类型等）"),
            C("image", "游戏封面"), C("screenshot", "游戏截图"), C("fanart", "背景图")
        ]),
        new("SteamGridDB", true, "", [
            C("image", "Grid 封面"), C("fanart", "Hero 背景图"),
            C("wheel", "Logo 标志"), C("marquee", "Icon 图标")
        ]),
        new("HFSDB", false, "尚未接入实际查询和媒体下载功能。", [])
    ];

    public static IReadOnlyList<SourceProviderInfo> Available =>
        All.Where(source => source.IsAvailable).ToArray();

    public static SourceProviderInfo? Find(string name) =>
        All.FirstOrDefault(source => source.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    public static bool IsAvailable(string name) => Find(name)?.IsAvailable == true;
}
