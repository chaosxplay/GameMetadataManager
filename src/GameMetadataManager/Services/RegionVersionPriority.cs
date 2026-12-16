namespace GameMetadataManager.Services;

/// <summary>
/// Shared region/version ordering used by metadata and media matching.
/// The order is stored per metadata provider so each source can be tuned independently.
/// </summary>
public static class RegionVersionPriority
{
    public static readonly string[] DefaultOrder =
        ["mainland", "taiwan", "japan", "world", "usa", "other"];

    public static IReadOnlyList<string> GetOrder(AppSettings settings, string provider)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.SourceRegionPriorities.TryGetValue(provider, out var saved) || saved is null)
            return DefaultOrder;

        var result = saved.Where(DefaultOrder.Contains).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var item in DefaultOrder)
            if (!result.Contains(item, StringComparer.OrdinalIgnoreCase))
                result.Add(item);
        return result;
    }

    public static int GetRank(AppSettings settings, string provider, string? region)
    {
        var key = NormalizeRegion(region);
        var order = GetOrder(settings, provider);
        var index = Array.IndexOf(order.ToArray(), key);
        return index >= 0 ? index : order.Count;
    }

    public static string NormalizeRegion(string? region)
    {
        var value = (region ?? "").Trim().ToUpperInvariant();
        if (value.Length == 0) return "other";

        if (value is "CN" or "CHN" or "CHINA" or "MAINLAND" or "MAINLAND CHINA" ||
            value.Contains("中国大陆", StringComparison.Ordinal) ||
            value.Contains("大陆", StringComparison.Ordinal))
            return "mainland";

        if (value is "TW" or "TWN" or "TAIWAN" or "TAIWAN, CHINA" ||
            value.Contains("台湾", StringComparison.Ordinal) ||
            value.Contains("臺灣", StringComparison.Ordinal))
            return "taiwan";

        if (value is "JP" or "JPN" or "JAPAN" ||
            value.Contains("日本", StringComparison.Ordinal))
            return "japan";

        if (value is "WOR" or "WORLD" or "WORLDWIDE" or "GLOBAL" or "WW" ||
            value.Contains("世界", StringComparison.Ordinal) ||
            value.Contains("全球", StringComparison.Ordinal))
            return "world";

        if (value is "US" or "USA" or "U.S." or "UNITED STATES" or "AMERICA" ||
            value.Contains("美國", StringComparison.Ordinal) ||
            value.Contains("美国", StringComparison.Ordinal))
            return "usa";

        return "other";
    }
}
