using GameMetadataManager.Services;

namespace GameMetadataManager;

/// <summary>
/// Defines which metadata providers are available for a selected canonical GMM platform.
/// </summary>
internal static class SourceProviderPlatformSupport
{
    public static bool IsSupported(string provider, string? platformId)
    {
        if (string.IsNullOrWhiteSpace(platformId)) return true;

        return provider switch
        {
            "GameTDB" => platformId is "nds" or "3ds" or "wii" or "gc",
            "ArcadeDB" => platformId.Equals("arcade", StringComparison.OrdinalIgnoreCase),
            "GitHub Raw" => ArtworkSourceClient.SupportsLibretroPlatform(platformId),
            "Steam" or "GOG" => platformId is "dos" or "scummvm" or "windows",
            _ => true
        };
    }

    public static IReadOnlyList<SourceProviderInfo> GetAvailableProviders(string? platformId) =>
        SourceProviderCatalog.Available
            .Where(source => IsSupported(source.Name, platformId))
            .ToArray();
}
