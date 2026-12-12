using System.Globalization;
using System.Resources;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace GameMetadataManager;

internal static class UiText
{
    private static readonly ResourceManager Resources =
        new("GameMetadataManager.Strings", typeof(UiText).Assembly);

    private const uint LCMAP_TRADITIONAL_CHINESE = 0x04000000;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int LCMapStringEx(
        string lpLocaleName, uint dwMapFlags, string lpSrcStr, int cchSrc,
        StringBuilder? lpDestStr, int cchDest, IntPtr lpVersionInformation,
        IntPtr lpReserved, IntPtr sortHandle);

    public static string Get(string key) =>
        Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;

    public static string ToTraditionalChinese(string? value)
    {
        if (string.IsNullOrEmpty(value) || !value.Any(ch => ch is >= '\u3400' and <= '\u9fff'))
            return value ?? string.Empty;
        try
        {
            var required = LCMapStringEx("zh-TW", LCMAP_TRADITIONAL_CHINESE,
                value, value.Length, null, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            if (required <= 0) return value;
            var output = new StringBuilder(required);
            var written = LCMapStringEx("zh-TW", LCMAP_TRADITIONAL_CHINESE,
                value, value.Length, output, output.Capacity,
                IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            return written > 0 ? output.ToString(0, written) : value;
        }
        catch (DllNotFoundException) { return value; }
        catch (EntryPointNotFoundException) { return value; }
    }

    private static readonly Dictionary<string, string> English = new(StringComparer.Ordinal)
    {
        ["游戏资料管理器 - Game Metadata Manager"] = "Game Metadata Manager",
        ["资料刮削"] = "Metadata Scraping", ["游戏刮削"] = "Game Scraping", ["简介翻译"] = "Description Translation",
        ["关于"] = "About", ["软件简介"] = "About the Software",
        ["作者信息"] = "Author", ["版本：v1.0.0"] = "Version: v1.0.0", ["（未验证）"] = "(Unverified)", ["版权与许可"] = "Copyright & License",
        ["鸣谢资料来源"] = "Acknowledgements",
        ["Game Metadata Manager（GMM）是一款面向 Windows x64 的免费开源游戏资料管理工具。"] = "Game Metadata Manager (GMM) is a free and open-source game metadata management tool for Windows x64.",
        ["支持扫描和识别 ROM、通过多个在线资料来源获取游戏信息与媒体、管理封面/截图/Logo/背景图等资源，"] = "It scans and identifies ROMs, retrieves game information and media from multiple online providers, and manages covers, screenshots, logos, and backgrounds. ",
        ["并编辑兼容 ES-DE 的 gamelist.xml。另提供 RomNameCN 中文名称匹配、Gemini 游戏简介翻译，"] = "It also edits ES-DE-compatible gamelist.xml files and provides RomNameCN Chinese-name matching and Gemini game-description translation, ",
        ["以及网络代理和本地资料管理功能。"] = "along with proxy and local metadata-management features.",
        ["作者 / 项目维护者：chaosxplay"] = "Author / Maintainer: chaosxplay",
        ["项目：Game Metadata Manager（GMM）"] = "Project: Game Metadata Manager (GMM)",
        ["GitHub 项目主页：https://github.com/chaosxplay/GameMetadataManager"] = "GitHub Project: https://github.com/chaosxplay/GameMetadataManager",
        ["GMM 按 GNU General Public License v3.0（GPL-3.0）发布。用户可依照该许可证的条款使用、研究、修改和再分发本软件。"] = "GMM is released under the GNU General Public License v3.0 (GPL-3.0). You may use, study, modify, and redistribute it under the terms of that license.",
        ["本软件会访问第三方资料库或商店服务；其名称、商标、游戏资料及媒体版权归各自权利人或贡献者所有，"] = "This software accesses third-party databases and store services. Their names, trademarks, game data, and media remain the property of their respective rights holders or contributors. ",
        ["GMM 与这些服务并无隶属或所有权关系。"] = "GMM is not affiliated with or the owner of these services.",
        ["查看 GPL-3.0 许可证"] = "View GPL-3.0 License",
        ["Skyscraper — 感谢 Lars Muldjord 及 Skyscraper 项目贡献者；GMM 开发过程中参考了其原始代码（github.com/muldjord/skyscraper）"] = "Skyscraper — Thanks to Lars Muldjord and the Skyscraper project contributors; its original source code was consulted during GMM development (github.com/muldjord/skyscraper)",
        ["ScreenScraper — ScreenScraper 团队及社区贡献者（screenscraper.fr）"] = "ScreenScraper — ScreenScraper team and community contributors (screenscraper.fr)",
        ["TheGamesDB — TheGamesDB 维护团队及社区贡献者（thegamesdb.net）"] = "TheGamesDB — TheGamesDB team and community contributors (thegamesdb.net)",
        ["LaunchBox Games Database — LaunchBox 团队及资料库贡献者（gamesdb.launchbox-app.com）"] = "LaunchBox Games Database — LaunchBox team and database contributors (gamesdb.launchbox-app.com)",
        ["ArcadeDB — Arcade Italia / Michele 及社区贡献者（adb.arcadeitalia.net）"] = "ArcadeDB — Arcade Italia / Michele and community contributors (adb.arcadeitalia.net)",
        ["GitHub Raw / libretro-thumbnails — Libretro 项目及仓库贡献者（github.com/libretro）"] = "GitHub Raw / libretro-thumbnails — Libretro project and repository contributors (github.com/libretro)",
        ["SteamGridDB — SteamGridDB 团队及玩家社区贡献者（steamgriddb.com）"] = "SteamGridDB — SteamGridDB team and community contributors (steamgriddb.com)",
        ["IGDB — Twitch（Amazon）及游戏资料贡献者（igdb.com）"] = "IGDB — Twitch (Amazon) and game data contributors (igdb.com)",
        ["MobyGames — Atari 团队及 MobyGames 社区贡献者（mobygames.com）"] = "MobyGames — Atari team and MobyGames community contributors (mobygames.com)",
        ["Steam — Valve Corporation（store.steampowered.com）"] = "Steam — Valve Corporation (store.steampowered.com)",
        ["GOG — GOG 团队（gog.com）"] = "GOG — GOG team (gog.com)",
        ["GameTDB — GameTDB 社区及资料贡献者（gametdb.com）"] = "GameTDB — GameTDB community and database contributors (gametdb.com)",
        ["HFSDB — HFS-Play / HFS-DB 社区（当前版本尚未接入，暂不可用）"] = "HFSDB — HFS-Play / HFS-DB community (not yet integrated; unavailable in this version)",
        ["感谢所有资料库维护者、开发者和社区成员长期整理、维护并分享游戏资料与媒体。各来源的使用均应遵守其自身服务条款及内容授权要求。"] = "Thank you to all database maintainers, developers, and community members who organize, maintain, and share game data and media. Use of each provider must comply with its own terms of service and content licensing requirements.",
        ["列表编辑"] = "Game List", ["资料来源"] = "Metadata Sources", ["其他设置"] = "Settings",
        ["选择游戏目录、识别平台，并执行单个或批量刮削任务。"] = "Select a game folder, identify the platform, and scrape one or multiple games.", ["尚未完成正式验证，暂不可用于刮削。"] = "Not yet fully verified; unavailable for scraping.",
        ["ROM 目录："] = "ROM Folder:", ["选择目录并扫描"] = "Select Folder & Scan",
        ["平台："] = "Platform:", ["刮削来源："] = "Scraping Source:",
        ["全选"] = "Select All", ["清空选择"] = "Clear Selection",
        ["刮削所选游戏"] = "Scrape Selected Games", ["终止刮削"] = "Stop Scraping",
        ["手工编辑当前游戏目录或指定 gamelist.xml 中的游戏资料。"] = "Edit game metadata in the current game folder or a selected gamelist.xml.",
        ["导入 gamelist.xml"] = "Import gamelist.xml", ["保存 gamelist.xml"] = "Save gamelist.xml",
        ["当前工作集"] = "Current Workspace", ["游戏名称"] = "Game Name", ["ROM 文件"] = "ROM File",
        ["ROM 文件名"] = "ROM Filename", ["游戏记录："] = "Game Entries: ", ["文件："] = "File: ",
        ["当前文件：使用游戏列表中已载入的记录"] = "Current file: Using records loaded in the Game List",
        ["使用 Gemini 翻译游戏简介；RomNameCN 中文名称匹配为独立的中文区辅助功能。"] = "Translate game descriptions with Gemini. RomNameCN name matching is a separate helper for Chinese users.",
        ["选择 gamelist.xml"] = "Select gamelist.xml", ["游戏平台："] = "Platform:",
        ["选择 gamelist.xml 后请确认平台；无法自动识别时可在此手动指定。"] = "Confirm the platform after selecting gamelist.xml. If it cannot be detected automatically, select it here.",
        ["中文区辅助功能"] = "Chinese-Language Helpers", ["RomNameCN 中文名称匹配"] = "RomNameCN Chinese Name Matching",
        ["自动下载并使用 RomNameCN 平台 CSV 对照表。"] = "Automatically download and use RomNameCN platform CSV lookup tables.",
        ["目录："] = "Folder:", ["格式示例（首行是表头）："] = "Format example (the first row is the header):",
        ["更新 RomNameCN 对照表"] = "Update RomNameCN Tables", ["匹配中文名称"] = "Match Chinese Names",
        ["中文简介适配 ES-DE 显示问题"] = "Chinese Description Display Compatibility for ES-DE",
        ["适配ES-DE简介显示"] = "Adapt Descriptions for ES-DE", ["还原ES-DE简介显示适配"] = "Restore ES-DE Description Formatting",
        ["Gemini 游戏简介翻译"] = "Gemini Game Description Translation", ["API 密钥："] = "API Key:",
        ["翻译目标语言："] = "Target Language:", ["保存 API 设置"] = "Save API Settings",
        ["翻译当前游戏列表中已有的简介内容。请先从资料来源获取游戏资料，再执行翻译。API Key 使用 Windows DPAPI 加密保存在本机。"] = "Translate descriptions already present in the current game list. Scrape game data from a metadata source first. The API key is encrypted locally using Windows DPAPI.",
        ["翻译游戏简介"] = "Translate Game Descriptions", ["终止翻译"] = "Stop Translation",
        ["勾选来源名称左侧的复选框以启用刮削源；点击来源名称可查看和配置对应服务。实际刮削来源在“游戏刮削”页面单独选择。"] = "Check a source to enable it. Select its name to configure the service. The active scraping source is selected separately on the Game Scraping page.",
        ["刮削来源"] = "Scraping Sources", ["勾选启用；点击名称配置"] = "Check to enable; select the name to configure",
        ["保存来源设置"] = "Save Source Settings", ["运行日志"] = "Activity Log",
        ["尚未选择 ROM 目录"] = "No ROM folder selected", ["就绪"] = "Ready",
        ["自动识别"] = "Auto Detect", ["自动识别 / 请选择平台"] = "Auto Detect / Select Platform",
        ["在资源管理器中显示 ROM"] = "Show ROM in File Explorer", ["打开 ROM 所在文件夹"] = "Open ROM Folder",
        ["复制 ROM 完整路径"] = "Copy Full ROM Path", ["从列表移除（不删除 ROM 文件）"] = "Remove from List (Keep ROM File)",
        ["选择包含游戏 ROM 的目录"] = "Select the Folder Containing Game ROMs",
        ["选择 ROM 目录："] = "ROM Folder:", ["需要手动选择平台"] = "Platform Selection Required",
        ["请选择游戏平台"] = "Select a Platform", ["扫描失败"] = "Scan Failed",
        ["请先扫描 ROM 目录或导入 gamelist.xml。"] = "Scan a ROM folder or import a gamelist.xml first.",
        ["没有游戏记录"] = "No Game Entries", ["没有选择游戏"] = "No Games Selected",
        ["资料来源尚未接入"] = "Metadata Source Not Available", ["资料来源未启用"] = "Metadata Source Disabled",
        ["ArcadeDB 使用确认"] = "ArcadeDB Usage Confirmation", ["操作失败"] = "Operation Failed",
        ["错误："] = "Error: ", ["端口无效"] = "Invalid Port",
        ["代理端口必须是 1 到 65535 之间的整数。"] = "The proxy port must be an integer between 1 and 65535.",
        ["语言设置已保存，下次启动生效"] = "Language settings saved. Changes take effect after restarting.",
        ["网络设置已保存"] = "Network settings saved", ["保存网络设置失败"] = "Failed to save network settings",
        ["Windows x64 · 自包含版本"] = "Windows x64 · Self-contained",
        ["仅显示当前来源实际支持的资料类型；勾选需要获取的项目。"] = "Only categories supported by the current source are shown. Select the items you want to retrieve.",
        ["点击来源名称进行配置；灰色来源暂不可用"] = "Select a source name to configure it. Gray sources are currently unavailable.",
        ["资料类别（仅对当前来源生效）"] = "Metadata Categories (For This Source Only)",
        ["各来源独立保存资料和媒体类别偏好；可在下方启用需要使用的刮削源。"] = "Metadata and media category preferences are saved separately for each source. Enable the sources you want to use.",
        ["当前来源凭据"] = "Credentials for Current Source",
        ["账号"] = "Username", ["密码"] = "Password", ["测试连接"] = "Test Connection",
        ["正在测试…"] = "Testing…", ["只需填写个人 ScreenScraper 账号和密码；开发者凭据由 GMM 发布版本提供。"] = "Enter your personal ScreenScraper username and password. Developer credentials are provided by the GMM release.",
        ["覆盖众多复古游戏平台，优先通过 ROM 哈希识别游戏；提供文字资料及多种游戏媒体。"] = "ScreenScraper covers many retro platforms, uses ROM hashes for matching when possible, and provides metadata and a wide range of media.",
        ["社区维护的多平台游戏数据库，按游戏名称和平台查询，提供基本资料及常见封面、截图等媒体。"] = "A community-maintained multi-platform database. Searches by game title and platform, with metadata, covers, screenshots, and other common media.",
        ["大型社区游戏资料库，覆盖家用机、掌机和 PC 游戏；下载官方 XML 资料包并在本机建立索引后进行匹配。"] = "A large community game database covering consoles, handhelds, and PC games. Its official XML package is downloaded and indexed locally for matching.",
        ["专注街机和 MAME 游戏，使用 ROM-set 短文件名匹配，可提供街机资料、机台图片及相关媒体。"] = "Focused on arcade and MAME games. Matches short ROM-set names and can provide arcade metadata, cabinet artwork, and related media.",
        ["直接检索 libretro-thumbnails 官方缩略图仓库，按平台和 ROM 文件名获取封面、截图、标题画面及 Logo；不提供文字资料。"] = "Searches the official libretro-thumbnails repository by platform and ROM filename for covers, screenshots, title screens, and logos. No text metadata.",
        ["由玩家社区维护的高质量游戏美术资源库，提供 Grid 封面、Hero 背景、Logo 和 Icon；仅提供图片资源。"] = "A community artwork library offering Grid covers, Hero backgrounds, logos, and icons. Artwork only; no text metadata.",
        ["覆盖现代及经典游戏的综合数据库，提供较丰富的文字资料、评分和游戏美术；需要 Twitch Developer OAuth 凭据。"] = "A broad database of modern and classic games with metadata, ratings, and artwork. Twitch Developer OAuth credentials are required.",
        ["侧重游戏历史档案和详细发行信息，提供基本资料、封面与截图；API 访问需要有效订阅。"] = "Emphasizes game history and release details, with metadata, covers, and screenshots. API access requires an active subscription.",
        ["使用 Valve Steam 商店接口查询 PC 游戏资料、封面和截图；仅适用于 Steam 商店收录的 PC 游戏。"] = "Uses Valve's Steam Store interfaces for PC game metadata, covers, and screenshots. Limited to PC games listed in the Steam Store.",
        ["面向 GOG 商店及经典 PC 游戏，查询商品资料、封面和截图；使用的公开商店接口可能随服务调整。"] = "Searches GOG Store and classic PC games for product metadata, covers, and screenshots. Its public store interface may change.",
        ["专注 Nintendo 游戏封面，依据 NDS、3DS、Wii 和 GameCube ROM 中的游戏标识精确查找；目前仅提供封面。"] = "Nintendo-focused cover database. Looks up NDS, 3DS, Wii, and GameCube games using identifiers in ROM files; covers only.",
        ["HFSDB 尚未接入实际查询和媒体下载功能，暂时不可使用。"] = "HFSDB is not yet integrated for metadata lookup or media downloads and is currently unavailable.",
        ["需要在 TheGamesDB 官网申请 API Key；GMM 会使用其平台目录匹配平台 ID。"] = "Request an API key from TheGamesDB. GMM uses its platform directory to resolve platform IDs.",
        ["需要 Twitch Developer 应用的 Client ID 和 Client Secret，使用 OAuth Client Credentials 获取访问令牌。"] = "A Twitch Developer application's Client ID and Client Secret are required. OAuth Client Credentials are used to obtain an access token.",
        ["需要 MobyGames API 订阅提供的 API Key；当前接入将使用 API v2。"] = "An API key from a MobyGames API subscription is required. This integration uses API v2.",
        ["无需 API Key。仅支持 Arcade/MAME ROM-set；使用前请按服务说明联系维护者。"] = "No API key is required. Arcade/MAME ROM sets only. Contact the service maintainer before use as instructed.",
        ["HFSDB 目前仅保留来源配置占位，尚未接入实际查询和媒体下载。"] = "HFSDB is currently a placeholder. Search and media downloads are not yet implemented.",
        ["请填写该来源提供的 API 凭据。"] = "Enter the API credentials provided by this service.",
        ["选择 ScreenScraper 游戏匹配"] = "Select a ScreenScraper Match", ["使用此匹配"] = "Use This Match",
        ["取消"] = "Cancel", ["覆盖已存在的本地媒体文件"] = "Overwrite Existing Local Media Files",
        ["选择要下载的游戏媒体"] = "Select Game Media to Download", ["开始下载"] = "Start Download",
        ["清空"] = "Clear", ["保存"] = "Save", ["代理服务器"] = "Proxy Server",
        ["代理类型："] = "Proxy Type:", ["代理服务器 IP / URL："] = "Proxy Server IP / URL:",
        ["端口："] = "Port:", ["代理用户名："] = "Proxy Username:", ["代理密码："] = "Proxy Password:",
        ["IP 或域名"] = "IP address or hostname", ["不使用代理"] = "No Proxy",
        ["例如：127.0.0.1 或 proxy.example.com"] = "e.g. 127.0.0.1 or proxy.example.com",
        ["可选"] = "Optional", ["可选，保存时加密"] = "Optional; encrypted when saved",
        ["例如：7890"] = "e.g. 7890",
        ["游戏封面（正面盒图）"] = "Game Cover (Front Box Art)", ["游戏截图"] = "Screenshots",
        ["标题画面"] = "Title Screen", ["Wheel 标志"] = "Wheel Logo", ["Marquee 标志"] = "Marquee Logo",
        ["Fan Art 背景图"] = "Fan Art", ["游戏预览视频（MP4）"] = "Game Preview Video (MP4)",
        ["游戏手册（PDF）"] = "Game Manual (PDF)", ["游戏简介"] = "Description",
        ["开发商"] = "Developer", ["发行商"] = "Publisher", ["发行日期"] = "Release Date",
        ["游戏类型"] = "Genre", ["评分（星级 0–5）"] = "Rating (0–5 Stars)",
         ["ROM 目录"] = "ROM Folder",
        ["资料来源设置已保存"] = "Metadata source settings saved",
        ["资料来源凭据、启用状态与类别偏好已保存；媒体输出目录固定为 GameData。"] = "Source credentials, enabled states, and category preferences saved. Media output folder is fixed to GameData.",
        ["GMM 启动完成。"] = "GMM started.",
        ["当前列表没有已匹配 ScreenScraper 游戏 ID 的记录。请先执行 ScreenScraper 刮削。"] = "No games in the current list have a matched ScreenScraper game ID. Run a ScreenScraper scrape first.",
        ["没有可下载的游戏"] = "No Games Available for Download",
        ["请至少选择一种媒体类型。"] = "Select at least one media type.",
        ["没有选择媒体"] = "No Media Selected",
        ["请先载入需要处理的 gamelist.xml。"] = "Load the gamelist.xml you want to process first.",
        ["尚未载入文件"] = "No File Loaded",
        ["请输入 Gemini API Key。"] = "Enter your Gemini API key.",
        ["缺少 API Key"] = "Missing API Key",
        ["Gemini API 设置已保存"] = "Gemini API settings saved",
        ["请先在“游戏选择”中扫描 ROM，或载入游戏列表。"] = "Scan ROMs on the Game Scraping page or load a game list first.",
        ["没有可翻译内容"] = "No Translatable Descriptions",
        ["正在准备简介翻译任务…"] = "Preparing description translation…",
        ["请先在“简介翻译”页面填写并保存 Gemini API Key。"] = "Enter and save your Gemini API key on the Description Translation page first.",
        ["简介翻译结果"] = "Description Translation Results",
        ["简介翻译失败"] = "Description Translation Failed",
        ["简介翻译完成"] = "Description Translation Completed",
        ["简介翻译任务失败："] = "Description translation task failed: ",
        ["保存完成"] = "Save Completed", ["保存 gamelist.xml 失败"] = "Failed to save gamelist.xml",
        ["导入失败"] = "Import Failed", ["导出失败"] = "Export Failed",
        ["适配完成"] = "Adaptation Completed", ["适配失败"] = "Adaptation Failed",
        ["无需修改"] = "No Changes Needed", ["还原完成"] = "Restore Completed",
        ["还原失败"] = "Restore Failed", ["无需还原"] = "No Restore Needed",
        ["更新完成"] = "Update Completed", ["RomNameCN 更新失败"] = "RomNameCN Update Failed",
        ["中文名称匹配结果"] = "Chinese Name Matching Results", ["中文名称应用失败"] = "Failed to Apply Chinese Names",
        ["需要指定游戏平台"] = "Platform Required", ["未识别平台"] = "Unknown Platform",
        ["没有平台信息"] = "Platform Information Missing", ["尚未选择目标平台"] = "Target Platform Not Selected",
        ["平台一致"] = "Platform Unchanged", ["统一修改平台"] = "Change Platform for All Games",
        ["修改完成"] = "Changes Applied", ["刮削成功"] = "Scrape Successful",
        ["刮削失败"] = "Scrape Failed", ["刮削已终止"] = "Scraping Stopped",
        ["批量刮削结果"] = "Batch Scraping Results", ["批量媒体下载结果"] = "Batch Media Download Results",
        ["媒体下载结果"] = "Media Download Results", ["媒体下载失败"] = "Media Download Failed",
        ["没有匹配结果"] = "No Matching Results", ["无法搜索"] = "Search Unavailable",
        ["搜索失败"] = "Search Failed", ["提示"] = "Notice",
        ["游戏记录：扫描 ROM 目录后显示"] = "Game entries: shown after scanning the ROM folder",
        ["中文名称表：RomNameCN\\<平台 ID>.csv（例如 3ds.csv）"] = "Chinese name table: RomNameCN\\<platform ID>.csv (e.g. 3ds.csv)",
        ["导入和导出：保存到 GameData\\<平台>\\gamelist.xml"] = "Import/export: saved to GameData\\<platform>\\gamelist.xml",
        ["提示：修改后请保存 gamelist.xml，才能写回 ES-DE 数据。"] = "Tip: Save gamelist.xml after editing to apply changes in ES-DE.",

        ["格式示例（首行是表头）：\\r\\n"] = "Format example (first row is the header):\\r\\n",
        ["选择需要中文化的 gamelist.xml"] = "Select the gamelist.xml to process",
        ["已载入 gamelist.xml："] = "Loaded gamelist.xml: ",
        ["载入完成"] = "Load Completed", ["载入 gamelist.xml 失败"] = "Failed to Load gamelist.xml",
        ["自动载入上次游戏目录："] = "Restored previous game folder: ",
        ["上次游戏目录不存在，等待选择新的目录。"] = "The previous game folder no longer exists. Select a new folder.",
         ["已手动指定目录平台："] = "Manually selected folder platform: ",
        ["；刮削输出目录已确定。"] = "; scraping output folder is set.",
        ["当前目录的平台无法识别。请先在游戏刮削页的平台输入框中选择或输入正确的平台名称；确认前不会创建 unknown 文件夹。"] = "The platform for this folder could not be identified. Select or enter the correct platform on the Game Scraping page. No unknown folder will be created until you confirm.",
        ["正在扫描 ROM…"] = "Scanning ROMs…", ["目录刮削平台："] = "Folder scraping platform: ",
        ["未能确定"] = "Not determined", ["待手动选择平台"] = "Platform selection required",
        ["扫描完成：平台待手动选择"] = "Scan complete: platform selection required",
        ["未能自动识别平台。请在上方平台输入框中选择或输入平台名称，确认后才可刮削。"] = "The platform could not be detected automatically. Select or enter a platform above before scraping.",
        ["扫描完成：找到"] = "Scan complete: found ", [" 个游戏；默认 gamelist："] = " games; default gamelist: ",
        ["自动载入现有 gamelist.xml：导入"] = "Imported ", [" 条游戏资料"] = " game entries",
        ["ROM 扫描完成："] = "ROM scan completed: ", [" 个游戏"] = " games",
        ["RomNameCN：将"] = "RomNameCN: assigning ", ["个未识别平台的游戏按当前平台设置为"] = " games with unknown platforms to the selected platform ",
         ["正在检查 RomNameCN 数据…"] = "Checking RomNameCN data…",
        ["RomNameCN：准备加载平台表："] = "RomNameCN: preparing platform tables: ",
        ["首次自动下载 RomNameCN 平台表："] = "First-time automatic download of RomNameCN platform tables: ",
        ["个"] = "", ["RomNameCN 已应用"] = "RomNameCN applied ",
        ["个中文名称（请保存 gamelist.xml）"] = " Chinese names (save gamelist.xml to keep the changes)",
        ["未识别平台（请在顶部选择平台）"] = "Unknown platform (select a platform above)",
        ["（RomNameCN 暂无对应数据表）"] = " (no RomNameCN table available for this platform)",
         ["RomNameCN 中文名称应用失败"] = "Failed to Apply RomNameCN Chinese Names",
        ["RomNameCN 应用异常："] = "RomNameCN application error: ", 
         ["Gemini API 设置已保存（API Key 使用 Windows DPAPI 加密）。"] = "Gemini API settings saved (the API key is encrypted with Windows DPAPI).",
        ["Gemini 翻译目标语言："] = "Gemini translation target language: ",
        ["Gemini 翻译简介："] = "Translating description with Gemini: ",
        ["简介翻译完成："] = "Description translated: ", ["简介翻译失败："] = "Description translation failed: ",
        ["本地化完成：翻译"] = "Localization completed: translated ", ["，跳过"] = ", skipped ",
        ["，失败"] = ", failed ", ["成功："] = "Succeeded: ", ["跳过（已符合目标语言）："] = "Skipped (already in target language): ",
        ["失败："] = "Failed: ", ["失败项目："] = "Failed items: ",
        ["是否现在保存 gamelist.xml？"] = "Save gamelist.xml now?",
        ["翻译已终止：已完成"] = "Translation stopped: completed ", ["条"] = " entries",
        ["已完成内容保留在当前列表。是否现在保存？"] = "Completed translations remain in the current list. Save now?",
        ["ES-DE 简介适配完成：检查"] = "ES-DE description adaptation completed: checked ",
        ["条简介，修改"] = " descriptions, modified ", ["条；原文件已自动备份。"] = ". Original file backed up.",
        ["适配会在连续中文字符间加入不可见换行控制字符，并保护中英文标点，改善 ES-DE 简介自动换行；不改变可见文字。原文件会自动备份。适配后不建议继续在 GMM 中编辑简介，以免不可见字符影响编辑。"] = "Adds invisible line-break controls between consecutive Chinese characters and protects punctuation to improve automatic wrapping in ES-DE. Visible text is unchanged and the original file is backed up. Editing descriptions in GMM after adaptation is not recommended because invisible characters may affect editing.",
        ["此操作将处理当前 gamelist.xml 中所有游戏的 <desc> 简介："] = "This operation processes the <desc> descriptions of all games in the current gamelist.xml:",
        ["不会改变可见文字。原文件会先自动备份，是否继续？"] = "Visible text will not change. The original file will be backed up. Continue?",
        ["适配后再编辑会在简介编辑区看到多个方格，严重影响手动编辑，建议在最后复制到 ES-DE 软件中之前再做本操作。"] = "After adaptation, editing may show placeholder boxes in the description editor. For best results, do this only before copying the final gamelist into ES-DE.",
        ["还原 ES-DE 简介显示适配"] = "Restore ES-DE Description Formatting",
        ["正在适配 ES-DE 简介显示…"] = "Adapting descriptions for ES-DE…",
        ["正在还原 ES-DE 简介显示适配…"] = "Restoring ES-DE description formatting…",
        ["检查了"] = "Checked ", ["条简介，没有发现需要修改的内容。"] = " descriptions; no changes were needed.",
         ["条简介，没有发现需要清理的适配字符。"] = " descriptions; no adaptation characters were found.",
        ["未创建备份，也未改写文件。"] = "No backup was created and the file was not modified.",
        ["请先载入 gamelist.xml，并在本页顶部选择游戏平台。"] = "Load a gamelist.xml and select a platform at the top of this page first.",
        ["正在更新 RomNameCN CSV 数据…"] = "Updating RomNameCN CSV data…",
        ["RomNameCN 更新完成：下载/覆盖"] = "RomNameCN update completed: downloaded/replaced ",
        ["个平台表"] = " platform tables", ["本地目录："] = "Local folder: ",
        ["请先在顶部“平台”列表中选择一个明确的平台，不能选择“自动识别”。"] = "Select a specific platform in the Platform list above. Auto Detect cannot be used here.",
        ["当前列表中的"] = "The current list contains ", ["个游戏已经全部属于"] = " games, all already assigned to ",
        ["，无需修改。"] = "; no changes are needed.", ["确定将当前列表中的全部"] = "Are you sure you want to assign all ",
        ["个游戏统一设置为："] = " games to the following platform:", ["其中"] = "Among them, ",
        ["个游戏的平台将发生变化。"] = " games will have their platform changed.",
        ["有"] = "There are ", ["条记录已有 ScreenScraper 匹配信息，平台变更后将清除其游戏 ID 和系统 ID，需要重新刮削。"] = " records with ScreenScraper matches. Changing the platform will clear their game IDs and system IDs, so they must be scraped again.",
        ["ROM 文件不会改变。"] = "ROM files will not be changed.",
        ["已将"] = "Updated ", ["个游戏统一设置为"] = " games to platform ",
        ["请保存 gamelist.xml 以保留修改。"] = "Save gamelist.xml to keep these changes.",
        ["请选择 ROM 目录并扫描，或载入游戏列表。"] = "Select and scan a ROM folder, or load a game list.",
        ["即将依次刮削"] = "About to scrape ", ["个尚未匹配的游戏。"] = " unmatched games in sequence.",
        ["已匹配的游戏将跳过；每个平台只解析一次系统 ID；请求之间会加入间隔。"] = "Already matched games will be skipped. Each platform system ID is resolved once, with a delay between requests.",
        ["如果 ScreenScraper 返回频率或每日额度限制（HTTP 429/430/431），任务会立即停止，避免继续消耗额度。"] = "If ScreenScraper rate or daily quota limits (HTTP 429/430/431) are reached, the task stops immediately to avoid consuming more quota.",
         
        ["请先在 ROM 文件列表中勾选一个或多个游戏。"] = "Select one or more games in the ROM file list first.",
        ["尚未完成 API 接入，当前不能用于刮削。"] = "API integration is not complete, so this source cannot be used for scraping yet.",
        ["尚未启用。请先在“资料来源”页面勾选该来源，再执行刮削。"] = " is not enabled. Enable this source on the Metadata Sources page before scraping.",
        ["准备刮削"] = "Preparing to scrape ", ["个选中游戏…"] = " selected games…",
        ["正在刮削所选游戏："] = "Scraping selected games: ", ["匹配及媒体处理成功："] = "Scraping and media processing succeeded: ",
        ["所选游戏刮削完成。"] = "Scraping selected games completed.",
        ["正在刮削 ScreenScraper 游戏资料…"] = "Scraping ScreenScraper game metadata…",
        ["ROM 精确匹配未命中，正在按名称搜索："] = "Exact ROM match not found. Searching by name: ",
        ["ROM 精确匹配和名称搜索均未找到结果。"] = "No results found by exact ROM match or name search.",
        ["请确认平台及 ROM 文件名。"] = "Check the platform and ROM filename.",
        ["已取消名称匹配选择"] = "Name-match selection cancelled",
        ["ScreenScraper 资料及所选媒体处理完成"] = "ScreenScraper metadata and selected media processing completed",
        ["已匹配："] = "Matched: ", ["ScreenScraper 游戏 ID："] = "ScreenScraper Game ID: ",
        ["当前工作列表为："] = "Current working list:", ["即将切换到"] = "Switching to ",
        ["独立资料列表："] = " separate metadata list:", ["是否先保存当前列表？"] = "Save the current list first?",
        ["已切换到"] = "Switched to ", ["独立资料列表：载入"] = " separate metadata list: loaded ",
        ["条游戏记录。"] = " game entries.", ["尚无现有 gamelist.xml，将从 ROM 基础信息开始刮削。"] = "No gamelist.xml exists yet. Scraping will start from basic ROM information.",
        ["正在使用"] = "Scraping with ", ["刮削"] = "Scraping",
        ["批量媒体下载结束。"] = "Batch media download finished.",
        ["下载完成："] = "Downloaded: ", ["跳过："] = "Skipped: ", ["详细信息："] = "Details: ",
        ["请保存 gamelist.xml 以保留下载后的媒体路径。"] = "Save gamelist.xml to keep the downloaded media paths.",
         
        ["已复制 ROM 完整路径"] = "Full ROM path copied",
        ["确定从当前游戏列表中移除"] = "Remove this entry from the current game list",
        ["只移除资料管理器中的记录，不会删除 ROM 文件。"] = "Only the entry will be removed from GMM. The ROM file will not be deleted.",
        ["ROM 文件不存在"] = "ROM file does not exist", ["文件不存在"] = "File Not Found",
        ["找不到 ROM 所在文件夹。"] = "The ROM folder could not be found.", ["文件夹不存在"] = "Folder Not Found",
        ["当前列表中的游戏都已有 ScreenScraper 匹配信息。"] = "All games in the current list already have ScreenScraper matches.",
        ["以下游戏的平台尚未明确识别，批量刮削不会猜测平台 ID："] = "The platforms for the following games are unknown. Batch scraping will not guess platform IDs:",
        ["存在未识别平台"] = "Unknown Platforms Found",
        ["ScreenScraper 批量刮削"] = "ScreenScraper Batch Scraping",
        ["ScreenScraper 批量刮削完成：匹配"] = "ScreenScraper batch scraping completed: matched ",
        ["成功匹配："] = "Matched successfully: ", ["未找到："] = "Not found: ",
        ["已处理："] = "Processed: ", ["已处理"] = "Processed",

        ["将为"] = "Will download ", ["个已匹配游戏下载"] = " matched games, downloading ",
        ["种媒体，最多执行"] = " media types, with up to ", ["项下载。"] = " download operations.",
        ["任务会逐项执行，已存在的文件默认跳过；可在媒体选择窗口勾选覆盖。遇到 API 配额限制会自动停止。"] = "Downloads run one by one. Existing files are skipped by default; select overwrite in the media dialog to replace them. The task stops automatically if API quota limits are reached.",
        ["批量下载游戏媒体"] = "Batch Download Game Media",
        ["正在准备批量媒体下载…"] = "Preparing batch media download…",
        ["正在下载媒体"] = "Downloading media",
        ["该游戏没有此类媒体。"] = "This game has no media of this type.",
        ["用户已手动停止批量媒体下载；已完成的文件和路径会保留。"] = "Batch media download was stopped by the user. Completed files and paths are retained.",

        ["下载完成"] = "Download Completed", ["跳过"] = "Skipped", ["失败/无媒体："] = "Failed/no media: ",
        ["正在准备媒体下载…"] = "Preparing media download…",
        ["该游戏尚未完成 ScreenScraper 精确匹配。请先使用“刮削所选游戏”获取游戏 ID。"] = "This game has not been matched by ScreenScraper. Use Scrape Selected Games to obtain its game ID first.",
        ["本地媒体已存在，已跳过。"] = "Local media already exists; skipped.",
        ["媒体下载完成"] = "Media download completed", ["无法打开默认浏览器："] = "Could not open the default browser: ",
        ["搜索中文名"] = "Search Chinese Name", ["搜索"] = "Search",
        ["已在默认浏览器搜索游戏中文名称："] = "Searched for the Chinese game name in the default browser: ",
        ["正在开发中。"] = " is under development.", 
        ["简体中文"] = "Simplified Chinese", ["繁體中文（台灣）"] = "Traditional Chinese (Taiwan)",
        ["日本語"] = "Japanese", ["한국어"] = "Korean",
        ["平台"] = "Platform", ["无"] = "None", ["尚未载入 gamelist.xml"] = "No gamelist.xml loaded",
        ["中文化平台："] = "Localization platform: ",
        ["正在终止刮削…"] = "Stopping scraping…", ["正在终止翻译…"] = "Stopping translation…",
        ["收到终止刮削请求，正在停止当前游戏及其媒体处理…"] = "Stop request received. Stopping the current game and its media processing…",
        ["收到终止翻译请求，正在取消当前 Gemini 翻译任务…"] = "Stop request received. Cancelling the current Gemini translation task…",
        ["简介翻译完成。"] = "Description translation completed.", ["翻译已终止"] = "Translation stopped",
        ["中文化完成"] = "Localization completed",
        ["游戏基本资料（名称、简介、开发商、发行商、日期、类型、评分等）"] = "Game Metadata (title, description, developer, publisher, release date, genre, rating, etc.)",
        ["游戏封面"] = "Box Art",
        ["游戏预览视频"] = "Video Preview",
        ["游戏手册"] = "Manual",
        ["个人 ScreenScraper 会员账号和密码为可选项；留空也可使用基础刮削功能。强烈建议注册免费账号，注册用户每天有 20,000 次请求额度。"] = "A personal ScreenScraper account is optional; basic scraping can be used without one. Registering a free account is strongly recommended. Registered users receive 20,000 requests per day.",
        
        ["选择一个资料来源，配置其 API 凭据及实际支持的资料类型；刮削来源在“游戏刮削”页面选择。"] = "Select a metadata provider to configure its API credentials and supported categories. Choose the scraping provider on the Metadata Scraping page.",
        ["资料来源凭据与支持的资料类别偏好已保存；媒体输出目录固定为 GameData。"] = "Provider credentials and supported category preferences have been saved. Media output is stored in GameData.",
        ["关于 Game Metadata Manager"] = "About Game Metadata Manager",
         
         ["（不可用）"] = "(Unavailable)",
        ["界面语言将在下次启动时生效。"] = "The interface language will take effect the next time GMM starts.",
        ["设置文件："] = "Settings file: ", ["已保存的上次游戏目录："] = "Previously saved game folder: ", ["（空）"] = "(empty)",
        ["ScreenScraper 个人账号和密码必须同时填写；如无会员账号，请将两项都留空。"] = "Enter both your ScreenScraper username and password, or leave both blank if you do not have an account.",
        ["当前文件："] = "Current file: ", ["载入平台 gamelist.xml 失败"] = "Failed to load platform gamelist.xml",
        ["载入中文化 gamelist.xml 失败："] = "Failed to load the gamelist.xml for localization: ",
        ["当前游戏列表没有可翻译的简介内容。请先从资料来源获取游戏资料。"] = "The current game list contains no descriptions to translate. Retrieve game metadata from a provider first.",
        ["中文化保存：目标文件原先不存在，已新建 gamelist.xml。"] = "Localization saved: the target file did not exist, so a new gamelist.xml was created.",
        ["中文化后保存 gamelist.xml 失败："] = "Failed to save gamelist.xml after localization: ",
        ["适配 ES-DE 简介显示"] = "Adapt Descriptions for ES-DE", ["简介已符合适配规则"] = "Descriptions already meet the adaptation rules",
        ["ES-DE 简介适配失败："] = "ES-DE description adaptation failed: ", ["简介无需还原"] = "No descriptions need to be restored",
        ["ES-DE 简介适配还原失败："] = "Failed to restore ES-DE description formatting: ", ["RomNameCN 更新失败："] = "RomNameCN update failed: ",
        ["请先选择 ROM 目录并扫描，或载入游戏列表。"] = "Select and scan a ROM folder, or load a game list first.",
        ["是否保存平台 gamelist.xml"] = "Save the platform gamelist.xml?", ["刮削后保存 gamelist.xml 失败："] = "Failed to save gamelist.xml after scraping: ",
        ["请先扫描 ROM 目录。"] = "Scan a ROM folder first.", ["找不到 ROM 文件："] = "ROM file not found: ",
        ["移除游戏记录"] = "Remove Game Entry", ["已从列表移除："] = "Removed from the list: ", ["（ROM 文件未删除）"] = "(ROM file was not deleted)",
        ["网络设置"] = "Network Settings", ["国家/地区版本"] = "Region", ["语言版本"] = "Language", ["玩家人数"] = "Players",
        ["主窗口 Shown 事件触发，开始加载设置。"] = "Main window shown; loading settings.",
        ["设置加载及启动时初始化完成。"] = "Settings loaded and startup initialization completed.",
        ["主窗口启动初始化失败（LoadSettingsAsync）。"] = "Main window initialization failed during LoadSettingsAsync.",
        ["自动下载并使用 RomNameCN 平台 CSV 对照表。\\r\\n\\r\\n"] = "Automatically download and use RomNameCN platform CSV lookup tables.\\r\\n\\r\\n",
        ["软件简介\\r\\n"] = "About the Software\\r\\n",
        ["Game Metadata Manager（GMM）是一款面向 Windows x64 的免费开源游戏资料管理工具。\\r\\n"] = "Game Metadata Manager (GMM) is a free and open-source game metadata manager for Windows x64.\\r\\n",
        ["以及网络代理和本地资料管理功能。\\r\\n\\r\\n"] = "It also provides network proxy and local metadata-management features.\\r\\n\\r\\n",
        ["版本：v1.0.0\\r\\n\\r\\n"] = "Version: v1.0.0\\r\\n\\r\\n",
        ["作者信息\\r\\n"] = "Author\\r\\n",
        ["作者 / 项目维护者：chaosxplay\\r\\n"] = "Author / Project Maintainer: chaosxplay\\r\\n",
        ["项目：Game Metadata Manager（GMM）\\r\\n\\r\\n"] = "Project: Game Metadata Manager (GMM)\\r\\n\\r\\n",
        ["版权与许可\\r\\n"] = "Copyright & License\\r\\n",
        ["Copyright © 2026 chaosxplay。GMM 按 GNU General Public License v3.0（GPL-3.0）发布。"] = "Copyright © 2026 chaosxplay. GMM is distributed under the GNU General Public License v3.0 (GPL-3.0).",
        ["用户可依照该许可证的条款使用、研究、修改和再分发本软件。\\r\\n"] = "You may use, study, modify, and redistribute this software under the terms of that license.\\r\\n",
        ["Skyscraper — 原始作者 Lars Muldjord；当前源代码由 Gemba 维护；感谢 Skyscraper 项目贡献者（github.com/Gemba/Skyscraper）"] = "Skyscraper — Originally created by Lars Muldjord; currently maintained by Gemba. Thanks to all Skyscraper contributors (github.com/Gemba/Skyscraper).",
        ["ES-DE 游戏列表 (gamelist.xml)|gamelist.xml;*.xml|XML 文件 (*.xml)|*.xml"] = "ES-DE Game List (gamelist.xml)|gamelist.xml;*.xml|XML Files (*.xml)|*.xml",
        ["ES-DE 游戏列表 (gamelist.xml)|gamelist.xml|XML 文件 (*.xml)|*.xml"] = "ES-DE Game List (gamelist.xml)|gamelist.xml|XML Files (*.xml)|*.xml",
        ["\\r\\n\\r\\n失败项目：\\r\\n"] = "\\r\\n\\r\\nFailed items:\\r\\n",
        ["\\r\\n\\r\\n是否现在保存 gamelist.xml？"] = "\\r\\n\\r\\nSave gamelist.xml now?",
        ["此操作将处理当前 gamelist.xml 中所有游戏的 <desc> 简介：\\r\\n"] = "This operation will process the <desc> descriptions of all games in the current gamelist.xml:\\r\\n",
        ["• 在连续中文字符之间加入零宽换行点；\\r\\n"] = "• Insert zero-width break opportunities between consecutive Chinese characters;\\r\\n",
        ["• 使用零宽连线符保护中英文标点，减少标点落在行首或行尾；\\r\\n\\r\\n"] = "• Use zero-width joiners to protect punctuation and reduce punctuation at line starts or ends;\\r\\n\\r\\n",
        ["不会改变可见文字。原文件会先自动备份，是否继续？\\r\\n\\r\\n"] = "Visible text will not change. The original file will be backed up first. Continue?\\r\\n\\r\\n",
        ["注意：适配后再编辑会在简介编辑区看到多个方格，严重影响手动编辑，建议在最后复制到 ES-DE 软件中之前再做本操作。\\r\\n\\r\\n"] = "Note: Editing after adaptation may show placeholder boxes in the description editor. Apply this only before copying the final list into ES-DE.\\r\\n\\r\\n",
        ["此操作将移除当前 gamelist.xml 中所有游戏简介里的 ES-DE 显示适配字符，恢复便于手动编辑的普通文本。\\r\\n\\r\\n"] = "This removes ES-DE display-adaptation characters from all game descriptions in the current gamelist.xml and restores plain text for editing.\\r\\n\\r\\n",
        ["原文件会先自动备份，不会改变可见文字。是否继续？\\r\\n\\r\\n"] = "The original file will be backed up first. Visible text will not change. Continue?\\r\\n\\r\\n",
        ["\\r\\n\\r\\nROM 文件不会改变。"] = "\\r\\n\\r\\nROM files will not be changed.",
        ["无需刮削"] = "No scraping required",
        ["资料来源不可用"] = "Metadata source unavailable",
        ["ScreenScraper 批量刮削结果"] = "ScreenScraper Batch Scraping Results",
        ["正在准备 ScreenScraper 批量刮削…"] = "Preparing ScreenScraper batch scraping…",
        ["未填写 ScreenScraper 个人账号：跳过个人配额读取，使用 GMM Developer 凭据并按保守频率进行单线程刮削。"] = "No personal ScreenScraper account was entered. Personal quota checks are skipped; GMM developer credentials are used with conservative single-threaded request pacing.",
        ["用户已手动停止批量刮削；已完成的匹配结果会保留。"] = "Batch scraping was stopped by the user. Completed matches are retained.",
        ["批量刮削任务未能继续："] = "Batch scraping could not continue: ",
        ["批量媒体任务未能继续："] = "Batch media task could not continue: ",
        ["资料已修改（请保存 gamelist.xml 以导出修改）"] = "Metadata has changed (save gamelist.xml to export the changes)",
        ["请先输入游戏名称。"] = "Enter a game title first.",
        ["中文名稱"] = "Chinese title",
        ["日本語名"] = "Japanese title",
        ["中文名"] = "Chinese title",
        ["游戏基本资料"] = "Game Metadata",
        ["未在本地找到该 ROM 的游戏资料或媒体文件。完成刮削并保存 gamelist.xml 后会自动显示。"] = "No local metadata or media was found for this ROM. It will appear automatically after scraping and saving gamelist.xml.",
        ["扫描媒体目录失败："] = "Failed to scan media folder: ",
        ["其他资料来源"] = "Other Metadata Sources",
        ["已使用系统默认图片查看器打开原图："] = "Opened the original image with the system default image viewer: ",
        ["无法打开原图"] = "Unable to Open Original Image",
        ["图片无法预览"] = "Image Preview Unavailable",
        ["WebView2：视频预览已就绪。"] = "WebView2: video preview is ready.",
        ["WebView2 视频播放器初始化失败。请确认已安装 Microsoft Edge WebView2 Runtime。\\r\\n\\r\\n"] = "WebView2 video player initialization failed. Make sure Microsoft Edge WebView2 Runtime is installed.\\r\\n\\r\\n",
        ["视频播放初始化失败"] = "Video Initialization Failed",
        ["无法打开 PDF 游戏手册"] = "Unable to Open PDF Game Manual",
        ["📄 打开资料"] = "📄 Open Media",
        ["无法打开资料"] = "Unable to Open Media",
        ["FanArt 背景图"] = "Fan Art Background",
        ["视频"] = "Video",
        ["Bezel 模拟边框"] = "Bezel",
        ["Banner 标志"] = "Banner Logo",
        ["Metadata DB 路径"] = "Metadata DB Path",
        ["双击选择 LaunchBox\\\\Metadata\\\\LaunchBox.Metadata.db"] = "Double-click to select LaunchBox\\\\Metadata\\\\LaunchBox.Metadata.db",
        ["选择 LaunchBox Metadata 数据库"] = "Select LaunchBox Metadata Database",
        ["无需 API Key。直接从 libretro-thumbnails 官方 GitHub 仓库按平台和 ROM 文件名查找 PNG。"] = "No API key required. Looks up PNG artwork by platform and ROM filename in the official libretro-thumbnails GitHub repository.",
        ["无需 API Key。支持 NDS、3DS、Wii 和 GameCube；从 ROM 头部读取 Game Code / Disc ID 后精确查找官方封面。Wii U、Switch 正在评估可靠的 Title ID 读取方式。"] = "No API key required. Supports NDS, 3DS, Wii, and GameCube by reading Game Code / Disc ID from ROM headers. A reliable Title ID lookup for Wii U and Switch is still being evaluated.",
        ["无需账号或 API Key。首次使用时自动下载 LaunchBox 官方 Metadata.zip 并缓存数据库（下载量可能超过 100 MB）；也可双击输入框选择本机 LaunchBox.Metadata.db。"] = "No account or API key required. On first use, GMM downloads the official LaunchBox Metadata.zip and caches its database (the download may exceed 100 MB). You can also double-click the field to select a local LaunchBox.Metadata.db.",
        ["无需 API Key。通过 GOG 商店目录搜索游戏并读取公开商品资料和图片；GOG 未提供面向第三方的正式公开刮削 API，接口可能调整。"] = "No API key required. Searches the GOG store catalogue for product metadata and artwork. GOG does not provide an official public scraping API for third parties, and this interface may change.",
        ["无需 API Key。使用 Valve Steam 商店搜索与 appdetails 接口读取 PC 游戏资料、封面和截图；不是 SteamDB 网页爬取。"] = "No API key required. Uses Valve Steam Store search and appdetails interfaces for PC game metadata, covers, and screenshots. It does not scrape SteamDB.",
        ["需要免费的 SteamGridDB API Key。提供 Grid 封面、Hero 背景、Logo 和 Icon 等社区图片；不提供完整游戏文字资料。"] = "A free SteamGridDB API key is required. Provides community artwork such as Grid covers, Hero backgrounds, logos, and icons; it does not provide full text metadata.",
        ["HFSDB 尚未接入实际查询和媒体下载功能。"] = "HFSDB lookup and media download features are not yet integrated.",
        ["libretro-thumbnails 官方 GitHub Raw 服务连接成功。"] = "Connected successfully to the official libretro-thumbnails GitHub Raw service.",
        ["LaunchBox Metadata 数据库可读取。\\r\\n"] = "The LaunchBox Metadata database is readable.\\r\\n",
        ["GOG 商店目录连接成功。"] = "Connected successfully to the GOG Store catalogue.",
        ["Steam 商店搜索接口连接成功。"] = "Connected successfully to the Steam Store search interface.",
        ["请先填写 SteamGridDB API Key。"] = "Enter your SteamGridDB API key first.",
        ["SteamGridDB API Key 有效，接口连接成功。"] = "The SteamGridDB API key is valid and the API connection succeeded.",
        ["GameTDB 数据库连接成功。"] = "Connected successfully to GameTDB.",
        ["连接测试"] = "Connection Test",
        ["连接测试失败"] = "Connection Test Failed",
        
        
        
        ["以下游戏的平台尚未明确识别，批量刮削不会猜测平台 ID：\\r\\n"] = "The platforms for the following games have not been identified. Batch scraping will not guess platform IDs:\\r\\n",
        ["\\r\\n\\r\\n请在“游戏选择”页的目录平台输入框中填写该目录对应的平台名称，再重新刮削。"] = "\\r\\n\\r\\nEnter the correct platform for this folder in the Platform field on the Metadata Scraping page, then scrape again.",
        ["已匹配的游戏将跳过；每个平台只解析一次系统 ID；请求之间会加入间隔。\\r\\n\\r\\n"] = "Already matched games will be skipped. Each platform system ID is resolved once, with a delay between requests.\\r\\n\\r\\n",
        ["如果 ScreenScraper 返回频率或每日额度限制（HTTP 429/430/431），任务会立即停止，避免继续消耗额度。\\r\\n\\r\\n是否继续？"] = "If ScreenScraper reports a rate or daily quota limit (HTTP 429/430/431), the task stops immediately to avoid further quota usage.\\r\\n\\r\\nContinue?",
        ["未填写 ScreenScraper 个人账号：跳过个人配额读取，媒体下载使用单线程和保守请求频率。"] = "No personal ScreenScraper account was entered. Personal quota checks are skipped; media downloads use a single thread and conservative request pacing.",
        ["\\r\\n\\r\\n已检测到 ScreenScraper 配额或频率限制，任务已提前停止。"] = "\\r\\n\\r\\nA ScreenScraper quota or rate limit was detected. The task was stopped early.",
        ["\\r\\n\\r\\n请保存 gamelist.xml 以保留匹配资料和游戏 ID。"] = "\\r\\n\\r\\nSave gamelist.xml to keep the matched metadata and game IDs.",
        ["MobyGames 按 Skyscraper 的策略，每批最多处理 35 个 ROM。\\r\\n\\r\\n"] = "Following Skyscraper's strategy, MobyGames processes up to 35 ROMs per batch.\\r\\n\\r\\n",
        ["其余游戏可在下一批中继续刮削。"] = "The remaining games can be scraped in the next batch.",
        ["MobyGames 批次数量限制"] = "MobyGames Batch Limit",
        ["额度"] = "Quota",
        ["频率限制"] = "Rate Limit",
        ["请求过于频繁"] = "Too Many Requests",
        ["批量任务："] = "Batch task: ",
        ["多选刮削任务失败："] = "Multi-selection scraping failed: ",
        ["ScreenScraper 已停止"] = "ScreenScraper stopped",
        ["多选刮削结果"] = "Multi-selection Scraping Results",
        ["ScreenScraper 未找到匹配游戏"] = "ScreenScraper found no matching game",
        ["ScreenScraper 刮削失败"] = "ScreenScraper scraping failed",
        ["切换资料来源"] = "Switch Metadata Source",
        ["切换资料来源前已保存当前 gamelist.xml："] = "The current gamelist.xml was saved before switching metadata sources: ",
        ["SteamGridDB 需要 API Key。请先在「资料来源」页面填写 API Key，再开始刮削。"] = "SteamGridDB requires an API key. Enter it on the Metadata Sources page before scraping.",
        ["SteamGridDB 尚未配置"] = "SteamGridDB Not Configured",
        ["正在准备 LaunchBox 本地资料索引（首次运行需要下载并导入 XML）…"] = "Preparing the local LaunchBox metadata index (the XML package must be downloaded and imported on first run)…",
        ["LaunchBox 本地资料索引已就绪："] = "The local LaunchBox metadata index is ready: ",
        ["任务初始化失败："] = "Task initialization failed: ",
        ["\\r\\n\\r\\n详情：\\r\\n"] = "\\r\\n\\r\\nDetails:\\r\\n",
        ["任务会逐项执行，已存在的文件默认跳过；可在媒体选择窗口勾选覆盖。遇到 API 配额限制会自动停止。\\r\\n\\r\\n是否继续？"] = "Tasks run one item at a time. Existing files are skipped by default; select overwrite in the media dialog to replace them. Processing stops automatically if an API quota limit is reached.\\r\\n\\r\\nContinue?",
        ["\\r\\n\\r\\n详细信息：\\r\\n"] = "\\r\\n\\r\\nDetails:\\r\\n",
        ["\\r\\n\\r\\n请保存 gamelist.xml 以保留下载后的媒体路径。"] = "\\r\\n\\r\\nSave gamelist.xml to retain the downloaded media paths.",
        ["已在默认浏览器搜索游戏名称（"] = "Searched for the game title in the default browser (",
        ["释放 WebView2 播放器时发生错误："] = "Error while disposing the WebView2 player: ",
        ["游戏记录：扫描 ROM 目录后显示\\r\\n中文名称表：RomNameCN\\\\<平台 ID>.csv（例如 3ds.csv）\\r\\n导入和导出：保存到 GameData\\\\<平台>\\\\gamelist.xml\\r\\n提示：修改后请保存 gamelist.xml，才能写回 ES-DE 数据。"] = "Game entries: shown after scanning a ROM folder\\r\\nChinese title table: RomNameCN\\\\<platform ID>.csv (e.g. 3ds.csv)\\r\\nImport/export: saved to GameData\\\\<platform>\\\\gamelist.xml\\r\\nTip: Save gamelist.xml after editing to apply changes in ES-DE.",
        ["确定从当前游戏列表中移除“"] = "Remove this entry from the current game list: “",
        ["”吗？\\r\\n\\r\\n只移除资料管理器中的记录，不会删除 ROM 文件。"] = "”?\\r\\n\\r\\nOnly the entry will be removed from GMM. The ROM file will not be deleted.",
        ["：ROM 精确匹配未找到结果；请单独刮削以使用名称候选匹配。"] = ": no exact ROM match was found. Scrape this game individually to use title-based candidate matching.",
        [" 刮削结果"] = " Scraping Results",
        ["\\r\\n\\r\\n已检测到 ScreenScraper 频率或每日额度限制，任务已提前停止。"] = "\\r\\n\\r\\nA ScreenScraper rate or daily quota limit was detected. The task was stopped early.",
        ["WebView2 视频初始化失败："] = "WebView2 video initialization failed: ",
        ["LaunchBox Metadata 数据库|LaunchBox.Metadata.db;*.db|SQLite 数据库|*.db|所有文件|*.*"] = "LaunchBox Metadata Database|LaunchBox.Metadata.db;*.db|SQLite Database|*.db|All Files|*.*",
        ["Arcade Database 维护者要求软件作者在使用前先联系维护者。\\r\\n\\r\\n你是否已经通过 arcadedatabase@gmail.com 联系并告知 GMM 将使用该服务？"] = "The Arcade Database maintainer asks software authors to make contact before using the service.\\r\\n\\r\\nHave you contacted arcadedatabase@gmail.com and informed them that GMM will use this service?",
        ["请先联系 Arcade Database 维护者，再测试或使用该资料来源。"] = "Please contact the Arcade Database maintainer before testing or using this provider.",
        ["ArcadeDB 服务连接成功，但未返回 pacman 测试记录。"] = "Connected to ArcadeDB, but no test record was returned for pacman.",
        ["ArcadeDB 连接成功，已取得 pacman 测试记录。"] = "Connected to ArcadeDB and retrieved the pacman test record.",
        ["WebView2 视频播放器初始化失败。请确认已安装 Microsoft Edge WebView2 Runtime。\\\\r\\\\n\\\\r\\\\n"] = "WebView2 video player initialization failed. Make sure Microsoft Edge WebView2 Runtime is installed.\\\\r\\\\n\\\\r\\\\n",
        ["代理服务器 IP 或域名"] = "Proxy server IP or hostname", ["端口"] = "Port"
    };

    public static string Display(string? value)
    {
        if (string.IsNullOrEmpty(value)) return value ?? string.Empty;
        if (string.Equals(CultureInfo.CurrentUICulture.Name, "en", StringComparison.OrdinalIgnoreCase) ||
            CultureInfo.CurrentUICulture.Name.StartsWith("en-", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var pair in English.OrderByDescending(pair => pair.Key.Length))
                value = value.Replace(pair.Key, pair.Value, StringComparison.Ordinal);
            return value;
        }
        if (!string.Equals(CultureInfo.CurrentUICulture.Name, "zh-TW", StringComparison.OrdinalIgnoreCase) ||
            !value.Any(ch => ch is >= '\u3400' and <= '\u9fff'))
            return value;
        try
        {
            var required = LCMapStringEx("zh-TW", LCMAP_TRADITIONAL_CHINESE,
                value, value.Length, null, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            if (required <= 0) return value;
            var output = new StringBuilder(required);
            var written = LCMapStringEx("zh-TW", LCMAP_TRADITIONAL_CHINESE,
                value, value.Length, output, output.Capacity,
                IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            return written > 0 ? output.ToString(0, written) : value;
        }
        catch (DllNotFoundException) { return value; }
        catch (EntryPointNotFoundException) { return value; }
    }

    public static void ApplyLanguage(Control root)
    {
        if (root is not ComboBox)
            root.Text = Display(root.Text);
        if (root is TextBox textBox)
            textBox.PlaceholderText = Display(textBox.PlaceholderText);
        if (root is ListView listView)
            foreach (ColumnHeader column in listView.Columns)
                column.Text = Display(column.Text);
        if (root.ContextMenuStrip is not null)
            ApplyLanguage(root.ContextMenuStrip);
        if (root is ToolStrip toolStrip)
            foreach (ToolStripItem item in toolStrip.Items)
                ApplyLanguage(item);
        foreach (Control child in root.Controls)
            ApplyLanguage(child);
    }

    private static void ApplyLanguage(ToolStripItem item)
    {
        item.Text = Display(item.Text);
        if (item is ToolStripDropDownItem dropDown)
            foreach (ToolStripItem child in dropDown.DropDownItems)
                ApplyLanguage(child);
    }

    public static void ApplyTraditional(Control root) => ApplyLanguage(root);


}
