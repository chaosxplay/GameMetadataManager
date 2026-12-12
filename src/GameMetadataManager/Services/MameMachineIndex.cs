using System.IO.Compression;
using System.Reflection;
using System.Text.Json;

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
