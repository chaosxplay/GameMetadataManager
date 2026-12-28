using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Maps artwork-only provider responses into provider-neutral scrape results.
/// Source-specific requests and candidate selection remain with the caller.
/// </summary>
public static class ArtworkSourceResultMapper
{
    public static ExternalScrapeResult FromSteamGridDb(
        GameMetadata original, string selectedName, IReadOnlyDictionary<string, string> media)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(media);
        return new ExternalScrapeResult(
            "steamgriddb:" + Path.GetFileNameWithoutExtension(original.FileName),
            selectedName, "", "", "", "", "", "", "", media);
    }

    public static ExternalScrapeResult FromGitHubRaw(
        GameMetadata original, IReadOnlyDictionary<string, string> media)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(media);
        return new ExternalScrapeResult(
            Path.GetFileNameWithoutExtension(original.FileName), original.Name,
            "", "", "", "", "", "", "", media);
    }

}
