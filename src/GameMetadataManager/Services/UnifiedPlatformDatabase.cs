using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

internal sealed record UnifiedPlatformEntry(
    string Id,
    string DisplayName,
    string[] EsDeDirectoryNames,
    string[] EsDePlatformIds,
    string? ScreenScraperSystemId,
    string? ScreenScraperName,
    bool IsScreenScraperOnly);

/// <summary>
/// Runtime union of ES-DE's bundled systems and ScreenScraper's live system
/// catalogue. Directory names, scraper platform names and provider IDs remain
/// separate fields; no provider identifier is reused as a GMM platform key.
/// </summary>
internal sealed class UnifiedPlatformDatabase
{
    private readonly IReadOnlyDictionary<string, string> _screenScraperIds;

    private UnifiedPlatformDatabase(
        IReadOnlyList<UnifiedPlatformEntry> entries,
        IReadOnlyDictionary<string, string> screenScraperIds)
    {
        Entries = entries;
        _screenScraperIds = screenScraperIds;
    }

    public IReadOnlyList<UnifiedPlatformEntry> Entries { get; }

    public static UnifiedPlatformDatabase Build(IReadOnlyList<ScreenScraperSystem> screenScraperSystems)
    {
        var byId = screenScraperSystems
            .GroupBy(item => item.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var usedScreenScraperIds = new HashSet<string>(StringComparer.Ordinal);
        var resolved = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var entries = new List<UnifiedPlatformEntry>();

        foreach (var platform in PlatformDefinition.All)
        {
            var esdeSystems = EsDeSystemCatalog.All
                .Where(item => EsDeSystemCatalog.GetCanonicalId(item)
                    .Equals(platform.Id, StringComparison.OrdinalIgnoreCase))
                .ToArray();

            ScreenScraperSystem? matched = null;
            if (ProviderPlatformMappings.TryGetScreenScraperId(platform.Id, out var knownId) &&
                byId.TryGetValue(knownId, out var knownSystem))
            {
                matched = knownSystem;
            }
            else
            {
                var aliases = ProviderPlatformMappings.GetAliases(
                        "ScreenScraper", platform.Id, platform.DisplayName)
                    .Concat(EsDeSystemCatalog.GetScreenScraperAliases(platform.Id))
                    .Select(ProviderPlatformMappings.NormalizeName)
                    .Where(value => value.Length > 0)
                    .ToHashSet(StringComparer.Ordinal);
                var matches = screenScraperSystems
                    .Where(system => aliases.Contains(ProviderPlatformMappings.NormalizeName(system.Name)) ||
                        (system.AlternateNames?.Any(name => aliases.Contains(
                            ProviderPlatformMappings.NormalizeName(name))) ?? false))
                    .GroupBy(system => system.Id, StringComparer.Ordinal)
                    .Select(group => group.First())
                    .ToArray();
                if (matches.Length == 1) matched = matches[0];
            }

            if (matched is not null)
            {
                resolved[platform.Id] = matched.Id;
                usedScreenScraperIds.Add(matched.Id);
            }

            entries.Add(new UnifiedPlatformEntry(
                platform.Id,
                platform.DisplayName,
                esdeSystems.Select(item => item.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
                esdeSystems.SelectMany(item => item.PlatformIds).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
                matched?.Id,
                matched?.Name,
                false));
        }

        // Keep every ScreenScraper-only system in the union, even when ES-DE
        // does not define a corresponding ROM directory.
        foreach (var system in screenScraperSystems
            .Where(item => !usedScreenScraperIds.Contains(item.Id)))
        {
            entries.Add(new UnifiedPlatformEntry(
                "screenscraper:" + system.Id,
                system.Name,
                [],
                [],
                system.Id,
                system.Name,
                true));
        }

        return new UnifiedPlatformDatabase(
            entries.OrderBy(item => item.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToArray(),
            resolved);
    }

    public bool TryGetScreenScraperId(string platformId, out string systemId) =>
        _screenScraperIds.TryGetValue(platformId, out systemId!);
}
