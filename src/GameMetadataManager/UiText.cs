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
