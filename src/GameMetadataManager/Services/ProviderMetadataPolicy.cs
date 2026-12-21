namespace GameMetadataManager.Services;

/// <summary>
/// Defines the provider metadata inclusion and presence rules used by scraping
/// and gamelist persistence.
/// </summary>
public static class ProviderMetadataPolicy
{
    public static bool ShouldIncludeMetadata(
        string provider,
        IReadOnlyDictionary<string, List<string>> sourceDataCategories)
    {
        if (sourceDataCategories.TryGetValue(provider, out var categories))
            return categories.Contains("metadata", StringComparer.OrdinalIgnoreCase);

        var providerInfo = SourceProviderCatalog.Find(provider);
        return providerInfo is null || providerInfo.Categories.Any(
            category => category.Key.Equals("metadata", StringComparison.OrdinalIgnoreCase));
    }

    public static bool HasMetadataContent(
        string? description, string? developer, string? publisher) =>
        !string.IsNullOrWhiteSpace(description) ||
        !string.IsNullOrWhiteSpace(developer) ||
        !string.IsNullOrWhiteSpace(publisher);
}
