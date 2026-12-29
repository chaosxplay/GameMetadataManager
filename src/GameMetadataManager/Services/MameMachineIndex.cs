using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GameMetadataManager.Services;

/// <summary>
/// Offline MAME short-name resolver backed by the official MAME -listxml
/// machine database embedded in the GMM application package.
/// No network access or first-run download is required.
/// </summary>
public static class MameMachineIndex
{
    private const string ResourceName = "GameMetadataManager.Resources.MameMachineIndex.json.gz";
    private static readonly Lazy<IndexData> Data = new(Load,
        LazyThreadSafetyMode.ExecutionAndPublication);

    public static string Version => Data.Value.Version;
    public static int Count => Data.Value.Machines.Count;

    public static bool TryResolveTitle(string? romFileName, out string title)
    {
        title = "";
        if (string.IsNullOrWhiteSpace(romFileName)) return false;

        var shortName = Path.GetFileNameWithoutExtension(romFileName.Trim());
        if (string.IsNullOrWhiteSpace(shortName)) return false;

        if (!Data.Value.Machines.TryGetValue(shortName, out var machine) ||
            string.IsNullOrWhiteSpace(machine.Description))
            return false;

        title = machine.Description;
        return true;
    }

    public static bool TryGetMachine(string? romFileName, out MameMachineRecord? machine)
    {
        machine = null;
        if (string.IsNullOrWhiteSpace(romFileName)) return false;
        var shortName = Path.GetFileNameWithoutExtension(romFileName.Trim());
        return Data.Value.Machines.TryGetValue(shortName, out machine);
    }

    public static bool TryGetSteamGridSearchTitle(string? romFileName, out string title)
    {
        title = "";
        if (!TryGetMachine(romFileName, out var machine) || machine is null)
            return false;

        // Clone sets often use a regional/local title that SteamGridDB does not
        // index (for example, Juuouki). Prefer the parent machine's canonical
        // title when available; otherwise use the first title in MAME's
        // "English title / alternate title" description.
        var description = machine.Description;
        if (!string.IsNullOrWhiteSpace(machine.CloneOf) &&
            Data.Value.Machines.TryGetValue(machine.CloneOf, out var parent) &&
            !string.IsNullOrWhiteSpace(parent.Description))
        {
            description = parent.Description;
        }

        var primaryTitle = Regex.Split(description, @"\s*(?:/|~)\s*")
            .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? description;
        title = GameNameMatcher.CleanTitle(primaryTitle);
        return !string.IsNullOrWhiteSpace(title);
    }

    /// <summary>
    /// Returns LaunchBox search candidates in descending confidence:
    /// exact MAME description, parent-set description, then a cleaned title
    /// with region/revision annotations removed.
    /// </summary>
    public static IReadOnlyList<string> GetSearchTitleCandidates(string? romFileName)
    {
        if (!TryGetMachine(romFileName, out var machine) || machine is null)
            return [];
        var candidates = new List<string>();
        void Add(string? value)
        {
            if (!string.IsNullOrWhiteSpace(value) &&
                !candidates.Contains(value.Trim(), StringComparer.OrdinalIgnoreCase))
                candidates.Add(value.Trim());
        }

        Add(machine.Description);
        if (!string.IsNullOrWhiteSpace(machine.CloneOf) &&
            Data.Value.Machines.TryGetValue(machine.CloneOf, out var parent))
            Add(parent.Description);

        foreach (var candidate in candidates.ToArray())
        {
            var cleaned = Regex.Replace(candidate, @"\s*[\(\[].*?[\)\]]", " ");
            cleaned = Regex.Replace(cleaned, @"\s+", " ").Trim(' ', '-', ':');
            Add(cleaned);

            // MAME descriptions can contain English and alternate-language
            // titles together. Search each complete title independently so
            // title-only artwork catalogues can return an exact candidate.
            foreach (var alternate in Regex.Split(candidate, @"\s*(?:/|~)\s*"))
            {
                var alternateTitle = Regex.Replace(alternate, @"\s*[\(\[].*?[\)\]]", " ");
                alternateTitle = Regex.Replace(alternateTitle, @"\s+", " ").Trim(' ', '-', ':');
                Add(alternateTitle);
            }
        }
        return candidates;
    }

    private static IndexData Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException(
                $"Embedded MAME index resource is missing: {ResourceName}. Rebuild GMM with the MAME index generation step enabled.");
        using var gzip = new GZipStream(stream, CompressionMode.Decompress);
        using var document = JsonDocument.Parse(gzip);

        var root = document.RootElement;
        var version = root.TryGetProperty("version", out var versionElement)
            ? versionElement.GetString() ?? "unknown" : "unknown";
        var machines = new Dictionary<string, MameMachineRecord>(StringComparer.OrdinalIgnoreCase);
        if (root.TryGetProperty("machines", out var array) && array.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in array.EnumerateArray())
            {
                var name = Read(item, "name");
                var description = Read(item, "description");
                if (name.Length == 0 || description.Length == 0) continue;
                machines[name] = new MameMachineRecord(
                    name, description, Read(item, "cloneof"), Read(item, "romof"),
                    Read(item, "isbios"), Read(item, "isdevice"), Read(item, "runnable"));
            }
        }

        if (machines.Count < 40000)
            throw new InvalidDataException(
                $"Embedded MAME {version} index is incomplete ({machines.Count} records).");
        return new IndexData(version, machines);
    }

    private static string Read(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? "" : "";

    private sealed record IndexData(
        string Version, Dictionary<string, MameMachineRecord> Machines);
}

public sealed record MameMachineRecord(
    string Name,
    string Description,
    string CloneOf,
    string RomOf,
    string IsBios,
    string IsDevice,
    string Runnable);
