using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>Performs LaunchBox lookup, including arcade MAME title resolution.</summary>
public sealed class LaunchBoxLookupService
{
    public async Task<ExternalScrapeResult?> LookupAsync(
        GameMetadata original,
        string searchTerm,
        string platformId,
        LaunchBoxClient? client,
        HttpClient mediaHttp,
        bool hasManualSearchTerm,
        string? selectedDatabaseId,
        Action<string> log,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(mediaHttp);
        ArgumentNullException.ThrowIfNull(log);
        if (client is null) return null;

        string? launchBoxSearchTitle = null;
        if (platformId.Equals("arcade", StringComparison.OrdinalIgnoreCase))
        {
            // LaunchBox stores arcade games under their display titles, while
            // MAME ROM filenames are short set names such as "19xxj".
            // Resolve MAME short names from the embedded offline index.
            // This requires no ArcadeDB request and works without network access.
            var mameRomName = string.IsNullOrWhiteSpace(original.FileName)
                ? original.RomPath : original.FileName;
            if (MameMachineIndex.TryResolveTitle(mameRomName, out var mameTitle))
            {
                launchBoxSearchTitle = mameTitle;
                log(UiText.Format("MainForm_Message_093", searchTerm, launchBoxSearchTitle,
                    MameMachineIndex.Version, MameMachineIndex.Count));
            }
            else
            {
                log(UiText.Format("MainForm_Message_094", searchTerm));
            }
        }

        LaunchBoxGame? detail = null;
        if (!string.IsNullOrWhiteSpace(selectedDatabaseId))
        {
            detail = await client.LookupByIdAsync(
                original, selectedDatabaseId, mediaHttp, cancellationToken);
        }
        else if (hasManualSearchTerm)
        {
            detail = await client.LookupAsync(
                original, mediaHttp, cancellationToken, searchTerm);
        }
        else if (platformId.Equals("arcade", StringComparison.OrdinalIgnoreCase) &&
                 !string.IsNullOrWhiteSpace(launchBoxSearchTitle))
        {
            var candidates = MameMachineIndex.GetSearchTitleCandidates(
                string.IsNullOrWhiteSpace(original.FileName) ? original.RomPath : original.FileName);
            foreach (var candidate in candidates)
            {
                detail = await client.LookupAsync(
                    original, mediaHttp, cancellationToken, candidate);
                if (detail is not null)
                {
                    if (!candidate.Equals(launchBoxSearchTitle, StringComparison.OrdinalIgnoreCase))
                        log(UiText.Format("MainForm_Message_095", searchTerm, candidate, detail.Name));
                    break;
                }
            }
        }
        else
        {
            // For normal platforms, let LookupAsync evaluate the complete
            // ROM filename and its safe release-tag variants in one pass.
            detail = await client.LookupAsync(original, mediaHttp, cancellationToken);
        }

        if (detail is null)
        {
            log(UiText.Format("MainForm_Message_096", searchTerm, platformId,
                string.Join(" / ", GameNameMatcher.BuildSearchTerms(original, searchTerm, platformId))));
            return null;
        }

        log(UiText.Format("MainForm_Message_097", searchTerm, platformId,
            detail.MatchMethod, detail.MatchedTitle, detail.Name,
            detail.MatchScore, detail.RunnerUpScore));
        return LaunchBoxResultMapper.ToScrapeResult(detail);
    }
}
