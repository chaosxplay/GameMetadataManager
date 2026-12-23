using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>Maps LaunchBox detail records into the provider-neutral scrape result.</summary>
public static class LaunchBoxResultMapper
{
    public static ExternalScrapeResult ToScrapeResult(LaunchBoxGame detail)
    {
        ArgumentNullException.ThrowIfNull(detail);
        return new ExternalScrapeResult(
            detail.Id, detail.Name, detail.Description, detail.Developer, detail.Publisher,
            detail.ReleaseDate, detail.Genre, detail.Players, detail.Rating, detail.MediaUrls);
    }
}
