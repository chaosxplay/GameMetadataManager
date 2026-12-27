namespace GameMetadataManager.Services;

/// <summary>
/// Identifies provider-owned gamelist paths using the authoritative provider catalog.
/// </summary>
public static class ProviderGamelistPathPolicy
{
    public static bool IsProviderGamelistPath(
        string? path,
        IEnumerable<string> platformIds,
        string? currentDataFolder = null,
        IEnumerable<string>? additionalDataFolders = null)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;

        var fullPath = Path.GetFullPath(path);
        var dataFolders = platformIds
            .Where(platformId => !string.IsNullOrWhiteSpace(platformId))
            .Append(currentDataFolder ?? "")
            .Concat(additionalDataFolders ?? [])
            .Where(folder => !string.IsNullOrWhiteSpace(folder))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var dataFolder in dataFolders)
        foreach (var provider in SourceProviderCatalog.All)
        {
            var providerPath = AppPaths.GetGamelistPath(dataFolder, provider.Name);
            if (Path.GetFullPath(providerPath).Equals(fullPath, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
