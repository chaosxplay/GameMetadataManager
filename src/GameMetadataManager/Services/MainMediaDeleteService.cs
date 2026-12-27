namespace GameMetadataManager.Services;

/// <summary>
/// Deletes one selected media file from its exact ScreenScraper main-media category.
/// Provider-specific workspaces and other media categories are never eligible.
/// </summary>
public sealed class MainMediaDeleteService
{
    public void DeleteMediaFile(
        string platformId,
        string mediaKey,
        string mediaPath,
        string? relativeRomDirectory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(platformId);
        ArgumentException.ThrowIfNullOrWhiteSpace(mediaKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(mediaPath);

        if (!mediaKey.Equals("miximage", StringComparison.OrdinalIgnoreCase) &&
            SourceProviderCatalog.FindCategory("ScreenScraper", mediaKey) is null)
            throw new ArgumentException(
                $"Media category '{mediaKey}' is not defined for ScreenScraper.",
                nameof(mediaKey));

        var fullPath = Path.GetFullPath(mediaPath);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("The selected main media file does not exist.", fullPath);

        var expectedDirectory = AppPaths.GetMediaDirectory(
            platformId, "ScreenScraper", mediaKey, relativeRomDirectory);
        if (fullPath.Equals(Path.GetFullPath(expectedDirectory), StringComparison.OrdinalIgnoreCase) ||
            !PathBoundaryPolicy.IsSameOrDescendant(fullPath, expectedDirectory))
            throw new UnauthorizedAccessException(
                "The selected file is outside the requested ScreenScraper media category.");

        File.Delete(fullPath);
    }
}
