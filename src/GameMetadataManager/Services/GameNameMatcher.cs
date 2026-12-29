using System.Text;
using System.Text.RegularExpressions;
using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Shared title normalization, search-term generation and fuzzy scoring used by
/// metadata providers. Parenthesized and square-bracketed content is removed
/// consistently before provider searches and title comparisons.
/// </summary>
public static class GameNameMatcher
{
    private static readonly Regex BracketedContentRegex =
        new(@"\([^()]*\)|\[[^\[\]]*\]", RegexOptions.Compiled);

    private static readonly Regex SeparatorsRegex =
        new(@"[_\.]+", RegexOptions.Compiled);

    private static readonly Regex NonTitleCharactersRegex =
        new(@"[^\p{L}\p{N}]+", RegexOptions.Compiled);

    private static readonly Regex WhitespaceRegex =
        new(@"\s+", RegexOptions.Compiled);

    /// <summary>
    /// Creates ordered search terms from normalized titles. Bracketed content
    /// is removed before any title is submitted to a provider.
    /// </summary>
    public static IReadOnlyList<string> BuildSearchTerms(
        GameMetadata game, string fallbackSearchTerm, string platformId)
    {
        var terms = new List<string>();
        void Add(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            foreach (var candidate in BuildTitleCandidates(value))
            {
                if (candidate.Length >= 2 &&
                    !terms.Contains(candidate, StringComparer.OrdinalIgnoreCase))
                    terms.Add(candidate);
            }
        }

        var romPath = string.IsNullOrWhiteSpace(game.RomPath) ? game.FileName : game.RomPath;
        var romName = Path.GetFileNameWithoutExtension(
            string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);
        Add(fallbackSearchTerm);
        Add(romName);
        var innerRomFileName = RomArchiveSupport.GetSingleRomEntryFileName(romPath);
        if (!string.IsNullOrWhiteSpace(innerRomFileName))
            Add(Path.GetFileNameWithoutExtension(innerRomFileName));
        Add(game.Name);

        if (platformId.Equals("arcade", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var title in MameMachineIndex.GetSearchTitleCandidates(romName))
                Add(title);
        }

        return terms;
    }

    /// <summary>
    /// Returns the single normalized search title after removing all
    /// parenthesized and square-bracketed content.
    /// </summary>
    public static IReadOnlyList<string> BuildTitleCandidates(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return [];
        var cleaned = CleanTitle(value);
        return cleaned.Length >= 2 ? [cleaned] : [];
    }

    /// <summary>
    /// Removes every parenthesized or square-bracketed segment, then normalizes
    /// separators and whitespace for provider search.
    /// </summary>
    public static string CleanTitle(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";

        var cleaned = RemoveBracketedContent(value);
        cleaned = SeparatorsRegex.Replace(cleaned, " ");
        cleaned = NonTitleCharactersRegex.Replace(cleaned, " ");
        return WhitespaceRegex.Replace(cleaned, " ").Trim();
    }

    public static string RemoveBracketedContent(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";

        var cleaned = value;
        string previous;
        do
        {
            previous = cleaned;
            cleaned = BracketedContentRegex.Replace(cleaned, "");
        } while (!string.Equals(previous, cleaned, StringComparison.Ordinal));

        cleaned = WhitespaceRegex.Replace(cleaned, " ").Trim();
        return Regex.Replace(cleaned, @"\\s+(?=\\.)", "");
    }

    /// <summary>
    /// Builds bounded fuzzy-search prefixes from every meaningful title token.
    /// This avoids missing candidates when the first word is a generic article
    /// or when the database title begins with a subtitle/alternate ordering.
    /// </summary>
    public static IReadOnlyList<string> BuildTokenPrefixes(
        IEnumerable<string> titleCandidates, int minimumTokenLength = 3, int maximumPrefixLength = 4)
    {
        var ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "the", "and", "for", "with", "from", "into", "onto", "over",
            "under", "this", "that", "a", "an", "of", "to", "in", "on", "at", "by"
        };
        return titleCandidates
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .SelectMany(value => Regex.Split(CleanTitle(value), @"[^\p{L}\p{N}]+"))
            .Where(token => token.Length >= minimumTokenLength && !ignored.Contains(token))
            .Select(token => NormalizeTitle(token))
            .Where(token => token.Length >= minimumTokenLength)
            .Select(token => token[..Math.Min(maximumPrefixLength, token.Length)])
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>
    /// Ranks candidates already returned by a provider for an explicit fuzzy
    /// search. This method never creates search queries or removes provider
    /// results; it only orders the returned candidates for manual review.
    /// </summary>
    public static double ScoreFuzzySearch(
        string searchTerm, IEnumerable<string> candidateTitles)
    {
        if (string.IsNullOrWhiteSpace(searchTerm)) return 0;
        var queryTokens = Tokenize(CleanTitle(searchTerm));
        if (queryTokens.Count == 0) return 0;

        var ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "the", "and", "for", "with", "from", "into", "onto", "over",
            "under", "this", "that", "a", "an", "of", "to", "in", "on", "at", "by"
        };
        queryTokens.RemoveWhere(token => ignored.Contains(token));
        if (queryTokens.Count == 0) return 0;

