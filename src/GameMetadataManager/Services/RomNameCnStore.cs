using Microsoft.VisualBasic.FileIO;
using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

public sealed class RomNameCnStore
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(45) };
    private static readonly IReadOnlyDictionary<string, string> SourceFiles =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["nes"] = "Nintendo - Nintendo Entertainment System.csv",
            ["fds"] = "Nintendo - Family Computer Disk System.csv",
            ["snes"] = "Nintendo - Super Nintendo Entertainment System.csv",
            ["sufami"] = "Nintendo - Sufami Turbo.csv",
            ["gb"] = "Nintendo - Game Boy.csv",
            ["gbc"] = "Nintendo - Game Boy Color.csv",
            ["gba"] = "Nintendo - Game Boy Advance.csv",
            ["nds"] = "Nintendo - Nintendo DS.csv",
            ["3ds"] = "Nintendo - Nintendo 3DS.csv",
            ["n3ds"] = "Nintendo - New Nintendo 3DS.csv",
            ["n64"] = "Nintendo - Nintendo 64.csv",
            ["gc"] = "Nintendo - GameCube.csv",
            ["wii"] = "Nintendo - Wii.csv",
            ["wiiu"] = "Nintendo - Wii U.csv",
            ["virtualboy"] = "Nintendo - Virtual Boy.csv",
            ["gameandwatch"] = "Nintendo - Game & Watch.csv",
            ["pokemonmini"] = "Nintendo - Pokemon Mini.csv",
            ["megadrive"] = "Sega - Mega Drive - Genesis.csv",
            ["gamegear"] = "Sega - Game Gear.csv",
            ["mastersystem"] = "Sega - Master System - Mark III.csv",
            ["32x"] = "Sega - 32X.csv",
            ["segacd"] = "Sega - Mega CD & Sega CD.csv",
            ["saturn"] = "Sega - Saturn.csv",
            ["dreamcast"] = "Sega - Dreamcast.csv",
            ["psx"] = "Sony - PlayStation.csv",
            ["psp"] = "Sony - PlayStation Portable.csv",
            ["pcengine"] = "NEC - PC Engine - TurboGrafx-16.csv",
            ["pcenginecd"] = "NEC - PC Engine CD & TurboGrafx CD.csv",
            ["supergrafx"] = "NEC - PC Engine SuperGrafx.csv",
            ["ngp"] = "SNK - NeoGeo Pocket.csv",
            ["ngpc"] = "SNK - NeoGeo Pocket Color.csv",
            ["arcade"] = "Arcade - NEOGEO.csv",
            ["cps1"] = "Arcade - CPS1.csv",
            ["cps2"] = "Arcade - CPS2.csv",
            ["cps3"] = "Arcade - CPS3.csv",
            ["atari2600"] = "Atari - Atari 2600.csv",
            ["atari5200"] = "Atari - Atari 5200.csv",
            ["atari7800"] = "Atari - Atari 7800.csv",
            ["wonderswan"] = "Bandai - WonderSwan.csv",
            ["wonderswancolor"] = "Bandai - WonderSwan Color.csv",
            ["msx"] = "Microsoft - MSX.csv",
            ["msx2"] = "Microsoft - MSX2.csv",
            ["3do"] = "Panasonic - 3DO Interactive Multiplayer.csv"
        };

    // 首次初始化时准备整个 ROM Name CN 平台表库；后续仅补齐缺失文件。
    public async Task<int> EnsureTablesAsync(IEnumerable<string> platformIds, CancellationToken token = default) =>
        await DownloadTablesAsync(SourceFiles.Keys.Where(id => !File.Exists(Path.Combine(AppPaths.RomNameCnDirectory, id + ".csv"))), token);

    // 手动更新时刷新全部已支持平台，下载失败不会覆盖已有文件。
    public async Task<int> UpdateTablesAsync(IEnumerable<string> platformIds, CancellationToken token = default) =>
        await DownloadTablesAsync(SourceFiles.Keys, token);

    private static async Task<int> DownloadTablesAsync(IEnumerable<string> platformIds, CancellationToken token)
    {
        Directory.CreateDirectory(AppPaths.RomNameCnDirectory);
        var downloaded = 0;
        foreach (var id in platformIds.Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            token.ThrowIfCancellationRequested();
            if (!SourceFiles.TryGetValue(id, out var sourceName)) continue;
            var uri = "https://raw.githubusercontent.com/yingw/rom-name-cn/master/" + Uri.EscapeDataString(sourceName);
            using var response = await Http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound) continue;
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsByteArrayAsync(token);
            if (content.Length == 0) continue;
            var destination = Path.Combine(AppPaths.RomNameCnDirectory, id + ".csv");
            var temporary = destination + ".download";
            try
            {
                await File.WriteAllBytesAsync(temporary, content, token);
                File.Move(temporary, destination, true);
                downloaded++;
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }
        return downloaded;
    }

    public RomNameCnResult ApplyLocalTables(IList<GameMetadata> games)
    {
        var applied = 0;
        var loaded = 0;
        var missingPlatforms = new List<string>();
        var ambiguous = 0;
        var matchedByRomFile = 0;
        var matchedByDisplayName = 0;
        var unmatched = 0;

        foreach (var group in games
            .Where(game => !string.IsNullOrWhiteSpace(game.PlatformId) &&
                !game.PlatformId.Equals("unknown", StringComparison.OrdinalIgnoreCase))
            .GroupBy(game => game.PlatformId, StringComparer.OrdinalIgnoreCase))
        {
            var path = Path.Combine(AppPaths.RomNameCnDirectory, group.Key + ".csv");
            if (!File.Exists(path))
            {
                missingPlatforms.Add(group.Key);
                unmatched += group.Count();
                continue;
            }

            var entries = ReadCsv(path);
            loaded++;
            ambiguous += entries.AmbiguousRows;

            foreach (var game in group)
            {
                // Name EN 对应 ROM 文件名（不含扩展名），不是 gamelist.xml 中的显示名称。
                // 先使用 ROM 文件名精确匹配，再移除地区/版本括号；最后才尝试显示名称。
                var romFile = string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName;
                var romStem = NormalizeTitle(NormalizeStem(romFile));
                var romStemWithoutTags = NormalizeTitle(RemoveParenthesizedTags(romStem));
                var displayName = NormalizeTitle(game.Name);
                var displayNameWithoutTags = NormalizeTitle(RemoveParenthesizedTags(displayName));

                string? translated = null;
                var matched = false;
                var matchedByFile = false;
                if (romStem.Length > 0 && entries.ByEnglishTitle.TryGetValue(romStem, out translated))
                {
                    matched = true;
                    matchedByFile = true;
                }
                else if (romStemWithoutTags.Length > 0 &&
                         entries.ByEnglishTitle.TryGetValue(romStemWithoutTags, out translated))
                {
                    matched = true;
                    matchedByFile = true;
                }
                else if (displayName.Length > 0 &&
                         entries.ByEnglishTitle.TryGetValue(displayName, out translated))
                {
                    matched = true;
                }
                else if (displayNameWithoutTags.Length > 0 &&
                         entries.ByEnglishTitle.TryGetValue(displayNameWithoutTags, out translated))
                {
                    matched = true;
                }

                if (!matched || string.IsNullOrWhiteSpace(translated))
                {
                    unmatched++;
                    continue;
                }

                if (!string.Equals(game.Name, translated, StringComparison.Ordinal))
                {
                    game.Name = translated;
                    applied++;
                }
                if (matchedByFile) matchedByRomFile++;
                else matchedByDisplayName++;
            }
        }

        return new RomNameCnResult(applied, loaded, missingPlatforms, ambiguous,
            matchedByRomFile, matchedByDisplayName, unmatched);
    }

    private static CsvNameTable ReadCsv(string path)
    {
        using var parser = new TextFieldParser(path, System.Text.Encoding.UTF8)
        {
            TextFieldType = FieldType.Delimited,
            HasFieldsEnclosedInQuotes = true,
            TrimWhiteSpace = true
        };
        parser.SetDelimiters(",");

        if (parser.EndOfData)
            return new CsvNameTable(
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase), 0);

        var first = parser.ReadFields() ?? [];
        // 官方 CSV 表头为：Name EN,Name CN
        var englishIndex = FindHeader(first, ["nameen", "englishname", "rom", "filename", "romfile", "romname", "file"]);
        var chineseIndex = FindHeader(first, ["namecn", "chinesename", "cnname", "name", "title", "translatedname"]);
        var hasHeader = englishIndex >= 0 && chineseIndex >= 0;
        if (!hasHeader)
        {
            englishIndex = 0;
            chineseIndex = 1;
        }

        var rows = new List<(string EnglishTitle, string Name)>();
        var ambiguous = 0;

        void AddRow(string[] fields)
        {
            if (fields.Length <= Math.Max(englishIndex, chineseIndex)) return;
            var englishTitle = NormalizeTitle(fields[englishIndex]);
            var name = fields[chineseIndex].Trim();
            if (englishTitle.Length == 0 || name.Length == 0) return;
            rows.Add((englishTitle, name));
        }

        if (!hasHeader) AddRow(first);
        while (!parser.EndOfData)
        {
            var fields = parser.ReadFields();
            if (fields is not null) AddRow(fields);
        }

        var byEnglishTitle = BuildUniqueMap(rows, row => row.EnglishTitle, ref ambiguous);
        return new CsvNameTable(byEnglishTitle, ambiguous);
    }

    private static int FindHeader(string[] fields, IReadOnlyCollection<string> names)
    {
        for (var index = 0; index < fields.Length; index++)
        {
            var header = fields[index].Trim().TrimStart('\uFEFF')
                .Replace("_", "", StringComparison.Ordinal)
                .Replace("-", "", StringComparison.Ordinal)
                .Replace(" ", "", StringComparison.Ordinal)
                .ToLowerInvariant();
            if (names.Contains(header, StringComparer.OrdinalIgnoreCase))
                return index;
        }
        return -1;
    }

    private static Dictionary<string, string> BuildUniqueMap(
        IReadOnlyList<(string EnglishTitle, string Name)> rows,
        Func<(string EnglishTitle, string Name), string> keySelector,
        ref int ambiguous)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var group in rows.GroupBy(keySelector, StringComparer.OrdinalIgnoreCase))
        {
            var names = group.Select(row => row.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (names.Length == 1)
                result[group.Key] = names[0];
            else
                ambiguous++;
        }
        return result;
    }

    private static string NormalizeFileName(string value) =>
        Path.GetFileName(value.Replace('\\', '/')).Trim();

    private static string NormalizeStem(string value) =>
        Path.GetFileNameWithoutExtension(NormalizeFileName(value)).Trim();
    
    private static string NormalizeTitle(string value) =>
        string.Join(" ", value.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .Normalize(System.Text.NormalizationForm.FormKC);

    private static string RemoveParenthesizedTags(string value) =>
        System.Text.RegularExpressions.Regex.Replace(value, @"\s*\([^)]*\)", "").Trim();

    private sealed record CsvNameTable(
        Dictionary<string, string> ByEnglishTitle,
        int AmbiguousRows);
}

public sealed record RomNameCnResult(
    int Applied,
    int TablesLoaded,
    IReadOnlyList<string> MissingPlatforms,
    int AmbiguousRows,
    int MatchedByRomFile,
    int MatchedByDisplayName,
    int UnmatchedGames)
{
    public int TablesMissing => MissingPlatforms.Count;
}
