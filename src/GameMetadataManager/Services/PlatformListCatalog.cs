using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

internal sealed record PlatformListItem(string Id, string Name, bool IsHeader = false, bool IsUnrecognized = false)
{
    public override string ToString() => Name;
}

/// <summary>
/// Produces the canonical grouped platform list used by every platform selector.
/// </summary>
internal static class PlatformListCatalog
{
    private static readonly string[] CategoryKeys =
    [
        "PlatformCategory_Arcade",
        "PlatformCategory_Nintendo",
        "PlatformCategory_Sega",
        "PlatformCategory_Sony",
        "PlatformCategory_Microsoft",
        "PlatformCategory_OtherConsoles",
        "PlatformCategory_Computers",
        "PlatformCategory_OtherEmerging"
    ];

    public static IReadOnlyList<PlatformListItem> Create(
        Func<string, string> localize,
        string placeholder,
        bool includeUnrecognizedPlatform = false)
    {
        ArgumentNullException.ThrowIfNull(localize);
        ArgumentNullException.ThrowIfNull(placeholder);

        var platformsByCategory = PlatformDefinition.All
            .GroupBy(platform => PlatformResolutionService.GetPlatformCategoryKey(platform.Id))
            .ToDictionary(
                group => group.Key,
                group => group.OrderBy(
                    platform => platform.DisplayName,
                    StringComparer.CurrentCultureIgnoreCase).ToArray(),
                StringComparer.Ordinal);

        var choices = new List<PlatformListItem>
        {
            new("", placeholder)
        };

        if (includeUnrecognizedPlatform)
            choices.Add(new PlatformListItem("unknown", localize("Platform_Unrecognized"), IsUnrecognized: true));

        foreach (var categoryKey in CategoryKeys)
        {
            if (!platformsByCategory.TryGetValue(categoryKey, out var platforms) ||
                platforms.Length == 0)
                continue;

            choices.Add(new PlatformListItem("", localize(categoryKey), IsHeader: true));
            choices.AddRange(platforms.Select(platform =>
                new PlatformListItem(platform.Id, platform.DisplayName)));
        }

        return choices;
    }

    public static IReadOnlyList<PlatformListItem> CreatePlatformChoices(
        Func<string, string> localize) =>
        Create(localize, "", includeUnrecognizedPlatform: false).Skip(1).ToArray();
}
