using System.Text;
using System.Text.RegularExpressions;
using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Shared title normalization, candidate expansion and fuzzy scoring used by
/// metadata providers. Original titles are retained; only recognized ROM
/// release tags are removed when generating additional search candidates.
/// </summary>
public static class GameNameMatcher
{
    private static readonly Regex TitleDecorationRegex =
        new(@"[\[\(]([^\]\)]*)[\]\)]", RegexOptions.Compiled);

    private static readonly Regex SeparatorsRegex =
        new(@"[_\.]+", RegexOptions.Compiled);

    private static readonly Regex NonTitleCharactersRegex =
        new(@"[^\p{L}\p{N}]+", RegexOptions.Compiled);

    private static readonly Regex WhitespaceRegex =
        new(@"\s+", RegexOptions.Compiled);

    private static readonly HashSet<string> RegionTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "USA", "US", "Europe", "EUR", "Japan", "JP", "World", "Asia", "Korea", "KR",
        "Australia", "AUS", "Brazil", "Canada", "China", "Taiwan", "France", "Germany",
        "Italy", "Spain", "Netherlands", "Sweden", "United Kingdom", "UK"
    };

    private static readonly HashSet<string> DumpTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "!", "b", "h", "o", "p", "t", "f", "a", "tr", " overdump", "bad dump",
        "good dump", "unlicensed", "unl", "pirate", "hack", "proto", "prototype",
        "beta", "sample", "demo", "preview", "aftermarket"
    };

    /// <summary>
    /// Creates ordered search terms. The original title is kept first so
    /// providers can prefer exact regional/revision matches; cleaned variants
    /// follow as fallbacks.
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
    /// Returns the original title in a search-friendly form followed by
    /// variants with recognized release metadata removed. Meaningful
    /// parenthetical subtitles are deliberately preserved.
    /// </summary>
    public static IReadOnlyList<string> BuildTitleCandidates(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return [];
        var candidates = new List<string>();
        void Add(string candidate)
        {
            var cleaned = CleanTitle(candidate);
            if (cleaned.Length >= 2 &&
                !candidates.Contains(cleaned, StringComparer.OrdinalIgnoreCase))
                candidates.Add(cleaned);
        }

        Add(value);
        var withoutReleaseTags = TitleDecorationRegex.Replace(value, match =>
            IsReleaseTag(match.Groups[1].Value) ? " " : match.Value);
        Add(withoutReleaseTags);

        // Language packs are often written as (En,Fr,De,Es,It,Nl).
        // Remove only groups made entirely of recognized language codes.
        var withoutLanguageTags = TitleDecorationRegex.Replace(withoutReleaseTags, match =>
            IsLanguageTag(match.Groups[1].Value) ? " " : match.Value);
        Add(withoutLanguageTags);

        // ROM filenames frequently append release/language markers without
        // parentheses (for example "Crisis Core Final Fantasy VII Chinese",
        // "Ridge Racer 2 EU" or "Patapon CN"). Keep the original query first,
        // then progressively remove only recognized trailing tags so the
        // provider can still find the canonical database title.
        var withoutTrailingTags = StripTrailingReleaseTags(withoutLanguageTags);
        Add(withoutTrailingTags);

        return candidates;
    }

    private static string StripTrailingReleaseTags(string value)
    {
        var result = value.Trim();
        var suffixTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "USA", "US", "EU", "EUR", "Europe", "JP", "Japan", "World",
            "Asia", "CN", "CHN", "China", "Chinese", "CHS", "CHT",
            "SimplifiedChinese", "TraditionalChinese", "En", "English",
            "Fr", "French", "De", "German", "Es", "Spanish", "It",
            "Italian", "Ja", "Japanese", "Ko", "Korean", "RevA", "RevB"
        };

        while (true)
        {
            var match = Regex.Match(result, @"(?:[\s._-]+|(?<=[0-9]))(?<tag>[\p{L}0-9]+)$");
            if (!match.Success || !suffixTags.Contains(match.Groups["tag"].Value))
                break;
            result = result[..match.Index].TrimEnd();
        }
        return result;
    }

    /// <summary>Normalizes punctuation and spacing without deleting subtitles.</summary>
    public static string CleanTitle(string value)
    {
        var cleaned = SeparatorsRegex.Replace(value, " ");
        cleaned = NonTitleCharactersRegex.Replace(cleaned, " ");
        return WhitespaceRegex.Replace(cleaned, " ").Trim();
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
    /// Builds provider query variants for explicit fuzzy search. The full
    /// phrase is always searched first, followed by each meaningful title word.
    /// </summary>
    public static IReadOnlyList<string> BuildFuzzySearchTerms(
        string searchTerm, int maximumTokenTerms = 5)
    {
        if (string.IsNullOrWhiteSpace(searchTerm)) return [];
        var terms = new List<string>();
        void Add(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            var term = value.Trim();
            if (term.Length >= 2 &&
                !terms.Contains(term, StringComparer.OrdinalIgnoreCase))
                terms.Add(term);
        }

        Add(searchTerm);
        var ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "the", "and", "for", "with", "from", "into", "onto", "over",
            "under", "this", "that", "a", "an", "of", "to", "in", "on", "at", "by"
        };
        var tokenCount = 0;
        foreach (var title in BuildTitleCandidates(searchTerm))
        {
            foreach (var token in Regex.Split(CleanTitle(title), @"[^\p{L}\p{N}]+"))
            {
                if (token.Length < 3 || ignored.Contains(token)) continue;
                Add(token);
                tokenCount++;
                if (tokenCount >= maximumTokenTerms) return terms;
            }
        }

        return terms;
    }

    /// <summary>
    /// Permissive ranking used only by explicit fuzzy search. Unlike automatic
    /// match validation, a single meaningful query word can match within a
    /// longer candidate title. Installment markers still reduce unrelated hits.
    /// </summary>
    public static double ScoreFuzzySearch(
        string searchTerm, IEnumerable<string> candidateTitles)
    {
        if (string.IsNullOrWhiteSpace(searchTerm)) return 0;
        var titles = candidateTitles
            .Where(title => !string.IsNullOrWhiteSpace(title))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (titles.Length == 0) return 0;

        var ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "the", "and", "for", "with", "from", "into", "onto", "over",
            "under", "this", "that", "a", "an", "of", "to", "in", "on", "at", "by"
        };
        var queryTokens = Tokenize(CleanTitle(searchTerm))
            .Where(token => token.Length >= 3 && !ignored.Contains(token))
            .ToArray();
        if (queryTokens.Length == 0)
        {
            var normalizedQuery = NormalizeTitle(searchTerm);
            return titles.Any(title => NormalizeTitle(title).Contains(
                normalizedQuery, StringComparison.Ordinal)) ? 0.85 : 0;
        }

        var hasInstallmentMarker = Regex.IsMatch(
            searchTerm,
            @"(?<![\p{L}\p{N}])(?:\d+(?:st|nd|rd|th)?|ii|iii|iv|v|vi|vii|viii|ix|x)(?![\p{L}\p{N}])",
            RegexOptions.IgnoreCase);

        return titles.Select(title =>
        {
            var candidateTokens = Tokenize(CleanTitle(title));
            if (candidateTokens.Count == 0) return 0d;

            bool Matches(string queryToken, string candidateToken) =>
                candidateToken.Equals(queryToken, StringComparison.Ordinal) ||
                (queryToken.Length >= 3 &&
                 candidateToken.StartsWith(queryToken, StringComparison.Ordinal));

            var matchedQueryTokens = queryTokens
                .Count(query => candidateTokens.Any(candidate => Matches(query, candidate)));
            var matchedCandidateTokens = candidateTokens
                .Count(candidate => queryTokens.Any(query => Matches(query, candidate)));
            var queryCoverage = (double)matchedQueryTokens / queryTokens.Length;
            var candidateCoverage = (double)matchedCandidateTokens / candidateTokens.Count;
            var tokenScore = queryCoverage * 0.80 + candidateCoverage * 0.20;
            var fullTitleScore = Score(searchTerm, title);
            var score = Math.Max(tokenScore, fullTitleScore);

            if (hasInstallmentMarker &&
                !HasCompatibleSequelMarkers(searchTerm, title))
                score *= 0.35;

            return score;
        }).DefaultIfEmpty(0).Max();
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

        // A parenthetical "(Chinese)" marker identifies a localized ROM
        // release, not a different game title. Ignore it in every shared
        // title comparison while preserving the original filename elsewhere.
        normalized = TitleDecorationRegex.Replace(normalized, match =>
            IsChineseLanguageTag(match.Groups[1].Value) ? " " : match.Value);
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

    private static bool IsReleaseTag(string value)
    {
        var tag = WhitespaceRegex.Replace(value.Trim(), " ");
        if (RegionTags.Contains(tag) || DumpTags.Contains(tag)) return true;

        // ROM sets may list multiple regions in one parenthetical tag,
        // for example "(USA, Australia)". Remove the group only when every
        // comma-separated item is a known region; meaningful subtitles such
        // as "(Black Hole Rising)" remain untouched.
        var regionParts = tag.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (regionParts.Length > 1 && regionParts.All(RegionTags.Contains)) return true;

        if (IsChineseLanguageTag(tag) || IsLanguageTag(tag)) return true;
        if (Regex.IsMatch(tag, @"^(?:Rev(?:ision)?\s*[A-Z0-9]+|v(?:ersion)?\s*\d+(?:[._-]\d+)*|Disc?\s*\d+|Disk\s*\d+|CD\s*\d+|Side\s*[AB])$", RegexOptions.IgnoreCase))
            return true;
        return false;
    }

    private static bool IsChineseLanguageTag(string value)
    {
        var tag = Regex.Replace(value.Trim(), @"[\s_-]+", " ");
        return tag.Equals("Chinese", StringComparison.OrdinalIgnoreCase) ||
               tag.Equals("Simplified Chinese", StringComparison.OrdinalIgnoreCase) ||
               tag.Equals("Traditional Chinese", StringComparison.OrdinalIgnoreCase) ||
               tag.Equals("CHS", StringComparison.OrdinalIgnoreCase) ||
               tag.Equals("CHT", StringComparison.OrdinalIgnoreCase) ||
               tag.Equals("ZH", StringComparison.OrdinalIgnoreCase) ||
               tag.Equals("ZH CN", StringComparison.OrdinalIgnoreCase) ||
               tag.Equals("ZH TW", StringComparison.OrdinalIgnoreCase) ||
               tag is "\u4E2D\u6587" or "\u7B80\u4F53\u4E2D\u6587" or "\u7E41\u4F53\u4E2D\u6587" or "\u7E41\u9AD4\u4E2D\u6587" or "\u6C49\u5316" or "\u6C49\u5316\u7248";
    }

    private static bool IsLanguageTag(string value)
    {
        var tokens = Regex.Split(value.Trim(), @"[,/ +]+")
            .Where(token => token.Length > 0).ToArray();
        if (tokens.Length == 0) return false;
        var languages = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "En", "Fr", "De", "Es", "It", "Nl", "Pt", "Ru", "Ja", "Jp",
            "Zh", "Ko", "Sv", "No", "Da", "Fi", "Pl", "Cs", "Hu", "El",
            "Ar", "He", "Th", "Tr", "Ca", "Hr", "Sk", "Ro", "Bg", "Uk"
        };
        return tokens.All(languages.Contains);
    }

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
