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
    private static SourceCategoryInfo C(string key, string label) => new(key, label);

    // Keep available providers in the requested UI order. Unavailable providers
    // are listed last so they remain visible but cannot be selected.
    public static IReadOnlyList<SourceProviderInfo> All { get; } =
    [
        new("ScreenScraper", true, "", "覆盖众多复古游戏平台，优先通过 ROM 哈希识别游戏；提供文字资料及多种游戏媒体。", [
            C("metadata", "游戏基本资料（名称、简介、开发商、发行商、日期、类型、评分等）"),
            C("image", "游戏封面"), C("screenshot", "游戏截图"), C("titlescreen", "标题画面"),
            C("wheel", "Wheel 标志"), C("marquee", "Marquee 标志"), C("fanart", "Fan Art 背景图"), C("bezel", "Bezel 模拟器边框"),
            C("video", "游戏预览视频"), C("manual", "游戏说明书")
        ]),
        new("TheGamesDB", true, "", "社区维护的多平台游戏数据库，按游戏名称和平台查询，提供基本资料及常见封面、截图等媒体。", [
            C("metadata", "游戏基本资料（名称、简介、开发商、发行商、日期、类型、评分等）"),
            C("image", "游戏封面"), C("screenshot", "游戏截图"), C("titlescreen", "标题画面"),
            C("wheel", "Logo 标志"), C("marquee", "Banner 标志"), C("fanart", "Fan Art 背景图")
        ]),
        new("LaunchBox", true, "", "大型社区游戏资料库，覆盖家用机、掌机和 PC 游戏；下载官方 XML 资料包并在本机建立索引后进行匹配。", [
            C("metadata", "游戏基本资料（名称、简介、开发商、发行商、日期、类型、玩家人数、评分等）"),
            C("image", "游戏封面"), C("screenshot", "游戏截图"), C("titlescreen", "标题画面"),
            C("wheel", "Clear Logo 标志"), C("fanart", "Fan Art 背景图"), C("marquee", "Banner 标志")
        ]),
        new("ArcadeDB", true, "", "专注街机和 MAME 游戏，使用 ROM-set 短文件名匹配，可提供街机资料、机台图片及相关媒体。", [
            C("metadata", "游戏基本资料（名称、简介、制造商、年份、类型、玩家人数、评分等）"),
            C("image", "游戏封面"), C("screenshot", "游戏截图"), C("wheel", "Decal / Wheel 标志"),
            C("marquee", "Marquee 标志"), C("fanart", "机台 / Fan Art 图片"), C("bezel", "Bezel 模拟器边框（新媒体 API 测试中）"),
            C("video", "游戏预览视频"), C("manual", "游戏说明书")
        ]),
        new("GitHub Raw", true, "", "直接检索 libretro-thumbnails 官方缩略图仓库，按平台和 ROM 文件名获取封面、截图、标题画面及 Logo；不提供文字资料。", [
            C("image", "游戏封面"), C("screenshot", "游戏截图"), C("titlescreen", "标题画面"),
            C("wheel", "Logo 标志")
        ]),
        new("SteamGridDB", true, "", "由玩家社区维护的高质量游戏美术资源库，提供 Grid 封面、Hero 背景、Logo 和 Icon；仅提供图片资源。", [
            C("image", "Grid 封面"), C("fanart", "Hero 背景图"),
            C("wheel", "Logo 标志"), C("marquee", "Icon 图标")
        ]),
        new("IGDB", true, "", "覆盖现代及经典游戏的综合数据库，提供较丰富的文字资料、评分和游戏美术；需要 Twitch Developer OAuth 凭据。", [
            C("metadata", "游戏基本资料（名称、简介、开发商、发行商、日期、类型、评分等）"),
            C("image", "游戏封面"), C("screenshot", "游戏截图"), C("fanart", "Artwork 背景图")
        ]),
        new("MobyGames", true, "", "侧重游戏历史档案和详细发行信息，提供基本资料、封面与截图；API 访问需要有效订阅。", [
            C("metadata", "游戏基本资料（名称、简介、开发商、发行商、日期、类型、玩家人数、评分等）"),
            C("image", "游戏封面"), C("screenshot", "游戏截图")
        ]),
        new("Steam", true, "", "使用 Valve Steam 商店接口查询 PC 游戏资料、封面和截图；仅适用于 Steam 商店收录的 PC 游戏。", [
            C("metadata", "游戏基本资料（名称、简介、开发商、发行商、日期、类型等）"),
            C("image", "游戏封面"), C("screenshot", "游戏截图"), C("fanart", "背景图")
        ]),
        new("GOG", true, "", "面向 GOG 商店及经典 PC 游戏，查询商品资料、封面和截图；使用的公开商店接口可能随服务调整。", [
            C("metadata", "游戏基本资料（名称、简介、开发商、发行商、日期、类型等）"),
            C("image", "游戏封面"), C("screenshot", "游戏截图"), C("fanart", "背景图")
        ]),
        new("GameTDB", true, "", "专注 Nintendo 游戏封面，依据 NDS、3DS、Wii 和 GameCube ROM 中的游戏标识精确查找；目前仅提供封面。", [
            C("image", "游戏封面")
        ]),
        new("HFSDB", false, "尚未接入实际查询和媒体下载功能。", "HFSDB 尚未接入实际查询和媒体下载功能，暂时不可使用。", [])
    ];

    public static IReadOnlyList<SourceProviderInfo> Available =>
        All.Where(source => source.IsAvailable).ToArray();

    public static SourceProviderInfo? Find(string name) =>
        All.FirstOrDefault(source => source.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    public static bool IsAvailable(string name) => Find(name)?.IsAvailable == true;
}
