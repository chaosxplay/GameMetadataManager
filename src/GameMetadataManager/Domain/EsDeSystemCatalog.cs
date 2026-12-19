using System.Reflection;
using System.Text.Json;

namespace GameMetadataManager.Domain;

/// <summary>
/// Bundled ES-DE system catalogue. Directory names are kept distinct from
/// scraper platform identifiers and are resolved to GMM's stable platform keys.
/// </summary>
public sealed record EsDeSystemDefinition(
    string Name, string FullName, string[] PlatformIds, string[] Extensions);

public static class EsDeSystemCatalog
{
    private static readonly IReadOnlyDictionary<string, string> DirectoryOverrides =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["famicom"] = "fc", ["sfc"] = "sfc", ["snesna"] = "sfc",
            ["genesis"] = "megadrive", ["n3ds"] = "3ds",
            ["megacd"] = "megacd", ["megacdjp"] = "megacd",
            ["megadrivejp"] = "megadrive",
            ["sega32x"] = "megadrive32x", ["sega32xjp"] = "megadrive32x", ["sega32xna"] = "megadrive32x",
            ["mark3"] = "mastersystem", ["tg16"] = "pcengine", ["tg-cd"] = "pcenginecd",
            ["pokemini"] = "pokemonmini", ["videopac"] = "odyssey2",
            ["tanodragon"] = "dragon32", ["symbian"] = "symbian", ["ngage"] = "symbian",
            ["windows9x"] = "windows", ["neogeocdjp"] = "neogeocd",
            ["saturnjp"] = "saturn", ["ps"] = "ps", ["psx"] = "ps", ["naomi"] = "arcade",
            ["naomi2"] = "arcade", ["naomigd"] = "arcade", ["atomiswave"] = "arcade"
        };

    private static readonly IReadOnlyDictionary<string, string> PlatformOverrides =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["nes"] = "fc", ["snes"] = "sfc", ["segacd"] = "megacd", ["psx"] = "ps",
            ["32x"] = "megadrive32x", ["ngage"] = "symbian",
            ["genesis"] = "megadrive", ["n3ds"] = "3ds",
            ["pokemini"] = "pokemonmini", ["pcwindows"] = "windows"
        };

    private static readonly IReadOnlyDictionary<string, string> UserAliases =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["fc"] = "fc", ["famicom"] = "fc", ["nes"] = "fc",
            ["sfc"] = "sfc", ["snes"] = "sfc", ["snesna"] = "sfc",
            ["superfamicom"] = "sfc", ["md"] = "megadrive", ["genesis"] = "megadrive",
            ["megacd"] = "megacd", ["megacdjp"] = "megacd", ["segacd"] = "megacd",
            ["sega32x"] = "megadrive32x", ["sega32xjp"] = "megadrive32x", ["sega32xna"] = "megadrive32x",
            ["symbian"] = "symbian", ["ngage"] = "symbian",
            ["n3ds"] = "3ds", ["ps"] = "ps", ["psx"] = "ps", ["ps1"] = "ps",
            ["psv"] = "psvita", ["tg16"] = "pcengine", ["tg-cd"] = "pcenginecd"
        };

    public static IReadOnlyList<EsDeSystemDefinition> All { get; } = Load();

    private static IReadOnlyList<EsDeSystemDefinition> Load()
    {
        using var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("GameMetadataManager.Resources.EsDeSystems.json")
            ?? throw new InvalidOperationException("The embedded ES-DE system catalogue is missing.");
        using var document = JsonDocument.Parse(stream);
        var systems = document.RootElement.GetProperty("systems");
        return systems.EnumerateArray().Select(item => new EsDeSystemDefinition(
            item.GetProperty("name").GetString() ?? "",
            item.GetProperty("fullName").GetString() ?? "",
            item.GetProperty("platformIds").EnumerateArray()
                .Select(value => value.GetString() ?? "").Where(value => value.Length > 0).ToArray(),
            item.GetProperty("extensions").EnumerateArray()
                .Select(value => value.GetString() ?? "").Where(value => value.Length > 0).ToArray()))
            .Where(item => item.Name.Length > 0)
            .ToArray();
    }

    public static string GetCanonicalId(EsDeSystemDefinition system)
    {
        if (DirectoryOverrides.TryGetValue(system.Name, out var directoryId))
            return directoryId;
        var platformId = system.PlatformIds.FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(platformId) &&
            PlatformOverrides.TryGetValue(platformId, out var mappedId))
            return mappedId;
        return string.IsNullOrWhiteSpace(platformId) ? system.Name : platformId;
    }

    public static bool TryResolvePlatformId(string? value, out string platformId)
    {
        platformId = "";
        if (string.IsNullOrWhiteSpace(value)) return false;
        var key = value.Trim();
        if (UserAliases.TryGetValue(key, out platformId!)) return true;

        var system = All.FirstOrDefault(item =>
            item.Name.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (system is not null)
        {
            platformId = GetCanonicalId(system);
            return true;
        }

        var matchingPlatforms = All
            .Where(item => item.PlatformIds.Any(id =>
                id.Equals(key, StringComparison.OrdinalIgnoreCase)))
            .Select(GetCanonicalId)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (matchingPlatforms.Length == 1)
        {
            platformId = PlatformOverrides.TryGetValue(key, out var mapped) ? mapped : matchingPlatforms[0];
            return true;
        }
        return false;
    }

    public static IReadOnlyList<PlatformDefinition> Extend(IReadOnlyList<PlatformDefinition> builtIn)
    {
        var result = builtIn.ToDictionary(item => item.Id, item => item, StringComparer.OrdinalIgnoreCase);
        foreach (var group in All.GroupBy(GetCanonicalId, StringComparer.OrdinalIgnoreCase))
        {
            var extensions = group.SelectMany(item => item.Extensions)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (result.TryGetValue(group.Key, out var existing))
            {
                result[group.Key] = existing with
                {
                    Extensions = existing.Extensions.Concat(extensions)
                        .Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
                };
            }
            else
            {
                var displayName = group.Select(item => item.FullName)
                    .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? group.Key;
                result[group.Key] = new PlatformDefinition(group.Key, displayName, extensions);
            }
        }
        return builtIn.Select(item => result[item.Id])
            .Concat(result.Values.Where(item => !builtIn.Any(original =>
                original.Id.Equals(item.Id, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(item => item.DisplayName, StringComparer.CurrentCultureIgnoreCase))
            .ToArray();
    }

    public static IEnumerable<string> GetScreenScraperAliases(string platformId)
    {
        foreach (var system in All.Where(item =>
            GetCanonicalId(item).Equals(platformId, StringComparison.OrdinalIgnoreCase)))
        {
            yield return system.Name;
            yield return system.FullName;
            foreach (var id in system.PlatformIds)
            {
                // ES-DE tags such as "arcade" intentionally cover many distinct
                // directories. They are not safe scraper aliases unless unique.
                var owners = All.Where(item => item.PlatformIds.Any(candidate =>
                        candidate.Equals(id, StringComparison.OrdinalIgnoreCase)))
                    .Select(GetCanonicalId)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(2)
                    .Count();
                if (owners == 1) yield return id;
            }
        }
    }
}
