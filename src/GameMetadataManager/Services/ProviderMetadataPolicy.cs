namespace GameMetadataManager.Services;

/// <summary>
/// Defines the representative standard fields used to determine whether a provider
/// has supplied usable basic game metadata. The same rule is used before export and
/// when reloading a provider gamelist.
/// </summary>
public static class ProviderMetadataPolicy
{
    public static bool HasMetadataContent(
        string? description, string? developer, string? publisher) =>
        !string.IsNullOrWhiteSpace(description) ||
        !string.IsNullOrWhiteSpace(developer) ||
        !string.IsNullOrWhiteSpace(publisher);
}
