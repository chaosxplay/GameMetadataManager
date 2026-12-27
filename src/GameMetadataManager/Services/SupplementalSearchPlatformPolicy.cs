namespace GameMetadataManager.Services;

/// <summary>
/// Describes platform-selection and filtering rules for fuzzy search. A platform
/// is required for game classification even when a provider cannot filter by it.
/// Provider-specific numeric IDs are resolved only inside that provider's client.
/// </summary>
internal static class SupplementalSearchPlatformPolicy
{
    public static bool RequiresPlatform(string provider) =>
        !string.IsNullOrWhiteSpace(provider);

    public static bool SupportsPlatformFilter(string provider) =>
        !provider.Equals("Steam", StringComparison.OrdinalIgnoreCase) &&
        !provider.Equals("GOG", StringComparison.OrdinalIgnoreCase) &&
        !provider.Equals("SteamGridDB", StringComparison.OrdinalIgnoreCase);

    public static bool AllowsPlatformSelection(string provider, string? platformId) =>
        string.IsNullOrWhiteSpace(platformId) ||
        !SupportsPlatformFilter(provider) ||
        SourceProviderPlatformSupport.IsSupported(provider, platformId);
}
