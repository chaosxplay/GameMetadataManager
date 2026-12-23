using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>Retrieves artwork-only metadata from GitHub Raw and GameTDB.</summary>
public sealed class ArtworkSourceLookupService
{
    public async Task<ExternalScrapeResult?> LookupAsync(
        string provider,
        GameMetadata original,
        AppSettings settings,
        HttpClient mediaHttp,
        Action<string> log,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(mediaHttp);
        ArgumentNullException.ThrowIfNull(log);

        if (provider.Equals("GitHub Raw", StringComparison.OrdinalIgnoreCase))
        {
            var categories = settings.SourceMediaCategories.TryGetValue(provider, out var savedCategories)
                ? savedCategories
                : new List<string> { "image", "screenshot", "titlescreen" };
            var media = await ArtworkSourceClient.GetLibretroMediaUrlsAsync(
                original, categories, mediaHttp, cancellationToken);
            return media.Count == 0
                ? null
                : ArtworkSourceResultMapper.FromGitHubRaw(original, media);
        }

        if (provider.Equals("GameTDB", StringComparison.OrdinalIgnoreCase))
        {
            var url = await ArtworkSourceClient.GetGameTdbCoverUrlAsync(
                original, mediaHttp, cancellationToken, log);
            return string.IsNullOrWhiteSpace(url)
                ? null
                : ArtworkSourceResultMapper.FromGameTdb(original, url);
        }

        throw new NotSupportedException(UiText.Format("MainForm_Message_102", provider));
    }
}
