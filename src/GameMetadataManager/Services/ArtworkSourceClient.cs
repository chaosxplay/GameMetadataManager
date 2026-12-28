using System.Net;
using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;
using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Direct artwork integrations that do not require API credentials.
/// GitHub Raw uses the official libretro-thumbnails repository layout.
/// </summary>
public static class ArtworkSourceClient
{
    // Cache Libretro directory indexes so fuzzy fallback does not issue one
    // GitHub API request per game. Exact raw-path probes remain the fast path.
    private static readonly ConcurrentDictionary<string, string[]> LibretroDirectoryCache =
        new(StringComparer.OrdinalIgnoreCase);
    private static readonly SemaphoreSlim LibretroDirectoryCacheGate = new(1, 1);
    private static readonly ConcurrentDictionary<string, string[]> LibretroRepositoryTreeCache =
        new(StringComparer.OrdinalIgnoreCase);

    private static readonly IReadOnlyDictionary<string, string> LibretroRepositories =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["fc"] = "Nintendo_-_Nintendo_Entertainment_System",
            ["sfc"] = "Nintendo_-_Super_Nintendo_Entertainment_System",
            ["n64"] = "Nintendo_-_Nintendo_64",
            ["gb"] = "Nintendo_-_Game_Boy",
            ["gbc"] = "Nintendo_-_Game_Boy_Color",
            ["gba"] = "Nintendo_-_Game_Boy_Advance",
            ["nds"] = "Nintendo_-_Nintendo_DS",
            ["3ds"] = "Nintendo_-_Nintendo_3DS",
            ["gc"] = "Nintendo_-_GameCube",
            ["wii"] = "Nintendo_-_Wii",
            ["wiiu"] = "Nintendo_-_Wii_U",
            ["virtualboy"] = "Nintendo_-_Virtual_Boy",
            ["pokemonmini"] = "Nintendo_-_Pokemon_Mini",
            ["ps"] = "Sony_-_PlayStation",
            ["ps2"] = "Sony_-_PlayStation_2",
            ["ps3"] = "Sony_-_PlayStation_3",
            ["ps4"] = "Sony_-_PlayStation_4",
            ["psp"] = "Sony_-_PlayStation_Portable",
            ["psvita"] = "Sony_-_PlayStation_Vita",
            ["megadrive"] = "Sega_-_Mega_Drive_-_Genesis",
            ["mastersystem"] = "Sega_-_Master_System_-_Mark_III",
            ["gamegear"] = "Sega_-_Game_Gear",
            ["saturn"] = "Sega_-_Saturn",
            ["dreamcast"] = "Sega_-_Dreamcast",
            ["megacd"] = "Sega_-_Mega-CD_-_Sega_CD",
            ["megadrive32x"] = "Sega_-_32X",
            ["arcade"] = "MAME",
            ["atarilynx"] = "Atari_-_Lynx",
            ["atari2600"] = "Atari_-_2600",
            ["atari5200"] = "Atari_-_5200",
            ["atari7800"] = "Atari_-_7800",
            ["atarijaguar"] = "Atari_-_Jaguar",
            ["atarist"] = "Atari_-_ST",
            ["amstradcpc"] = "Amstrad_-_CPC",
            ["colecovision"] = "Coleco_-_ColecoVision",
            ["intellivision"] = "Mattel_-_Intellivision",
            ["odyssey2"] = "Magnavox_-_Odyssey2",
            ["msx"] = "Microsoft_-_MSX",
            ["msx2"] = "Microsoft_-_MSX2",
            ["neogeo"] = "SNK_-_Neo_Geo",
            ["neogeocd"] = "SNK_-_Neo_Geo_CD",
            ["atarijaguarcd"] = "Atari_-_Jaguar",
            ["pspminis"] = "Sony_-_PlayStation_Portable",
            ["pcengine"] = "NEC_-_PC_Engine_-_TurboGrafx_16",
            ["pcenginecd"] = "NEC_-_PC_Engine_CD_-_TurboGrafx-CD",
            ["amiga"] = "Commodore_-_Amiga",
            ["c64"] = "Commodore_-_64",
            ["vic20"] = "Commodore_-_VIC-20",
            ["dos"] = "DOS",
            ["scummvm"] = "ScummVM",
            ["wonderswan"] = "Bandai_-_WonderSwan",
            ["wonderswancolor"] = "Bandai_-_WonderSwan_Color",
            ["ngp"] = "SNK_-_Neo_Geo_Pocket",
            ["ngpc"] = "SNK_-_Neo_Geo_Pocket_Color",
            ["3do"] = "The_3DO_Company_-_3DO",
            ["zxspectrum"] = "Sinclair_-_ZX_Spectrum"
        };

    public static bool SupportsLibretroPlatform(string? platformId) =>
        !string.IsNullOrWhiteSpace(platformId) && LibretroRepositories.ContainsKey(platformId);

    public static async Task<IReadOnlyDictionary<string, string>> GetLibretroMediaUrlsAsync(
        GameMetadata game, IReadOnlyCollection<string> selectedCategories,
        HttpClient http, CancellationToken cancellationToken = default)
    {
        var platformId = game.PlatformId;
        if (!LibretroRepositories.TryGetValue(platformId, out var repository))
            throw new NotSupportedException(GameMetadataManager.UiText.Format("ArtworkSourceClient_Message_001", platformId));

        var fileName = Path.GetFileNameWithoutExtension(
            string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);
        if (string.IsNullOrWhiteSpace(fileName)) return new Dictionary<string, string>();

        var nameCandidates = new List<string>();

        void AddNameCandidate(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            value = value.Trim();
            void Add(string candidate)
            {
                if (!string.IsNullOrWhiteSpace(candidate) &&
                    !nameCandidates.Contains(candidate, StringComparer.OrdinalIgnoreCase))
                    nameCandidates.Add(candidate);
            }

            Add(value);
            Add(SanitizeLibretroName(value));

            // Libretro uses both comma and dash separators in some long PSP titles.
            if (value.Contains(", ", StringComparison.Ordinal))
                Add(value.Replace(", ", " - ", StringComparison.Ordinal));

            var article = Regex.Match(value, @"^(The|A|An)\s+(.+)$", RegexOptions.IgnoreCase);
            if (article.Success)
            {
                var movedArticle = article.Groups[2].Value + ", " + article.Groups[1].Value;
                Add(movedArticle);
                Add(SanitizeLibretroName(movedArticle));
            }
        }

        AddNameCandidate(fileName);
        AddNameCandidate(game.Name);
        foreach (var searchTerm in GameNameMatcher.BuildSearchTerms(game, fileName, platformId))
            AddNameCandidate(searchTerm);

        // Arcade ROM filenames are MAME short names (for example, 19xxj or aof2).
        // Resolve the full machine description and clone-parent title before querying
        // the Libretro MAME thumbnail repository, whose files use descriptive names.
        if (platformId.Equals("arcade", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var title in MameMachineIndex.GetSearchTitleCandidates(fileName))
                AddNameCandidate(title);
        }

        // Libretro console artwork is normally region-qualified. Try common region
        // variants after the exact title so a title-only ROM name can still match.
        var titleCandidates = nameCandidates.ToArray();
        foreach (var title in titleCandidates)
        {
            foreach (var region in new[] { "USA", "Europe", "Japan", "Asia", "World" })
                AddNameCandidate($"{title} ({region})");
            AddNameCandidate($"{title} (USA) (En)");
            AddNameCandidate($"{title} (Europe) (En)");
            AddNameCandidate($"{title} (Japan) (En)");
        }

        var names = nameCandidates.ToArray();
        var categories = selectedCategories.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (categories.Contains("cover")) categories.Add("image");

        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var folders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["image"] = "Named_Boxarts",
            ["screenshot"] = "Named_Snaps",
            ["titlescreen"] = "Named_Titles",
            ["wheel"] = "Named_Logos"
        };

        var searchTerms = GameNameMatcher.BuildSearchTerms(game, fileName, platformId)
            .Concat(new[] { fileName, game.Name })
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        foreach (var category in categories)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!folders.TryGetValue(category, out var folder)) continue;

            // Preserve the existing exact filename lookup and its region order.
            var exactFound = false;
            foreach (var name in names)
            {
                var url = $"https://raw.githubusercontent.com/libretro-thumbnails/{repository}/master/{folder}/{Uri.EscapeDataString(name)}.png";
                if (!await ExistsAsync(http, url, cancellationToken)) continue;
                result[category] = url;
                exactFound = true;
                break;
            }
            if (exactFound) continue;

            // Raw URLs cannot enumerate nearby filenames. When exact probes fail,
            // list the repository folder and rank its real filenames with the
            // same shared matcher used by metadata providers.
            var availableNames = await GetLibretroDirectoryNamesAsync(
                http, repository, folder, cancellationToken);
            if (availableNames.Count == 0) continue;

            var groupedCandidates = availableNames
                .Select(name => new
                {
                    FileName = name,
                    Title = Path.GetFileNameWithoutExtension(name),
                    CanonicalTitle = GameNameMatcher.BuildTitleCandidates(
                        Path.GetFileNameWithoutExtension(name)).LastOrDefault()
                        ?? Path.GetFileNameWithoutExtension(name)
                })
                .GroupBy(item => GameNameMatcher.NormalizeTitle(item.CanonicalTitle),
                    StringComparer.Ordinal)
                .Where(group => group.Key.Length > 0)
                .Select(group => new
                {
                    CanonicalTitle = group.First().CanonicalTitle,
                    Files = group.Select(item => item.FileName).ToArray(),
                    Score = GameNameMatcher.ScoreBest(searchTerms,
                        group.SelectMany(item => new[] { item.Title, item.CanonicalTitle }))
                })
                .OrderByDescending(item => item.Score)
                .ToArray();

            if (groupedCandidates.Length == 0) continue;
            var best = groupedCandidates[0];
            var runnerUpScore = groupedCandidates.Length > 1
                ? groupedCandidates[1].Score : 0;
            var clearWinner = best.Score >= 0.90 &&
                best.Score - runnerUpScore >= 0.08;
            var soleStrongCandidate = groupedCandidates.Length == 1 &&
                best.Score >= 0.84;
            if (!clearWinner && !soleStrongCandidate) continue;

            // Prefer a region variant already generated by GMM; otherwise use
            // the repository's common region order for the selected title.
            var selectedFile = names
                .Select(name => best.Files.FirstOrDefault(file =>
                    GameNameMatcher.NormalizeTitle(Path.GetFileNameWithoutExtension(file)) ==
                    GameNameMatcher.NormalizeTitle(name)))
                .FirstOrDefault(file => !string.IsNullOrWhiteSpace(file))
                ?? best.Files.OrderBy(GetLibretroRegionPreference).First();

            var matchedUrl = $"https://raw.githubusercontent.com/libretro-thumbnails/{repository}/master/{folder}/{Uri.EscapeDataString(selectedFile)}";
            if (await ExistsAsync(http, matchedUrl, cancellationToken))
                result[category] = matchedUrl;
        }
        return result;
    }

    private static int GetLibretroRegionPreference(string fileName)
    {
        if (fileName.Contains("(USA)", StringComparison.OrdinalIgnoreCase)) return 0;
        if (fileName.Contains("(Europe)", StringComparison.OrdinalIgnoreCase)) return 1;
        if (fileName.Contains("(Japan)", StringComparison.OrdinalIgnoreCase)) return 2;
        if (fileName.Contains("(Asia)", StringComparison.OrdinalIgnoreCase)) return 3;
        if (fileName.Contains("(World)", StringComparison.OrdinalIgnoreCase)) return 4;
        return 5;
    }

    private static async Task<IReadOnlyList<string>> GetLibretroDirectoryNamesAsync(
        HttpClient http, string repository, string folder,
        CancellationToken cancellationToken)
    {
        var cacheKey = repository + "/" + folder;
        if (LibretroDirectoryCache.TryGetValue(cacheKey, out var cached))
            return cached;

        await LibretroDirectoryCacheGate.WaitAsync(cancellationToken);
        try
        {
            if (LibretroDirectoryCache.TryGetValue(cacheKey, out cached))
                return cached;

            if (repository.Equals("MAME", StringComparison.OrdinalIgnoreCase))
            {
                if (!LibretroRepositoryTreeCache.TryGetValue(repository, out var treePaths))
                {
                    var treeUrl = $"https://api.github.com/repos/libretro-thumbnails/{repository}/git/trees/master?recursive=1";
                    using var treeRequest = new HttpRequestMessage(HttpMethod.Get, treeUrl);
                    treeRequest.Headers.UserAgent.ParseAdd("GameMetadataManager/1.0");
                    treeRequest.Headers.Accept.ParseAdd("application/vnd.github+json");
                    using var treeResponse = await http.SendAsync(treeRequest,
                        HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                    if (!treeResponse.IsSuccessStatusCode) return Array.Empty<string>();
                    using var treeDocument = await JsonDocument.ParseAsync(
                        await treeResponse.Content.ReadAsStreamAsync(cancellationToken),
                        cancellationToken: cancellationToken);
                    var tree = treeDocument.RootElement.TryGetProperty("tree", out var treeElement) &&
                        treeElement.ValueKind == JsonValueKind.Array
                        ? treeElement.EnumerateArray()
                            .Where(item => item.TryGetProperty("type", out var type) &&
                                type.GetString() == "blob" &&
                                item.TryGetProperty("path", out var itemPath) &&
                                itemPath.GetString()?.EndsWith(".png", StringComparison.OrdinalIgnoreCase) == true)
                            .Select(item => item.GetProperty("path").GetString()!)
                            .ToArray()
                        : [];
                    treePaths = tree;
                    LibretroRepositoryTreeCache[repository] = treePaths;
                }

                var prefix = folder + "/";
                var arcadeNames = treePaths
                    .Where(item => item.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    .Select(item => Path.GetFileName(item) ?? string.Empty)
                    .Where(name => name.Length > 0)
                    .ToArray();
                LibretroDirectoryCache[cacheKey] = arcadeNames;
                return arcadeNames;
            }

            var url = $"https://api.github.com/repos/libretro-thumbnails/{repository}/contents/{Uri.EscapeDataString(folder)}?ref=master";
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.UserAgent.ParseAdd("GameMetadataManager/1.0");
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var response = await http.SendAsync(request,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode) return Array.Empty<string>();

            using var document = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
                return Array.Empty<string>();

            var names = document.RootElement.EnumerateArray()
                .Where(item => item.TryGetProperty("type", out var type) &&
                    type.GetString() == "file" &&
                    item.TryGetProperty("name", out var name) &&
                    name.GetString()?.EndsWith(".png", StringComparison.OrdinalIgnoreCase) == true)
                .Select(item => item.GetProperty("name").GetString()!)
                .ToArray();
            LibretroDirectoryCache[cacheKey] = names;
            return names;
        }
        finally
        {
            LibretroDirectoryCacheGate.Release();
        }
    }

    private static string SanitizeLibretroName(string value)
    {
        var result = Regex.Replace(value, "[&*/:<>?\\\\|]", "_");
        return result.Trim().TrimEnd('.');
    }

    private static async Task<bool> ExistsAsync(
        HttpClient http, string url, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Head, url);
            using var response = await http.SendAsync(request,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (response.IsSuccessStatusCode) return true;
            if (response.StatusCode != HttpStatusCode.MethodNotAllowed &&
                response.StatusCode != HttpStatusCode.NotImplemented &&
                response.StatusCode != HttpStatusCode.Forbidden)
                return false;
        }
        catch (OperationCanceledException) { throw; }
        catch (HttpRequestException) { }

        try
        {
            using var response = await http.GetAsync(url,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (OperationCanceledException) { throw; }
        catch (HttpRequestException) { return false; }
    }
}
