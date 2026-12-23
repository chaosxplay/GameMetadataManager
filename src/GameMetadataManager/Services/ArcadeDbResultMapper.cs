using System.Text.RegularExpressions;

namespace GameMetadataManager.Services;

/// <summary>
/// Converts ArcadeDB's MAME-oriented result into the provider-neutral scrape model.
/// </summary>
public static class ArcadeDbResultMapper
{
    public static ExternalScrapeResult ToScrapeResult(ArcadeDbGame result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var description = CleanHistory(result.Description);
        if (!string.IsNullOrWhiteSpace(result.CopyrightNotice))
            description = string.IsNullOrWhiteSpace(description)
                ? result.CopyrightNotice
                : description + Environment.NewLine + Environment.NewLine + result.CopyrightNotice;
        if (!string.IsNullOrWhiteSpace(description))
            description += Environment.NewLine + Environment.NewLine +
                "Data from Arcade Database by motoschifo (adb.arcadeitalia.net).";

        var media = result.MediaUrls.ToDictionary(
            item => item.Key.Equals("cover", StringComparison.OrdinalIgnoreCase) ? "image" : item.Key,
            item => item.Value, StringComparer.OrdinalIgnoreCase);

        return new ExternalScrapeResult(
            result.RomSet, result.Title, description, "", result.Manufacturer,
            result.ReleaseYear, result.Genre.Replace(" / ", ", "),
            result.Players, result.Rating, media);
    }

    private static string CleanHistory(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var description = value;
        foreach (var marker in new[] { "- TECHNICAL", "- CONTRIBUTE" })
        {
            var index = description.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (index >= 0) description = description[..index];
        }
        description = Regex.Replace(
            description, @"^.+\\s\\d+\\syears ago.*$", "",
            RegexOptions.Multiline);
        description = Regex.Replace(
            description, @"^.+\\s\\([cC]\\).*\\d{2,4}.*$", "",
            RegexOptions.Multiline);
        return description.Trim();
    }
}
