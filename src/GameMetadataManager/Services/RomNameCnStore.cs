using GameMetadataManager.Domain;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace GameMetadataManager.Services;

public sealed class RomNameCnStore
{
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

    public static string? GetCsvFileName(string platformId) =>
        PlatformFiles.TryGetValue(platformId.Trim(), out var fileName) ? fileName : null;

    public async Task<int> EnsureTablesAsync(IEnumerable<string> platformIds, AppSettings settings, CancellationToken token = default)
    {
        Directory.CreateDirectory(AppPaths.RomNameCnDirectory);
        var required = platformIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => PlatformFiles.TryGetValue(id.Trim(), out var file) ? file : null)
            .Where(file => file is not null)
            .Cast<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var missing = required.Where(file =>
            !File.Exists(Path.Combine(AppPaths.RomNameCnDirectory, file))).ToArray();
        if (missing.Length == 0) return 0;
        return await DownloadTablesAsync(missing, settings, token);
    }

    public Task<int> UpdateTablesAsync(IEnumerable<string> platformIds, AppSettings settings, CancellationToken token = default) =>
        DownloadTablesAsync(CsvFiles, settings, token);

    private static async Task<int> DownloadTablesAsync(IEnumerable<string> files, AppSettings settings, CancellationToken token)
    {
        Directory.CreateDirectory(AppPaths.RomNameCnDirectory);
        using var http = NetworkHttpClientFactory.Create(settings, TimeSpan.FromSeconds(45));
        var downloaded = 0;
        var failures = new List<string>();
        foreach (var fileName in files.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            token.ThrowIfCancellationRequested();
            var destination = Path.Combine(AppPaths.RomNameCnDirectory, fileName);
            var temporary = destination + ".download";
            try
            {
                var url = "https://raw.githubusercontent.com/yingw/rom-name-cn/master/" + Uri.EscapeDataString(fileName);
                var csv = await http.GetStringAsync(url, token);
                if (string.IsNullOrWhiteSpace(csv) || !csv.Contains(',')) throw new InvalidDataException("CSV 内容为空或格式无效。");
                await File.WriteAllTextAsync(temporary, csv, new UTF8Encoding(false), token);
                File.Move(temporary, destination, true);
                downloaded++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failures.Add(fileName + "：" + ex.Message);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        if (failures.Count > 0)
            throw new InvalidOperationException($"ROM Name CN 下载完成，但有 {failures.Count} 个文件失败。\n" + string.Join("\n", failures));
        return downloaded;
    }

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
                missingPlatforms.Add("未识别平台");
                unmatched += group.Count();
                continue;
            }
            if (!PlatformFiles.TryGetValue(group.Key, out var fileName))
            {
                missingPlatforms.Add(group.Key);
                unmatched += group.Count();
                continue;
            }
            var path = Path.Combine(AppPaths.RomNameCnDirectory, fileName);
            if (!File.Exists(path))
            {
                missingPlatforms.Add(group.Key);
                unmatched += group.Count();
                continue;
            }
            var table = LoadTable(path);
            loaded++;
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
        _ = reader.ReadLine(); // Skyscraper GUI skips the CSV header.
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var fields = ParseCsvRow(line);
            if (fields.Length < 2) continue;
            var english = NormalizeRomNameKey(fields[0].TrimStart('\uFEFF'));
            var chinese = fields[1].Trim();
            if (english.Length > 0 && HasChinese(chinese))
                table[english] = ToSimplifiedChinese(chinese);
        }
        return table;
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
