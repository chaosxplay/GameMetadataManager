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

    public static string Get(string key)
    {
        var value = Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;
        // Language names are intentionally displayed in their own native scripts,
        // regardless of the currently selected UI language.
        if (key is "Language_Simplified" or "Language_TraditionalTaiwan" or "Language_English")
            return value;
        return CultureInfo.CurrentUICulture.Name.Equals("zh-TW", StringComparison.OrdinalIgnoreCase)
            ? ToTraditionalChinese(value)
            : value;
    }

    public static string Format(string key, params object?[] args) =>
        string.Format(CultureInfo.CurrentUICulture, Get(key), args);

    // Use only for matching provider/source payload text whose language is not controlled by GMM.
    public static string GetInvariant(string key) =>
        Resources.GetString(key, CultureInfo.GetCultureInfo("zh-CN")) ?? key;

    public static string FormatInvariant(string key, params object?[] args) =>
        string.Format(CultureInfo.InvariantCulture, GetInvariant(key), args);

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

    private static readonly Lazy<IReadOnlyDictionary<string, string>> LegacyMap =
        new(LoadLegacyMap);

    private static readonly Lazy<IReadOnlyList<KeyValuePair<string, string>>> EnglishLegacyTranslations =
        new(() => LegacyMap.Value
            .Select(pair => new KeyValuePair<string, string>(
                pair.Key,
                Resources.GetString(pair.Value, CultureInfo.GetCultureInfo("en")) ?? string.Empty))
            .Where(pair => !string.IsNullOrEmpty(pair.Value))
            .OrderByDescending(pair => pair.Key.Length)
            .ToArray());

    private static IReadOnlyDictionary<string, string> LoadLegacyMap()
    {
        using var stream = typeof(UiText).Assembly.GetManifestResourceStream(
            "GameMetadataManager.Localization.legacy-map.json")
            ?? throw new InvalidOperationException("The embedded localization map is missing.");
        return System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(stream)
            ?? throw new InvalidOperationException("The embedded localization map is invalid.");
    }

    public static string Display(string? value)
    {
        if (string.IsNullOrEmpty(value)) return value ?? string.Empty;
        if (string.Equals(CultureInfo.CurrentUICulture.Name, "en", StringComparison.OrdinalIgnoreCase) ||
            CultureInfo.CurrentUICulture.Name.StartsWith("en-", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var pair in EnglishLegacyTranslations.Value)
                value = value.Replace(pair.Key, pair.Value, StringComparison.Ordinal);
            return value;
        }
        if (!string.Equals(CultureInfo.CurrentUICulture.Name, "zh-TW", StringComparison.OrdinalIgnoreCase))
            return value;
        return ToTraditionalChinese(value);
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


    public static string Normalize(string? value)
    {
        if (string.IsNullOrEmpty(value)) return value ?? string.Empty;
        return CultureInfo.CurrentUICulture.Name.Equals("zh-TW", StringComparison.OrdinalIgnoreCase)
            ? ToTraditionalChinese(value)
            : value;
    }

    public static void ApplyLanguage(Control root)
    {
        if (root is not ComboBox)
            root.Text = Normalize(root.Text);
        if (root is TextBox textBox)
            textBox.PlaceholderText = Normalize(textBox.PlaceholderText);
        if (root is ListView listView)
            foreach (ColumnHeader column in listView.Columns)
                column.Text = Normalize(column.Text);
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
        item.Text = Normalize(item.Text);
        if (item is ToolStripDropDownItem dropDown)
            foreach (ToolStripItem child in dropDown.DropDownItems)
                ApplyLanguage(child);
    }

    public static void ApplyTraditional(Control root) => ApplyLanguage(root);
}
