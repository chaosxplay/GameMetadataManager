using GameMetadataManager.Domain;
using System.Text;
using System.Text.RegularExpressions;

namespace GameMetadataManager.Services;

public sealed class RomNameCnStore
{
    private readonly string _directory;

    public RomNameCnStore(string? directory = null)
    {
        _directory = string.IsNullOrWhiteSpace(directory) ? AppPaths.RomNameCnDirectory : Path.GetFullPath(directory);
    }

    private static readonly string[] CsvFiles =
    [
        "Nintendo - Game Boy Advance.csv", "Nintendo - Game Boy.csv", "Nintendo - Game Boy Color.csv",
        "Nintendo - Nintendo DS.csv", "Nintendo - Nintendo 3DS.csv", "Nintendo - New Nintendo 3DS.csv",
        "Nintendo - Nintendo Entertainment System.csv", "Nintendo - Super Nintendo Entertainment System.csv",
        "Nintendo - Nintendo 64.csv", "Nintendo - GameCube.csv", "Nintendo - Wii.csv", "Nintendo - Wii U.csv",
        "Sony - PlayStation.csv", "Sony - PlayStation Portable.csv", "Sega - Mega Drive - Genesis.csv",
        "Sega - Game Gear.csv", "Sega - Master System - Mark III.csv", "Sega - Saturn.csv",
        "Sega - Dreamcast.csv", "Sega - 32X.csv", "Sega - Mega CD & Sega CD.csv",
        "NEC - PC Engine - TurboGrafx-16.csv", "Atari - Atari 2600.csv", "Atari - Atari 5200.csv",
        "Atari - Atari 7800.csv", "Panasonic - 3DO Interactive Multiplayer.csv",
        "Bandai - WonderSwan.csv", "Bandai - WonderSwan Color.csv", "SNK - NeoGeo Pocket.csv",
        "SNK - NeoGeo Pocket Color.csv"
    ];

