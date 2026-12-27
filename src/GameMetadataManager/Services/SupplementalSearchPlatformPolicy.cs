namespace GameMetadataManager.Services;

/// <summary>
/// Describes whether a provider's fuzzy-search endpoint needs a GMM platform
/// filter. Provider-specific numeric IDs are resolved only inside that provider's
/// client; this policy never stores or exchanges provider IDs.
/// </summary>
internal static class SupplementalSearchPlatformPolicy
{
    public static bool RequiresPlatform(string provider) =>
        provider.Equals("ArcadeDB", StringComparison.OrdinalIgnoreCase) ||
        provider.Equals("LaunchBox", StringComparison.OrdinalIgnoreCase);

    public static bool SupportsPlatformFilter(string provider) =>
        !provider.Equals("Steam", StringComparison.OrdinalIgnoreCase) &&
        !provider.Equals("GOG", StringComparison.OrdinalIgnoreCase) &&
        !provider.Equals("SteamGridDB", StringComparison.OrdinalIgnoreCase);

    public static bool AllowsPlatformSelection(string provider, string? platformId) =>
        string.IsNullOrWhiteSpace(platformId) ||
        !SupportsPlatformFilter(provider) ||
        SourceProviderPlatformSupport.IsSupported(provider, platformId);
}
