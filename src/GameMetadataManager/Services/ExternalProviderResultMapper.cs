using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Converts provider-specific detail records into GMM's provider-neutral scrape result.
/// API requests, candidate selection, and provider orchestration remain with the caller.
/// </summary>
public static class ExternalProviderResultMapper
{
    public static ExternalScrapeResult FromPcStore(PcStoreGame detail)
    {
        ArgumentNullException.ThrowIfNull(detail);
        return new ExternalScrapeResult(
            detail.Id, detail.Name, detail.Description, detail.Developer, detail.Publisher,
            detail.ReleaseDate, detail.Genre, detail.Players, detail.Rating, detail.MediaUrls);
    }

    public static ExternalScrapeResult FromIgdb(IgdbGame detail)
    {
        ArgumentNullException.ThrowIfNull(detail);
        return new ExternalScrapeResult(
            detail.Id, detail.Name, FirstNonEmpty(detail.Summary, detail.Storyline),
            detail.Developers, detail.Publishers, detail.ReleaseDate, detail.Genres,
            "", detail.Rating, detail.MediaUrls);
    }

    public static ExternalScrapeResult FromMobyGames(
        MobyGamesGame detail, string releaseDate)
    {
        ArgumentNullException.ThrowIfNull(detail);
        return new ExternalScrapeResult(
            detail.Id, detail.Title, detail.Description, detail.Developer, detail.Publisher,
            releaseDate, detail.Genre, detail.Players, detail.Rating, detail.MediaUrls);
    }

    private static string FirstNonEmpty(params string[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? "";
}
