using System.Text.RegularExpressions;
using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Shared title normalization, candidate expansion and fuzzy scoring used by
/// every metadata provider. MAME short names are expanded through the bundled
/// offline machine index before remote title searches.
/// </summary>
public static class GameNameMatcher
{
    public static IReadOnlyList<string> BuildSearchTerms(
        GameMetadata game, string fallbackSearchTerm, string platformId)
    {
        var terms = new List<string>();
        void Add(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            var cleaned = CleanTitle(value);
            if (cleaned.Length >= 2 &&
                !terms.Contains(cleaned, StringComparer.OrdinalIgnoreCase))
                terms.Add(cleaned);
        }

        var romName = Path.GetFileNameWithoutExtension(
            string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);
        Add(fallbackSearchTerm);
        Add(romName);
        Add(game.Name);

        if (platformId.Equals("arcade", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var title in MameMachineIndex.GetSearchTitleCandidates(romName))
                Add(title);
        }

        return terms;
    }

    public static string CleanTitle(string value)
    {
        var cleaned = Regex.Replace(value, @"\[[^\]]*\]|\([^)]*\)", " ");
        cleaned = Regex.Replace(cleaned, @"[_\.]+", " ");
        cleaned = Regex.Replace(cleaned, @"[^\p{L}\p{N}]+", " ");
        return Regex.Replace(cleaned, @"\s+", " ").Trim();
    }

    public static double Score(string left, string right)
    {
        var a = Normalize(left);
        var b = Normalize(right);
        if (a.Length == 0 || b.Length == 0) return 0;
        if (a == b) return 1;
        if (Math.Min(a.Length, b.Length) < 4) return 0;

        var distance = LevenshteinDistance(a, b);
        var edit = 1d - (double)distance / Math.Max(a.Length, b.Length);
        var leftTokens = Tokenize(left);
        var rightTokens = Tokenize(right);
        var union = leftTokens.Union(rightTokens).Count();
        var token = union == 0 ? 0 : (double)leftTokens.Intersect(rightTokens).Count() / union;

        var contains = a.Contains(b, StringComparison.Ordinal) ||
                       b.Contains(a, StringComparison.Ordinal);
        var containment = contains
            ? (double)Math.Min(a.Length, b.Length) / Math.Max(a.Length, b.Length)
            : 0;

        return Math.Max(edit, Math.Max(token * 0.92, containment * 0.94));
    }

    public static (T? Candidate, double Score, double RunnerUpScore) FindBest<T>(
        IEnumerable<T> candidates, IEnumerable<string> searchTerms, Func<T, string> getTitle)
        where T : class
    {
        var terms = searchTerms.Where(term => !string.IsNullOrWhiteSpace(term)).ToArray();
        var ranked = candidates.Select(candidate =>
        {
            var title = getTitle(candidate);
            var score = terms.Select(term => Score(term, title)).DefaultIfEmpty(0).Max();
            return (Candidate: candidate, Score: score);
        }).OrderByDescending(item => item.Score).ToArray();

        return ranked.Length == 0
            ? (null, 0, 0)
            : (ranked[0].Candidate, ranked[0].Score,
                ranked.Length > 1 ? ranked[1].Score : 0);
    }

    private static string Normalize(string value) =>
        new(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static HashSet<string> Tokenize(string value) =>
        Regex.Split(value.ToLowerInvariant(), @"[^\p{L}\p{N}]+")
            .Where(token => token.Length >= 2).ToHashSet(StringComparer.Ordinal);

    private static int LevenshteinDistance(string a, string b)
    {
        var previous = Enumerable.Range(0, b.Length + 1).ToArray();
        var current = new int[b.Length + 1];
        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
                current[j] = Math.Min(
                    Math.Min(current[j - 1] + 1, previous[j] + 1),
                    previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            (previous, current) = (current, previous);
        }
        return previous[b.Length];
    }
}
