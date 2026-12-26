using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Converts TheGamesDB details and artwork into GMM's provider-neutral scrape result.
/// Keeps TheGamesDB's image-type mapping and rating normalization in one place.
/// </summary>
public static class TheGamesDbResultMapper
{
    public static ExternalScrapeResult ToScrapeResult(
        TheGamesDbGame detail, IReadOnlyList<TheGamesDbImage> images)
    {
        ArgumentNullException.ThrowIfNull(detail);
        ArgumentNullException.ThrowIfNull(images);

        var description = string.IsNullOrWhiteSpace(detail.Overview)
            ? "" : detail.Overview + Environment.NewLine + Environment.NewLine + "Data from TheGamesDB.net.";

        return new ExternalScrapeResult(
            detail.Id, detail.Title, description,
            detail.DeveloperIds, detail.PublisherIds, detail.ReleaseDate, detail.GenreIds,
            detail.Players, NormalizeRating(detail.Rating), MapImages(images));
    }

    public static IReadOnlyDictionary<string, string> MapImages(
        IReadOnlyList<TheGamesDbImage> images)
    {
        ArgumentNullException.ThrowIfNull(images);
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var image in images)
        {
            var type = image.Type.ToLowerInvariant();
            var side = image.Side.ToLowerInvariant();
            var key = type switch
            {
                "boxart" when side is "" or "front" => "image",
                "screenshot" => "screenshot",
                "titlescreen" or "title screen" => "titlescreen",
                "clearlogo" or "logo" => "logo",
                "wheel" => "wheel",
                "marquee" => "marquee",
                "banner" => "banner",
                "fanart" => "fanart",
                _ => ""
            };
            if (key.Length > 0 && !result.ContainsKey(key))
                result[key] = image.Url;
        }
        return result;
    }

    private static string NormalizeRating(string value)
    {
        if (!double.TryParse(value, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var score) ||
            score < 0 || score > 100)
            return "";
        var normalized = score > 1 ? score / 100d : score;
        var rounded = Math.Round(normalized * 10, MidpointRounding.AwayFromZero);
        return (rounded / 10d).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
    }
}
