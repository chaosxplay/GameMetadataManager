using Microsoft.VisualBasic.FileIO;
using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

public sealed class RomNameCnStore
{
    public RomNameCnResult ApplyLocalTables(IList<GameMetadata> games)
    {
        var applied = 0;
        var loaded = 0;
        var missingPlatforms = new List<string>();
        var ambiguous = 0;

        foreach (var group in games
            .Where(game => !string.IsNullOrWhiteSpace(game.PlatformId) &&
                !game.PlatformId.Equals("unknown", StringComparison.OrdinalIgnoreCase))
            .GroupBy(game => game.PlatformId, StringComparer.OrdinalIgnoreCase))
        {
            var path = Path.Combine(AppPaths.RomNameCnDirectory, group.Key + ".csv");
            if (!File.Exists(path))
            {
                missingPlatforms.Add(group.Key);
                continue;
            }

            var entries = ReadCsv(path);
            loaded++;
            ambiguous += entries.AmbiguousRows;

            foreach (var game in group)
            {
                var fileName = NormalizeFileName(game.FileName);
                var stem = NormalizeStem(game.FileName);
                if (entries.ByFileName.TryGetValue(fileName, out var translated) ||
                    entries.ByStem.TryGetValue(stem, out translated))
                {
                    if (!string.IsNullOrWhiteSpace(translated) &&
                        !string.Equals(game.Name, translated, StringComparison.Ordinal))
                    {
                        game.Name = translated;
                        applied++;
                    }
                }
            }
        }

        return new RomNameCnResult(applied, loaded, missingPlatforms, ambiguous);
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
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase), 0);

        var first = parser.ReadFields() ?? [];
        var romIndex = FindHeader(first, ["rom", "filename", "romfile", "romname", "file"]);
        var nameIndex = FindHeader(first, ["name", "chinesename", "cnname", "title", "translatedname"]);
        var hasHeader = romIndex >= 0 && nameIndex >= 0;
        if (!hasHeader)
        {
            romIndex = 0;
            nameIndex = 1;
        }

        var rows = new List<(string FileName, string Stem, string Name)>();
        var ambiguous = 0;

        void AddRow(string[] fields)
        {
            if (fields.Length <= Math.Max(romIndex, nameIndex)) return;
            var fileName = NormalizeFileName(fields[romIndex]);
            var name = fields[nameIndex].Trim();
            if (fileName.Length == 0 || name.Length == 0) return;
            rows.Add((fileName, NormalizeStem(fileName), name));
        }

        if (!hasHeader) AddRow(first);
        while (!parser.EndOfData)
        {
            var fields = parser.ReadFields();
            if (fields is not null) AddRow(fields);
        }

        var byFileName = BuildUniqueMap(rows, row => row.FileName, ref ambiguous);
        var byStem = BuildUniqueMap(rows, row => row.Stem, ref ambiguous);
        return new CsvNameTable(byFileName, byStem, ambiguous);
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
        IReadOnlyList<(string FileName, string Stem, string Name)> rows,
        Func<(string FileName, string Stem, string Name), string> keySelector,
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
    
    private sealed record CsvNameTable(
        Dictionary<string, string> ByFileName,
        Dictionary<string, string> ByStem,
        int AmbiguousRows);
}

public sealed record RomNameCnResult(
    int Applied,
    int TablesLoaded,
    IReadOnlyList<string> MissingPlatforms,
    int AmbiguousRows)
{
    public int TablesMissing => MissingPlatforms.Count;
}
