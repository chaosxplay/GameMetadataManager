namespace GameMetadataManager.Services;

public enum MiximageExportStatus
{
    Exported,
    SkippedExisting,
    AlreadyInDestination,
    Failed
}

public sealed record MiximageExportResult(
    MiximageExportStatus Status,
    string DestinationPath,
    string? Message = null);

public sealed class MiximageExportService
{
    public Task<MiximageExportResult> ExportAsync(
        string sourcePath,
        string mediaRoot,
        string platformFolder,
        string? romRelativeDirectory,
        bool overwriteExisting,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(
            () => Export(sourcePath, mediaRoot, platformFolder, romRelativeDirectory,
                overwriteExisting, cancellationToken),
            cancellationToken);
    }

    private static MiximageExportResult Export(
        string sourcePath,
        string mediaRoot,
        string platformFolder,
        string? romRelativeDirectory,
        bool overwriteExisting,
        CancellationToken cancellationToken)
    {
        string? temporaryPath = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
                return new(MiximageExportStatus.Failed, string.Empty, "The generated Miximage file does not exist.");
            if (string.IsNullOrWhiteSpace(mediaRoot) || !Directory.Exists(mediaRoot))
                return new(MiximageExportStatus.Failed, string.Empty, "The ES-DE media root directory does not exist.");
            if (string.IsNullOrWhiteSpace(platformFolder) || platformFolder is "." or ".." ||
                !string.Equals(Path.GetFileName(platformFolder), platformFolder, StringComparison.OrdinalIgnoreCase))
                return new(MiximageExportStatus.Failed, string.Empty, "The platform folder name is invalid.");

            var root = Path.GetFullPath(mediaRoot);
            var rootPrefix = root.EndsWith(Path.DirectorySeparatorChar)
                ? root
                : root + Path.DirectorySeparatorChar;
            var miximagesRoot = Path.GetFullPath(Path.Combine(root, platformFolder, "miximages"));
            if (!miximagesRoot.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
                return new(MiximageExportStatus.Failed, miximagesRoot,
                    "The platform folder escapes the ES-DE media root.");
            var miximagesPrefix = miximagesRoot.EndsWith(Path.DirectorySeparatorChar)
                ? miximagesRoot
                : miximagesRoot + Path.DirectorySeparatorChar;
            var fileName = Path.GetFileName(sourcePath);
            var destinationPath = Path.GetFullPath(Path.Combine(
                miximagesRoot, romRelativeDirectory ?? string.Empty, fileName));

            if (!destinationPath.StartsWith(miximagesPrefix, StringComparison.OrdinalIgnoreCase))
                return new(MiximageExportStatus.Failed, destinationPath,
                    "The destination path escapes the ES-DE system Miximages directory.");

            var sourceFullPath = Path.GetFullPath(sourcePath);
            if (string.Equals(sourceFullPath, destinationPath, StringComparison.OrdinalIgnoreCase))
                return new(MiximageExportStatus.AlreadyInDestination, destinationPath);

            if (File.Exists(destinationPath) && !overwriteExisting)
                return new(MiximageExportStatus.SkippedExisting, destinationPath,
                    "The ES-DE Miximage already exists and overwrite is disabled.");

            var destinationDirectory = Path.GetDirectoryName(destinationPath)!;
            Directory.CreateDirectory(destinationDirectory);
            temporaryPath = destinationPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.Copy(sourceFullPath, temporaryPath, overwrite: false);
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                File.Move(temporaryPath, destinationPath, overwriteExisting);
            }
            catch (IOException) when (!overwriteExisting && File.Exists(destinationPath))
            {
                return new(MiximageExportStatus.SkippedExisting, destinationPath,
                    "The ES-DE Miximage was created by another process.");
            }

            return new(MiximageExportStatus.Exported, destinationPath);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return new(MiximageExportStatus.Failed, string.Empty, ex.Message);
        }
        finally
        {
            if (!string.IsNullOrWhiteSpace(temporaryPath) && File.Exists(temporaryPath))
            {
                try { File.Delete(temporaryPath); } catch { }
            }
        }
    }
}
