namespace GameMetadataManager.Services;

public sealed record MainMediaUpdateResult(
    string MainMediaKey,
    string DestinationPath,
    bool ReplacedExisting);

/// <summary>
/// Copies an explicitly selected provider media file into the corresponding
/// ScreenScraper main-media category without modifying the source workspace.
/// </summary>
public sealed class MainMediaUpdateService
{
    public async Task<MainMediaUpdateResult> UpdateToMainMediaAsync(
        string platformId,
        string provider,
        string sourceMediaKey,
        string sourcePath,
        string? relativeRomDirectory = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(platformId);
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceMediaKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        cancellationToken.ThrowIfCancellationRequested();

        if (provider.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("ScreenScraper is already the main media source.");

        var category = SourceProviderCatalog.FindCategory(provider, sourceMediaKey)
            ?? throw new ArgumentException(
                $"Media category '{sourceMediaKey}' is not defined for provider '{provider}'.",
                nameof(sourceMediaKey));

        if (category.MainMediaKey is null)
        {
            var reason = category.RequiresMediaClassification
                ? "This media category must be classified before it can be updated to main media."
                : "This media category has no corresponding main media category.";
            throw new InvalidOperationException(reason);
        }

        var fullSourcePath = Path.GetFullPath(sourcePath);
        if (!File.Exists(fullSourcePath))
            throw new FileNotFoundException("The selected source media file does not exist.", fullSourcePath);

        var sourceRoot = AppPaths.GetProviderMediaRoot(platformId, provider);
        if (!PathBoundaryPolicy.IsSameOrDescendant(fullSourcePath, sourceRoot))
            throw new UnauthorizedAccessException(
                "The selected media file is outside its provider media workspace.");

        var fileName = Path.GetFileName(fullSourcePath);
        if (string.IsNullOrWhiteSpace(fileName) || fileName is "." or "..")
            throw new InvalidDataException("The selected source media file has an invalid name.");

        var destinationDirectory = AppPaths.GetMediaDirectory(
            platformId, "ScreenScraper", category.MainMediaKey, relativeRomDirectory);
        Directory.CreateDirectory(destinationDirectory);
        var destinationPath = Path.Combine(destinationDirectory, fileName);
        if (Path.GetFullPath(destinationPath).Equals(fullSourcePath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The source file is already in the main media directory.");

        var replacedExisting = File.Exists(destinationPath);
        var temporaryPath = Path.Combine(destinationDirectory, $".{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var source = new FileStream(
                fullSourcePath, FileMode.Open, FileAccess.Read, FileShare.Read,
                128 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
            await using (var target = new FileStream(
                temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                128 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                if (source.Length <= 0)
                    throw new InvalidDataException("The selected source media file is empty.");

                await source.CopyToAsync(target, cancellationToken).ConfigureAwait(false);
                await target.FlushAsync(cancellationToken).ConfigureAwait(false);
                if (target.Length != source.Length)
                    throw new IOException("The copied media file failed its size verification.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, destinationPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }

        return new MainMediaUpdateResult(category.MainMediaKey, destinationPath, replacedExisting);
    }
}