    private static readonly IReadOnlyDictionary<string, string> PlatformFiles =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["gba"] = CsvFiles[0], ["gb"] = CsvFiles[1], ["gbc"] = CsvFiles[2],
            ["nds"] = CsvFiles[3], ["ds"] = CsvFiles[3], ["3ds"] = CsvFiles[4], ["n3ds"] = CsvFiles[5],
            ["nes"] = CsvFiles[6], ["famicom"] = CsvFiles[6], ["snes"] = CsvFiles[7], ["sfc"] = CsvFiles[7],
            ["n64"] = CsvFiles[8], ["gc"] = CsvFiles[9], ["ngc"] = CsvFiles[9], ["gamecube"] = CsvFiles[9],
            ["wii"] = CsvFiles[10], ["wiiu"] = CsvFiles[11], ["psx"] = CsvFiles[12], ["ps1"] = CsvFiles[12],
            ["psp"] = CsvFiles[13], ["md"] = CsvFiles[14], ["genesis"] = CsvFiles[14], ["megadrive"] = CsvFiles[14],
            ["gg"] = CsvFiles[15], ["gamegear"] = CsvFiles[15], ["mastersystem"] = CsvFiles[16], ["sms"] = CsvFiles[16],
            ["saturn"] = CsvFiles[17], ["ss"] = CsvFiles[17], ["dc"] = CsvFiles[18], ["dreamcast"] = CsvFiles[18],
            ["32x"] = CsvFiles[19], ["sega32x"] = CsvFiles[19], ["segacd"] = CsvFiles[20], ["megacd"] = CsvFiles[20],
            ["pcengine"] = CsvFiles[21], ["pce"] = CsvFiles[21], ["tg16"] = CsvFiles[21],
            ["atari2600"] = CsvFiles[22], ["atari5200"] = CsvFiles[23], ["atari7800"] = CsvFiles[24],
            ["3do"] = CsvFiles[25], ["ws"] = CsvFiles[26], ["wonderswan"] = CsvFiles[26],
            ["wsc"] = CsvFiles[27], ["wonderswancolor"] = CsvFiles[27], ["ngp"] = CsvFiles[28], ["ngpc"] = CsvFiles[29]
        };

    private static readonly string[] ArcadeCsvFiles = ["arcade.csv"];

    public static IReadOnlyList<string> GetCsvFileNames(string platformId) =>
        platformId.Equals("arcade", StringComparison.OrdinalIgnoreCase)
            ? ArcadeCsvFiles
            : PlatformFiles.TryGetValue(platformId.Trim(), out var fileName)
                ? [fileName] : [];

    public RomNameCnResult ApplyLocalTables(IList<GameMetadata> games)
    {
        var applied = 0;
        var loaded = 0;
        var missingPlatforms = new List<string>();
        var unmatched = 0;
        foreach (var group in games.GroupBy(game =>
                     string.IsNullOrWhiteSpace(game.PlatformId) ? "unknown" : game.PlatformId.Trim(),
                     StringComparer.OrdinalIgnoreCase))
        {
            if (group.Key.Equals("unknown", StringComparison.OrdinalIgnoreCase))
            {
                missingPlatforms.Add(GameMetadataManager.UiText.Get("Legacy_0578"));
                unmatched += group.Count();
                continue;
            }
            var fileNames = GetCsvFileNames(group.Key);
            if (fileNames.Count == 0)
            {
                missingPlatforms.Add(group.Key);
                unmatched += group.Count();
                continue;
            }
            var existingPaths = fileNames
                .Select(fileName => Path.Combine(_directory, fileName))
                .Where(File.Exists).ToArray();
            if (existingPaths.Length == 0)
            {
                missingPlatforms.Add(group.Key);
                unmatched += group.Count();
                continue;
            }
            var table = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var path in existingPaths)
            {
                foreach (var entry in LoadTable(path))
                    table.TryAdd(entry.Key, entry.Value);
                loaded++;
            }
            foreach (var game in group)
            {
                // Prefer the scanner's explicit filename, then fall back to the ROM path.
                // RomNameCN tables identify ROMs by their base filename without extension.
                var romFileName = GetRomBaseName(game.FileName);
                if (string.IsNullOrWhiteSpace(romFileName))
                    romFileName = GetRomBaseName(game.RomPath);
                var mapped = LookupRomNameCn(table, romFileName, game.Name);
                if (string.IsNullOrWhiteSpace(mapped)) { unmatched++; continue; }
                if (!string.Equals(game.Name, mapped, StringComparison.Ordinal))
                {
                    game.Name = mapped;
                    applied++;
                }
                // ScreenScraper uses this flag to protect localized names from
                // being replaced by the provider's default-language title.
                game.HasLocalizedName = true;
            }
        }
        return new RomNameCnResult(applied, loaded, missingPlatforms.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            0, 0, 0, unmatched);
    }

    private static string[] ParseCsvRow(string line)
    {
        var fields = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"')
            {
                if (quoted && i + 1 < line.Length && line[i + 1] == '"') { field.Append('"'); i++; }
                else quoted = !quoted;
            }
            else if (c == ',' && !quoted) { fields.Add(field.ToString()); field.Clear(); }
            else field.Append(c);
        }
        fields.Add(field.ToString());
        return fields.ToArray();
    }

    private static Dictionary<string, string> LoadTable(string path)
    {
        var table = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using var reader = new StringReader(File.ReadAllText(path, Encoding.UTF8));
        var header = reader.ReadLine();
        if (header is null) return table;

        var columns = ParseCsvRow(header)
            .Select(value => value.Trim().TrimStart('\uFEFF'))
            .ToArray();
        var mameNameIndex = Array.FindIndex(columns, value =>
            value.Equals("MAME Name", StringComparison.OrdinalIgnoreCase));
        var englishNameIndex = Array.FindIndex(columns, value =>
            value.Equals("EN Name", StringComparison.OrdinalIgnoreCase));
        var chineseNameIndex = Array.FindIndex(columns, value =>
            value.Equals("CN Name", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("Name CN", StringComparison.OrdinalIgnoreCase));

        // Arcade tables use MAME short name, English title, and Chinese title.
        // Console tables use the regular two-column Name EN / Name CN format.
        var isArcadeTable = mameNameIndex >= 0 && englishNameIndex >= 0 && chineseNameIndex >= 0;
        var keyIndex = isArcadeTable ? mameNameIndex : 0;
        var aliasIndex = isArcadeTable ? englishNameIndex : -1;
        var valueIndex = chineseNameIndex >= 0 ? chineseNameIndex : 1;

        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var fields = ParseCsvRow(line);
            if (fields.Length <= Math.Max(keyIndex, valueIndex) ||
                (aliasIndex >= 0 && fields.Length <= aliasIndex)) continue;

            var chinese = fields[valueIndex].Trim();
            if (!HasChinese(chinese)) continue;
            var mapped = ToSimplifiedChinese(chinese);

            AddTableKey(table, fields[keyIndex], mapped);
            if (aliasIndex >= 0)
                AddTableKey(table, fields[aliasIndex], mapped);
        }
        return table;
    }

    private static void AddTableKey(Dictionary<string, string> table, string key, string chinese)
    {
        var normalized = NormalizeRomNameKey(key.TrimStart('\uFEFF'));
        if (normalized.Length > 0)
            table.TryAdd(normalized, chinese);
    }

    private static bool HasChinese(string value) => value.Any(c => c >= '\u3400' && c <= '\u9FFF');
    private static string NormalizeRomNameKey(string value) => Regex.Replace(value.Trim(), @"\s+", " ");
    private static string NormalizeRomNameWithoutRegion(string value) =>
        NormalizeRomNameKey(Regex.Replace(value, @"\s*[（(\[].*?[）)\]]", ""));
    private static string NormalizeRomNameColonHyphen(string value) =>
        NormalizeRomNameKey(Regex.Replace(value, @"\s*:\s*", " - "));

    private static string GetRomBaseName(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        var normalized = path.Trim().Replace('/', Path.DirectorySeparatorChar)
            .Replace('\\', Path.DirectorySeparatorChar);
        return NormalizeRomNameKey(Path.GetFileNameWithoutExtension(normalized));
    }

    private static string? FindUniqueMatch(Dictionary<string, string> table, string key, Func<string, string> normalize)
    {
        var matches = table.Where(entry => normalize(entry.Key).Equals(key, StringComparison.OrdinalIgnoreCase))
            .Select(entry => entry.Value).Distinct(StringComparer.OrdinalIgnoreCase).Take(2).ToList();
        return matches.Count == 1 ? matches[0] : null;
    }

    private static string? LookupRomNameCn(Dictionary<string, string> table, params string[] candidates)
    {
        foreach (var candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate)) continue;
            if (table.TryGetValue(NormalizeRomNameKey(candidate), out var value)) return value;
        }
        foreach (var candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate)) continue;
            var value = FindUniqueMatch(table, NormalizeRomNameColonHyphen(candidate), NormalizeRomNameColonHyphen);
            if (value is not null) return value;
        }
        foreach (var candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate)) continue;
            var key = NormalizeRomNameWithoutRegion(candidate);
            if (key.Length == 0) continue;
            var value = FindUniqueMatch(table, key, NormalizeRomNameWithoutRegion);
            if (value is not null) return value;
        }
        return null;
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    private static extern int LCMapStringEx(string localeName, uint mapFlags, string source, int sourceLength,
        StringBuilder? destination, int destinationLength, IntPtr versionInfo, IntPtr reserved, IntPtr sortHandle);

    private static string ToSimplifiedChinese(string value)
    {
        const uint LCMAP_SIMPLIFIED_CHINESE = 0x02000000;
        var length = LCMapStringEx("zh-CN", LCMAP_SIMPLIFIED_CHINESE, value, value.Length,
            null, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (length <= 0) return value;
        var result = new StringBuilder(length);
        var written = LCMapStringEx("zh-CN", LCMAP_SIMPLIFIED_CHINESE, value, value.Length,
            result, result.Capacity, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        return written > 0 ? result.ToString(0, written) : value;
    }
}

public sealed record RomNameCnResult(int Applied, int TablesLoaded, IReadOnlyList<string> MissingPlatforms,
    int AmbiguousRows, int MatchedByRomFile, int MatchedByDisplayName, int UnmatchedGames)
{
    public int TablesMissing => MissingPlatforms.Count;
}
