namespace GameMetadataManager.Services;

/// <summary>
/// Defines the provider metadata inclusion and presence rules used by scraping
/// and gamelist persistence.
/// </summary>
public static class ProviderMetadataPolicy
{
    private static readonly HashSet<string> DefaultMetadataExcludedProviders =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "GitHub Raw",
            "GameTDB",
            "SteamGridDB"
        };

    public static bool ShouldIncludeMetadata(
        string provider,
        IReadOnlyDictionary<string, List<string>> sourceDataCategories)
    {
        if (sourceDataCategories.TryGetValue(provider, out var categories))
            return categories.Contains("metadata", StringComparer.OrdinalIgnoreCase);

        return !DefaultMetadataExcludedProviders.Contains(provider);
    }

    public static bool HasMetadataContent(
        string? description, string? developer, string? publisher) =>
        !string.IsNullOrWhiteSpace(description) ||
        !string.IsNullOrWhiteSpace(developer) ||
        !string.IsNullOrWhiteSpace(publisher);
}
