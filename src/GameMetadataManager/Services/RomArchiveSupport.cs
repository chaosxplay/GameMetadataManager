using System.IO.Compression;
using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Shared ZIP-container inspection for ROM scanning and provider-specific
/// identification. The archive remains the user's ROM; entries are read
/// directly and are never extracted into the ROM directory.
/// </summary>
public static class RomArchiveSupport
{
    private static readonly HashSet<string> IgnoredArchivePathSegments =
        new(StringComparer.OrdinalIgnoreCase) { "__MACOSX", ".DS_Store" };

    private static bool IsUsableEntry(ZipArchiveEntry entry) =>
        !string.IsNullOrWhiteSpace(entry.Name) &&
        !entry.FullName.Split('/', (char)92).Any(IgnoredArchivePathSegments.Contains);

    private static string[] GetSupportedExtensions() =>
        PlatformDefinition.All.SelectMany(platform => platform.Extensions)
            .Append(".zip")
            .ToHashSet(StringComparer.OrdinalIgnoreCase)
            .ToArray();

    private static List<ZipArchiveEntry> GetRomEntries(ZipArchive archive)
    {
        var supported = GetSupportedExtensions().ToHashSet(StringComparer.OrdinalIgnoreCase);
        return archive.Entries
            .Where(IsUsableEntry)
            .Where(entry => supported.Contains(Path.GetExtension(entry.Name)))
            .ToList();
    }

    /// <summary>
    /// Infers a ZIP's platform from its contained ROM entry extensions.
    /// Ambiguous archives are left unknown rather than assigned to an
    /// arbitrary platform.
    /// </summary>
    public static PlatformDefinition? TryDetectPlatform(string archivePath)
    {
        try
        {
            using var archive = ZipFile.OpenRead(archivePath);
            var entries = GetRomEntries(archive);
            var platformIds = entries
                .SelectMany(entry => PlatformDefinition.All.Where(platform =>
                    platform.Extensions.Contains(Path.GetExtension(entry.Name),
                        StringComparer.OrdinalIgnoreCase)))
                .Select(platform => platform.Id)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (platformIds.Length != 1) return null;
            return PlatformDefinition.All.FirstOrDefault(platform =>
                platform.Id.Equals(platformIds[0], StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// Returns the inner filename only when the archive contains exactly one
    /// recognized ROM entry. Multi-file sets (notably arcade ROM sets) retain
    /// their outer archive identity.
    /// </summary>
    public static string? GetSingleRomEntryFileName(string archivePath)
    {
        if (!Path.GetExtension(archivePath).Equals(".zip", StringComparison.OrdinalIgnoreCase))
            return null;
        try
        {
            using var archive = ZipFile.OpenRead(archivePath);
            var entries = GetRomEntries(archive);
            return entries.Count == 1 ? Path.GetFileName(entries[0].FullName) : null;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Reads a small header directly from one matching ZIP entry.</summary>
    public static async Task<byte[]?> ReadEntryPrefixAsync(
        string archivePath, string expectedExtension, int length,
        CancellationToken cancellationToken = default)
    {
        if (!Path.GetExtension(archivePath).Equals(".zip", StringComparison.OrdinalIgnoreCase))
            return null;
        try
        {
            using var archive = ZipFile.OpenRead(archivePath);
            var entries = archive.Entries
                .Where(IsUsableEntry)
                .Where(entry => Path.GetExtension(entry.Name).Equals(
                    expectedExtension, StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (entries.Length != 1 || entries[0].Length < length) return null;

            await using var stream = entries[0].Open();
            var buffer = new byte[length];
            await stream.ReadExactlyAsync(buffer, cancellationToken);
            return buffer;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