        var queryHasInstallment = Regex.IsMatch(
            CleanTitle(searchTerm),
            @"(?<![\p{L}\p{N}])(?:2k\d{2,4}|\d+(?:st|nd|rd|th)?|ii|iii|iv|v|vi|vii|viii|ix|x)(?![\p{L}\p{N}])",
            RegexOptions.IgnoreCase);

        return candidateTitles
            .Where(title => !string.IsNullOrWhiteSpace(title))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(title =>
            {
                var candidateTokens = Tokenize(CleanTitle(title));
                candidateTokens.RemoveWhere(token => ignored.Contains(token));
                if (candidateTokens.Count == 0) return 0d;

                var overlap = queryTokens.Intersect(candidateTokens, StringComparer.Ordinal).Count();
                var queryCoverage = (double)overlap / queryTokens.Count;
                var candidateCoverage = (double)overlap / candidateTokens.Count;
                var score = queryCoverage * 0.75 + candidateCoverage * 0.20;

                var normalizedQuery = NormalizeTitle(searchTerm);
                var normalizedCandidate = NormalizeTitle(title);
                if (normalizedQuery.Length >= 3 &&
                    normalizedCandidate.Contains(normalizedQuery, StringComparison.Ordinal))
                    score += 0.05;

                // A supplied installment marker is meaningful evidence. Do not
                // let a matching franchise word outrank a different sequel.
                if (queryHasInstallment &&
                    !HasCompatibleSequelMarkers(searchTerm, title))
                    score *= 0.20;

                return Math.Clamp(score, 0d, 1d);
            })
            .DefaultIfEmpty(0d)
            .Max();
    }

    /// <summary>Canonical comparison key used by local indexes and providers.</summary>
    public static string NormalizeTitle(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var normalized = value.Normalize(NormalizationForm.FormKC)
            .Replace("ō", "ou", StringComparison.OrdinalIgnoreCase)
            .Replace("ū", "uu", StringComparison.OrdinalIgnoreCase)
            .Replace("ā", "aa", StringComparison.OrdinalIgnoreCase)
            .Replace("ē", "ei", StringComparison.OrdinalIgnoreCase)
            .Replace("ī", "ii", StringComparison.OrdinalIgnoreCase);

        normalized = RemoveBracketedContent(normalized);
        normalized = WhitespaceRegex.Replace(normalized, " ").Trim();
        return new string(normalized.Where(char.IsLetterOrDigit)
            .Select(char.ToLowerInvariant).ToArray());
    }

    /// <summary>
    /// Rejects broad full-text search hits that share only a generic word with
    /// the requested title. A single-token candidate is retained only when
    /// that complete title token is present in the query (for example "Exit"
    /// as a related result for "Exit 2").
    /// </summary>
    public static bool IsPlausibleCandidate(
        IEnumerable<string> searchTerms, string primarySearchTitle,
        string primaryCandidateTitle, IEnumerable<string> candidateTitles)
    {
        var terms = searchTerms.Where(value => !string.IsNullOrWhiteSpace(value)).ToArray();
        if (string.IsNullOrWhiteSpace(primarySearchTitle) ||
            !HasCompatibleSequelMarkers(primarySearchTitle, primaryCandidateTitle))
            return false;
        return IsPlausibleCandidate(terms, candidateTitles);
    }

    public static bool IsPlausibleCandidate(
        IEnumerable<string> searchTerms, IEnumerable<string> candidateTitles)
    {
        // Keep sequel/installment identity intact. A title containing "2" or
        // "II" must not be treated as a match for the first game, and vice versa.
        // This is especially important for artwork databases whose autocomplete
        // endpoint also returns loosely related franchise entries.
        var ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "the", "and", "for", "with", "from", "into", "onto", "over",
            "under", "this", "that", "a", "an", "of", "to", "in", "on", "at", "by"
        };
        static string[] MeaningfulTokens(string value, HashSet<string> ignored) =>
            Regex.Split(CleanTitle(value).ToLowerInvariant(), @"[^\p{L}\p{N}]+")
                .Where(token => token.Length >= 2 && !ignored.Contains(token))
                .Distinct(StringComparer.Ordinal).ToArray();

        foreach (var term in searchTerms.Where(value => !string.IsNullOrWhiteSpace(value)))
        {
            var queryTokens = MeaningfulTokens(term, ignored);
            if (queryTokens.Length == 0) continue;
            var querySet = queryTokens.ToHashSet(StringComparer.Ordinal);
            foreach (var title in candidateTitles.Where(value => !string.IsNullOrWhiteSpace(value)))
            {
                if (!HasCompatibleSequelMarkers(term, title)) continue;
                if (Score(term, title) >= 0.88) return true;
                var candidateTokens = MeaningfulTokens(title, ignored);
                if (candidateTokens.Length == 0) continue;
                var overlap = candidateTokens.Count(querySet.Contains);
                if (candidateTokens.Length == 1 && candidateTokens[0].Length >= 4 && overlap == 1)
                    return true;
                if (overlap >= 2 &&
                    (double)overlap / queryTokens.Length >= 0.40 &&
                    (double)overlap / candidateTokens.Length >= 0.50)
                    return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Applies the shared title-plausibility and installment-identity rules to
    /// candidates from any provider. Provider adapters supply only the primary
    /// title and optional aliases; filtering remains provider-independent.
    /// </summary>
    public static IReadOnlyList<T> FilterPlausibleCandidates<T>(
        IEnumerable<T> candidates,
        IEnumerable<string> searchTerms,
        string primarySearchTitle,
        Func<T, string> getPrimaryTitle,
        Func<T, IEnumerable<string>>? getAlternateTitles = null)
    {
        var terms = searchTerms
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (terms.Length == 0 || string.IsNullOrWhiteSpace(primarySearchTitle))
            return [];

        return candidates.Where(candidate =>
        {
            var primaryTitle = getPrimaryTitle(candidate);
            if (string.IsNullOrWhiteSpace(primaryTitle)) return false;
            var titles = (getAlternateTitles?.Invoke(candidate) ?? [])
                .Append(primaryTitle)
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            return IsPlausibleCandidate(
                terms, primarySearchTitle, primaryTitle, titles);
        }).ToArray();
    }

    /// <summary>
    /// Prevents a title from matching a different numbered installment.
    /// Arabic numbers, ordinal numbers, common Roman numerals, and 2K-series
    /// identifiers are compared pairwise so every provider uses the same rule.
    /// </summary>
    public static bool HasCompatibleSequelMarkers(string requestedTitle, string candidateTitle)
    {
        static HashSet<string> Extract(string value)
        {
            var tokens = Regex.Split(CleanTitle(value).ToLowerInvariant(), @"[^\p{L}\p{N}]+")
                .Where(token => token.Length > 0).ToArray();
            var markers = new HashSet<string>(StringComparer.Ordinal);
            for (var index = 0; index < tokens.Length; index++)
            {
                var token = tokens[index];
                if (Regex.IsMatch(token, @"^\d+(?:st|nd|rd|th)?$"))
                {
                    markers.Add(Regex.Match(token, @"^\d+").Value);
                    continue;
                }
                if (Regex.IsMatch(token, @"^2k\d{2,4}$"))
                {
                    markers.Add(token);
                    continue;
                }
                if (index > 0 && token is ("ii" or "iii" or "iv" or "v" or "vi" or "vii" or "viii" or "ix" or "x"))
                {
                    markers.Add(token switch
                    {
                        "ii" => "2", "iii" => "3", "iv" => "4", "v" => "5",
                        "vi" => "6", "vii" => "7", "viii" => "8", "ix" => "9",
                        "x" => "10", _ => token
                    });
                }
            }
            return markers;
        }

        return Extract(requestedTitle).SetEquals(Extract(candidateTitle));
    }

    public static double Score(string left, string right)
    {
        if (!HasCompatibleSequelMarkers(left, right)) return 0;
        var a = NormalizeTitle(left);
        var b = NormalizeTitle(right);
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

    /// <summary>
    /// Scores a candidate against every generated query term and every known
    /// title/alias, returning the strongest comparison.
    /// </summary>
    public static double ScoreBest(
        IEnumerable<string> searchTerms, IEnumerable<string> candidateTitles)
    {
        var terms = searchTerms.Where(value => !string.IsNullOrWhiteSpace(value)).ToArray();
        var titles = candidateTitles.Where(value => !string.IsNullOrWhiteSpace(value)).ToArray();
        if (terms.Length == 0 || titles.Length == 0) return 0;
        return terms.SelectMany(term => titles, Score).DefaultIfEmpty(0).Max();
    }

    public static (T? Candidate, double Score, double RunnerUpScore) FindBest<T>(
        IEnumerable<T> candidates, IEnumerable<string> searchTerms, Func<T, string> getTitle)
        where T : class
    {
        var terms = searchTerms.Where(term => !string.IsNullOrWhiteSpace(term)).ToArray();
        var ranked = candidates.Select(candidate =>
        {
            var score = ScoreBest(terms, [getTitle(candidate)]);
            return (Candidate: candidate, Score: score);
        }).OrderByDescending(item => item.Score).ToArray();

        return ranked.Length == 0
            ? (null, 0, 0)
            : (ranked[0].Candidate, ranked[0].Score,
                ranked.Length > 1 ? ranked[1].Score : 0);
    }

    private static HashSet<string> Tokenize(string value) =>
        Regex.Split(CleanTitle(value).ToLowerInvariant(), @"[^\p{L}\p{N}]+")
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
