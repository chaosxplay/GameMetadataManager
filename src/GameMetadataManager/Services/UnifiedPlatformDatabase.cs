using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

internal sealed record UnifiedPlatformEntry(
    string Id,
    string DisplayName,
    string[] EsDeDirectoryNames,
    string[] EsDePlatformIds,
    string? ScreenScraperSystemId,
    string? ScreenScraperName,
    string[] ScreenScraperSystemIds,
    bool IsScreenScraperOnly);

/// <summary>
/// Runtime union of ES-DE's bundled systems and ScreenScraper's live system
/// catalogue. Directory names, scraper platform names and provider IDs remain
/// separate fields. Mixed arcade directories can resolve to multiple scraper IDs.
/// </summary>
internal sealed class UnifiedPlatformDatabase
{
    private readonly IReadOnlyDictionary<string, string[]> _screenScraperIds;

    private UnifiedPlatformDatabase(
        IReadOnlyList<UnifiedPlatformEntry> entries,
        IReadOnlyDictionary<string, string[]> screenScraperIds)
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
        var resolved = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        var entries = new List<UnifiedPlatformEntry>();

        foreach (var platform in PlatformDefinition.All)
        {
            var esdeSystems = EsDeSystemCatalog.All
                .Where(item => EsDeSystemCatalog.GetCanonicalId(item)
                    .Equals(platform.Id, StringComparison.OrdinalIgnoreCase))
                .ToArray();

            ScreenScraperSystem? matched = null;
            string[] matchedSystemIds = [];

            if (platform.Id.Equals("arcade", StringComparison.OrdinalIgnoreCase))
            {
                // ES-DE's generic arcade directory intentionally contains ROMs
                // from multiple arcade hardware families. Resolve the ScreenScraper
                // arcade root and all of its descendants as one mixed platform.
                var rootId = ProviderPlatformMappings.TryGetScreenScraperId("arcade", out var configuredRootId)
                    ? configuredRootId : "75";
                matchedSystemIds = GetSystemTreeIds(screenScraperSystems, rootId);
                if (matchedSystemIds.Length > 0)
                {
                    resolved[platform.Id] = matchedSystemIds;
                    foreach (var id in matchedSystemIds) usedScreenScraperIds.Add(id);
                    if (byId.TryGetValue(rootId, out var rootSystem)) matched = rootSystem;
                }
            }
            else if (ProviderPlatformMappings.TryGetScreenScraperId(platform.Id, out var knownId) &&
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

            if (matched is not null && matchedSystemIds.Length == 0)
            {
                matchedSystemIds = [matched.Id];
                resolved[platform.Id] = matchedSystemIds;
                usedScreenScraperIds.Add(matched.Id);
            }

            entries.Add(new UnifiedPlatformEntry(
                platform.Id,
                platform.DisplayName,
                esdeSystems.Select(item => item.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
                esdeSystems.SelectMany(item => item.PlatformIds).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
                matched?.Id,
                matched?.Name,
                matchedSystemIds,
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
                [system.Id],
                true));
        }

        return new UnifiedPlatformDatabase(
            entries.OrderBy(item => item.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToArray(),
            resolved);
    }

    private static string[] GetSystemTreeIds(
        IReadOnlyList<ScreenScraperSystem> systems, string rootId)
    {
        var byId = systems.GroupBy(item => item.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        if (!byId.ContainsKey(rootId)) return [];

        var childrenByParent = systems
            .GroupBy(item => item.ParentId ?? "", StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Select(item => item.Id).ToArray(), StringComparer.Ordinal);
        var ids = new HashSet<string>(StringComparer.Ordinal) { rootId };
        var pending = new Queue<string>();
        pending.Enqueue(rootId);
        while (pending.Count > 0)
        {
            var parentId = pending.Dequeue();
            if (!childrenByParent.TryGetValue(parentId, out var children)) continue;
            foreach (var childId in children)
                if (ids.Add(childId)) pending.Enqueue(childId);
        }

        return ids.OrderBy(id => id == rootId ? 0 : 1)
            .ThenBy(id => byId[id].Name, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }

    public bool TryGetScreenScraperIds(string platformId, out string[] systemIds) =>
        _screenScraperIds.TryGetValue(platformId, out systemIds!);

    public bool TryGetScreenScraperId(string platformId, out string systemId)
    {
        if (_screenScraperIds.TryGetValue(platformId, out var ids) && ids.Length > 0)
        {
            systemId = ids[0];
            return true;
        }
        systemId = "";
        return false;
    }
}
