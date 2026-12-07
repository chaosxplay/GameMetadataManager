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
        ["游戏刮削"] = "Game Scraping", ["简介翻译"] = "Description Translation",
        ["列表编辑"] = "Game List", ["资料来源"] = "Metadata Sources", ["其他设置"] = "Settings",
        ["选择游戏目录、识别平台，并执行单个或批量刮削任务。"] = "Select a game folder, identify the platform, and scrape one or multiple games.",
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
        ["资料类别（仅对当前来源生效）"] = "Metadata Categories (For This Source Only)",
        ["各来源独立保存资料和媒体类别偏好；可在下方启用需要使用的刮削源。"] = "Metadata and media category preferences are saved separately for each source. Enable the sources you want to use.",
        ["当前来源凭据"] = "Credentials for Current Source",
        ["账号"] = "Username", ["密码"] = "Password", ["测试连接"] = "Test Connection",
        ["正在测试…"] = "Testing…", ["只需填写个人 ScreenScraper 账号和密码；开发者凭据由 GMM 发布版本提供。"] = "Enter your personal ScreenScraper username and password. Developer credentials are provided by the GMM release.",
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
        ["游戏说明书（PDF）"] = "Game Manual (PDF)", ["游戏简介"] = "Description",
        ["开发商"] = "Developer", ["发行商"] = "Publisher", ["发行日期"] = "Release Date",
        ["游戏类型"] = "Genre", ["评分（星级 0–5）"] = "Rating (0–5 Stars)",
        ["ROM 文件名"] = "ROM Filename", ["ROM 目录"] = "ROM Folder",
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
        ["自动下载并使用 RomNameCN 平台 CSV 对照表。"] = "Automatically download and use RomNameCN platform CSV lookup tables.",
        ["格式示例（首行是表头）：\\r\\n"] = "Format example (first row is the header):\\r\\n",
        ["选择需要中文化的 gamelist.xml"] = "Select the gamelist.xml to process",
        ["已载入 gamelist.xml："] = "Loaded gamelist.xml: ",
        ["载入完成"] = "Load Completed", ["载入 gamelist.xml 失败"] = "Failed to Load gamelist.xml",
        ["自动载入上次游戏目录："] = "Restored previous game folder: ",
        ["上次游戏目录不存在，等待选择新的目录。"] = "The previous game folder no longer exists. Select a new folder.",
        ["选择 ROM 目录："] = "Selected ROM folder: ", ["已手动指定目录平台："] = "Manually selected folder platform: ",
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
        ["需要指定游戏平台"] = "Platform Required", ["正在检查 RomNameCN 数据…"] = "Checking RomNameCN data…",
        ["RomNameCN：准备加载平台表："] = "RomNameCN: preparing platform tables: ",
        ["首次自动下载 RomNameCN 平台表："] = "First-time automatic download of RomNameCN platform tables: ",
        ["个"] = "", ["RomNameCN 已应用"] = "RomNameCN applied ",
        ["个中文名称（请保存 gamelist.xml）"] = " Chinese names (save gamelist.xml to keep the changes)",
        ["未识别平台（请在顶部选择平台）"] = "Unknown platform (select a platform above)",
        ["（RomNameCN 暂无对应数据表）"] = " (no RomNameCN table available for this platform)",
        ["中文名称匹配结果"] = "Chinese Name Matching Results", ["RomNameCN 中文名称应用失败"] = "Failed to Apply RomNameCN Chinese Names",
        ["RomNameCN 应用异常："] = "RomNameCN application error: ", ["选择需要中文化的 gamelist.xml"] = "Select a gamelist.xml to process",
        ["请输入 Gemini API Key。"] = "Enter your Gemini API key.", ["Gemini API 设置已保存（API Key 使用 Windows DPAPI 加密）。"] = "Gemini API settings saved (the API key is encrypted with Windows DPAPI).",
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
        ["检查了"] = "Checked ", ["条简介，没有发现需要清理的适配字符。"] = " descriptions; no adaptation characters were found.",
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
        ["批量刮削结果"] = "Batch Scraping Results", ["批量媒体下载结果"] = "Batch Media Download Results",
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
        ["游戏简介"] = "Description", ["评分（星级 0–5）"] = "Rating (0–5 Stars)",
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
        ["当前列表没有已匹配 ScreenScraper 游戏 ID 的记录。请先执行 ScreenScraper 刮削。"] = "No games in the current list have a ScreenScraper game ID. Scrape with ScreenScraper first.",
        ["将为"] = "Will download ", ["个已匹配游戏下载"] = " matched games, downloading ",
        ["种媒体，最多执行"] = " media types, with up to ", ["项下载。"] = " download operations.",
        ["任务会逐项执行，已存在的文件默认跳过；可在媒体选择窗口勾选覆盖。遇到 API 配额限制会自动停止。"] = "Downloads run one by one. Existing files are skipped by default; select overwrite in the media dialog to replace them. The task stops automatically if API quota limits are reached.",
        ["批量下载游戏媒体"] = "Batch Download Game Media",
        ["正在准备批量媒体下载…"] = "Preparing batch media download…",
        ["正在下载媒体"] = "Downloading media",
        ["该游戏没有此类媒体。"] = "This game has no media of this type.",
        ["用户已手动停止批量媒体下载；已完成的文件和路径会保留。"] = "Batch media download was stopped by the user. Completed files and paths are retained.",
        ["批量媒体下载结束。"] = "Batch media download finished.",
        ["下载完成"] = "Download Completed", ["跳过"] = "Skipped", ["失败/无媒体："] = "Failed/no media: ",
        ["正在准备媒体下载…"] = "Preparing media download…",
        ["该游戏尚未完成 ScreenScraper 精确匹配。请先使用“刮削所选游戏”获取游戏 ID。"] = "This game has not been matched by ScreenScraper. Use Scrape Selected Games to obtain its game ID first.",
        ["本地媒体已存在，已跳过。"] = "Local media already exists; skipped.",
        ["媒体下载完成"] = "Media download completed", ["无法打开默认浏览器："] = "Could not open the default browser: ",
        ["搜索中文名"] = "Search Chinese Name", ["搜索"] = "Search",
        ["已在默认浏览器搜索游戏中文名称："] = "Searched for the Chinese game name in the default browser: ",
        ["正在开发中。"] = " is under development.", ["提示"] = "Notice"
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

    public static void ApplyTraditional(Control root)
    {
        if (!string.Equals(CultureInfo.CurrentUICulture.Name, "zh-TW", StringComparison.OrdinalIgnoreCase))
            return;

        if (root is not ComboBox)
            root.Text = Display(root.Text);

        if (root is TextBox textBox)
            textBox.PlaceholderText = Display(textBox.PlaceholderText);

        if (root is ListView listView)
            foreach (ColumnHeader column in listView.Columns)
                column.Text = Display(column.Text);

        if (root.ContextMenuStrip is not null)
            ApplyTraditional(root.ContextMenuStrip);

        if (root is ToolStrip toolStrip)
            ApplyTraditional(toolStrip);

        foreach (Control child in root.Controls)
            ApplyTraditional(child);
    }

    private static void ApplyTraditional(ToolStrip strip)
    {
        foreach (ToolStripItem item in strip.Items)
            ApplyTraditionalItem(item);
    }

    private static void ApplyTraditionalItem(ToolStripItem item)
    {
        item.Text = Display(item.Text);
        if (item is ToolStripDropDownItem dropDown)
            foreach (ToolStripItem child in dropDown.DropDownItems)
                ApplyTraditionalItem(child);
    }
}
