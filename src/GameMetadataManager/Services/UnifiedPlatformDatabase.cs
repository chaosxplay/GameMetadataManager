using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Runtime union of the bundled ES-DE system catalogue and the live
/// ScreenScraper system catalogue. Provider IDs remain provider-specific.
/// </summary>
internal sealed class UnifiedPlatformDatabase
{
    private readonly IReadOnlyDictionary<string, string> _screenScraperIds;

    private UnifiedPlatformDatabase(IReadOnlyDictionary<string, string> screenScraperIds) =>
        _screenScraperIds = screenScraperIds;

    public static UnifiedPlatformDatabase Build(IReadOnlyList<ScreenScraperSystem> screenScraperSystems)
    {
        var resolved = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var byId = screenScraperSystems.ToDictionary(item => item.Id, item => item, StringComparer.Ordinal);
        foreach (var platform in PlatformDefinition.All)
        {
            if (ProviderPlatformMappings.TryGetScreenScraperId(platform.Id, out var knownId) &&
                byId.ContainsKey(knownId))
            {
                resolved[platform.Id] = knownId;
                continue;
            }

            var aliases = ProviderPlatformMappings.GetAliases("ScreenScraper", platform.Id, platform.DisplayName)
                .Concat(EsDeSystemCatalog.GetScreenScraperAliases(platform.Id))
                .Select(ProviderPlatformMappings.NormalizeName)
                .Where(value => value.Length > 0)
                .ToHashSet(StringComparer.Ordinal);
            var matches = screenScraperSystems
                .Where(system => aliases.Contains(ProviderPlatformMappings.NormalizeName(system.Name)))
                .Select(system => system.Id)
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            if (matches.Length == 1) resolved[platform.Id] = matches[0];
        }

        return new UnifiedPlatformDatabase(resolved);
    }

    public bool TryGetScreenScraperId(string platformId, out string systemId) =>
        _screenScraperIds.TryGetValue(platformId, out systemId!);
}
