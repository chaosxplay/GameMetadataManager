using System.Net;
using System.Text.Json;
using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

public sealed class ScreenScraperClient : IDisposable
{
    private const string ApiBase = "https://api.screenscraper.fr/api2/";
    private static readonly ScreenScraperRequestLimiter RequestLimiter = new();
    private readonly HttpClient _httpClient;
    private readonly AppSettings _settings;

    public ScreenScraperClient(AppSettings settings)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _httpClient = NetworkHttpClientFactory.Create(settings, TimeSpan.FromMinutes(5));
    }

    public async Task<string> TestConnectionAsync(
        IReadOnlyDictionary<string, string> credentials,
        CancellationToken cancellationToken = default)
    {
        var hasUserName = credentials.TryGetValue("ScreenScraper.UserName", out var userName) &&
            !string.IsNullOrWhiteSpace(userName);
        var hasPassword = credentials.TryGetValue("ScreenScraper.UserPassword", out var userPassword) &&
            !string.IsNullOrWhiteSpace(userPassword);

        if (hasUserName != hasPassword)
            throw new InvalidOperationException(GameMetadataManager.UiText.Get("Legacy_0388"));

        if (!hasUserName)
        {
            // Verify the API using GMM's packaged developer credentials without requiring a member account.
            var systems = await GetSystemsAsync(credentials, cancellationToken);
            return GameMetadataManager.UiText.Format("ScreenScraperClient_Message_001", systems.Count);
        }

        return await TestAccountAsync(credentials, cancellationToken);
    }

    public async Task<string> TestAccountAsync(
        IReadOnlyDictionary<string, string> credentials,
        CancellationToken cancellationToken = default)
    {
        var query = BuildQuery(credentials, includeUser: true);
        if (!query.ContainsKey("ssid") || !query.ContainsKey("sspassword"))
            throw new InvalidOperationException(GameMetadataManager.UiText.Get("ScreenScraperClient_Message_002"));
        var body = await GetJsonAsync("ssuserInfos.php", query, cancellationToken);
        using var document = JsonDocument.Parse(body);
        if (!ContainsProperty(document.RootElement, "ssuser"))
            throw new InvalidOperationException(GameMetadataManager.UiText.Get("ScreenScraperClient_Message_003"));
        return GameMetadataManager.UiText.Get("ScreenScraperClient_Message_004");
    }

    /// <summary>Reads the authenticated user's current API quota counters.</summary>
    public void ConfigureRequestRate(int maxRequestsPerMinute)
    {
        RequestLimiter.ConfigureMinimumInterval(maxRequestsPerMinute > 0
            ? TimeSpan.FromMilliseconds(Math.Max(1200,
                (int)Math.Ceiling(60000d / maxRequestsPerMinute) + 250))
            : TimeSpan.FromMilliseconds(1200));
    }

    public async Task<ScreenScraperQuota> GetUserQuotaAsync(
        IReadOnlyDictionary<string, string> credentials,
        CancellationToken cancellationToken = default)
    {
        if (!credentials.TryGetValue("ScreenScraper.UserName", out var userName) ||
            string.IsNullOrWhiteSpace(userName) ||
            !credentials.TryGetValue("ScreenScraper.UserPassword", out var userPassword) ||
            string.IsNullOrWhiteSpace(userPassword))
            throw new InvalidOperationException(GameMetadataManager.UiText.Get("ScreenScraperClient_Message_005"));

        var body = await GetJsonAsync("ssuserInfos.php", BuildQuery(credentials, includeUser: true), cancellationToken);
        using var document = JsonDocument.Parse(body);
        var user = FindObjectProperty(document.RootElement, "ssuser");
        if (user.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException(GameMetadataManager.UiText.Get("ScreenScraperClient_Message_006"));

        return new ScreenScraperQuota(
            ReadInt(user, "maxrequestsperdmin"),
            ReadInt(user, "maxrequestsperday"),
            ReadInt(user, "maxrequestskoperday"),
            ReadInt(user, "requeststoday"),
            ReadInt(user, "requestskotoday"),
            ReadInt(user, "maxthreads"));
    }

    private static int ReadInt(JsonElement element, string propertyName) =>
        int.TryParse(ReadText(element, propertyName), System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture, out var value) ? Math.Max(0, value) : 0;

    /// <summary>Downloads ScreenScraper's system catalogue; it does not assume ES-DE IDs match ScreenScraper IDs.</summary>
    public async Task<IReadOnlyList<ScreenScraperSystem>> GetSystemsAsync(
        IReadOnlyDictionary<string, string> credentials,
        CancellationToken cancellationToken = default)
    {
        var body = await GetJsonAsync("systemesListe.php", BuildQuery(credentials, includeUser: false), cancellationToken);
        using var document = JsonDocument.Parse(body);
        var systemsElement = FindProperty(document.RootElement, "systemes");
        if (systemsElement.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
            throw new InvalidOperationException(GameMetadataManager.UiText.Get("Legacy_0799"));

        var results = new List<ScreenScraperSystem>();
        var entries = systemsElement.ValueKind == JsonValueKind.Array
            ? systemsElement.EnumerateArray().ToArray()
            : systemsElement.ValueKind == JsonValueKind.Object
                ? [systemsElement]
                : [];
        foreach (var entry in entries)
        {
            var id = ReadText(entry, "id");
            if (string.IsNullOrWhiteSpace(id)) continue;
            var name = ReadPreferredName(entry);
            if (string.IsNullOrWhiteSpace(name)) name = ReadText(entry, "nom");
            results.Add(new ScreenScraperSystem(id, name, ReadText(entry, "parentid"), ReadAllNames(entry)));
        }

        if (results.Count == 0)
            throw new InvalidOperationException(GameMetadataManager.UiText.Get("Legacy_0800"));
        return results.OrderBy(system => system.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    private static readonly SemaphoreSlim SystemsCacheGate = new(1, 1);
    private static IReadOnlyList<ScreenScraperSystem>? _systemsCache;
    private static DateTimeOffset _systemsCacheTime;

    /// <summary>Resolves a GMM platform to the matching ScreenScraper system without exposing IDs to users.</summary>
    public async Task<string> ResolveSystemIdAsync(
        string platformId,
        IReadOnlyDictionary<string, string> credentials,
        CancellationToken cancellationToken = default)
    {
        var platform = PlatformDefinition.All.FirstOrDefault(item =>
            string.Equals(item.Id, platformId, StringComparison.OrdinalIgnoreCase));
        if (platform is null)
            throw new InvalidOperationException(GameMetadataManager.UiText.Format("ScreenScraperClient_Message_007", platformId));

        var systems = await GetCachedSystemsAsync(credentials, cancellationToken);
        if (platform.Id.Equals("arcade", StringComparison.OrdinalIgnoreCase))
        {
            // An ES-DE arcade folder is intentionally a mixed-system collection.
            // Include the ScreenScraper arcade root and every descendant system.
            var arcadeRootId = ProviderPlatformMappings.TryGetScreenScraperId("arcade", out var configuredArcadeId)
                ? configuredArcadeId : "75";
            var systemsById = systems.GroupBy(item => item.Id, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
            var childrenByParent = systems.GroupBy(item => item.ParentId ?? "", StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Select(item => item.Id).ToArray(), StringComparer.Ordinal);
            var arcadeIds = new HashSet<string>(StringComparer.Ordinal) { arcadeRootId };
            var pending = new Queue<string>();
            pending.Enqueue(arcadeRootId);
            while (pending.Count > 0)
            {
                var parentId = pending.Dequeue();
                if (!childrenByParent.TryGetValue(parentId, out var children)) continue;
                foreach (var childId in children)
                    if (arcadeIds.Add(childId)) pending.Enqueue(childId);
            }
            var resolvedArcadeIds = arcadeIds.Where(systemsById.ContainsKey).ToArray();
            if (resolvedArcadeIds.Length > 0)
                return string.Join(",", resolvedArcadeIds);
        }
        var unifiedPlatforms = UnifiedPlatformDatabase.Build(systems);
        if (unifiedPlatforms.TryGetScreenScraperId(platform.Id, out var unifiedSystemId))
            return unifiedSystemId;
        var exactName = ProviderPlatformMappings.NormalizeName(platform.DisplayName);
        var exactMatches = systems
            .Where(system => ProviderPlatformMappings.NormalizeName(system.Name) == exactName ||
                (system.AlternateNames?.Any(name => ProviderPlatformMappings.NormalizeName(name) == exactName) ?? false))
            .GroupBy(system => system.Id, StringComparer.Ordinal)
            .Select(group => group.First())
            .ToArray();
        if (exactMatches.Length == 1)
            return exactMatches[0].Id;
        if (exactMatches.Length > 1)
            throw new InvalidOperationException(
                GameMetadataManager.UiText.Format("ScreenScraperClient_Message_008", platform.DisplayName));

        var aliases = ProviderPlatformMappings.GetAliases("ScreenScraper", platform.Id, platform.DisplayName)
            .Concat(EsDeSystemCatalog.GetScreenScraperAliases(platform.Id))
            .Select(ProviderPlatformMappings.NormalizeName)
            .Where(value => value.Length > 0)
            .ToHashSet(StringComparer.Ordinal);
        var matches = systems
            .Where(system => aliases.Contains(ProviderPlatformMappings.NormalizeName(system.Name)) ||
                (system.AlternateNames?.Any(name => aliases.Contains(ProviderPlatformMappings.NormalizeName(name))) ?? false))
            .GroupBy(system => system.Id, StringComparer.Ordinal)
            .Select(group => group.First())
            .ToArray();

        if (matches.Length == 1)
            return matches[0].Id;
        if (matches.Length > 1)
            throw new InvalidOperationException(
                GameMetadataManager.UiText.Format("ScreenScraperClient_Message_009", platform.DisplayName));
        throw new InvalidOperationException(
            GameMetadataManager.UiText.Format("ScreenScraperClient_Message_010", platform.DisplayName));
    }

    private async Task<IReadOnlyList<ScreenScraperSystem>> GetCachedSystemsAsync(
        IReadOnlyDictionary<string, string> credentials,
        CancellationToken cancellationToken)
    {
        if (_systemsCache is not null && DateTimeOffset.UtcNow - _systemsCacheTime < TimeSpan.FromHours(12))
            return _systemsCache;

        await SystemsCacheGate.WaitAsync(cancellationToken);
        try
        {
            if (_systemsCache is null || DateTimeOffset.UtcNow - _systemsCacheTime >= TimeSpan.FromHours(12))
            {
                _systemsCache = await GetSystemsAsync(credentials, cancellationToken);
                _systemsCacheTime = DateTimeOffset.UtcNow;
            }
            return _systemsCache;
        }
        finally { SystemsCacheGate.Release(); }
    }

    private static IEnumerable<string> GetPlatformAliases(string platformId, string displayName) =>
        ProviderPlatformMappings.GetAliases("ScreenScraper", platformId, displayName);

    /// <summary>Looks up a ROM using automatically calculated hashes, then falls back to filename search.</summary>
    public async Task<ScreenScraperGame?> LookupGameAsync(
        IReadOnlyDictionary<string, string> credentials,
        GameMetadata game,
        string systemId,
        CancellationToken cancellationToken = default)
    {
        var requestedSystemIds = (systemId ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal).ToArray();
        if (requestedSystemIds.Length > 1)
        {
            if (string.IsNullOrWhiteSpace(game.RomPath) || !File.Exists(game.RomPath))
                throw new FileNotFoundException(GameMetadataManager.UiText.Get("ScreenScraperClient_Message_011"), game.RomPath);
            var hashes = await HashService.ComputeAllAsync(game.RomPath, cancellationToken, hashArchiveContainer: true);
            game.FileSizeBytes = hashes.SizeBytes;
            foreach (var candidateSystemId in requestedSystemIds)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var hashMatch = await LookupGameForSystemAsync(
                    credentials, game, candidateSystemId, hashes, allowFilenameFallback: false, cancellationToken);
                if (hashMatch is not null)
                    return hashMatch with { MatchedSystemId = candidateSystemId };
            }

            // Only after hash lookup has been tried against every arcade system,
            // run filename matching across the complete mixed-system collection.
            var filenameMatch = await LookupByFilenameAsync(
                credentials, game, string.Join(",", requestedSystemIds), cancellationToken);
            return filenameMatch;
        }
        return await LookupGameForSystemAsync(credentials, game, systemId, null, true, cancellationToken);
    }

    private async Task<ScreenScraperGame?> LookupGameForSystemAsync(
        IReadOnlyDictionary<string, string> credentials,
        GameMetadata game,
        string systemId,
        RomHashes? precomputedHashes,
        bool allowFilenameFallback,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(systemId))
            throw new ArgumentException(GameMetadataManager.UiText.Get("Legacy_0807"), nameof(systemId));
        if (string.IsNullOrWhiteSpace(game.RomPath) || !File.Exists(game.RomPath))
            throw new FileNotFoundException(GameMetadataManager.UiText.Get("ScreenScraperClient_Message_011"), game.RomPath);

        // Hashes are calculated internally for matching; no standalone hash UI or user action is exposed.
        // ScreenScraper's established ZIP path hashes the archive itself; keep its
        // original hash and size semantics while other providers can hash payloads.
        var hashes = precomputedHashes ??
            await HashService.ComputeAllAsync(game.RomPath, cancellationToken, hashArchiveContainer: true);
        game.FileSizeBytes = hashes.SizeBytes;

        var query = BuildQuery(credentials, includeUser: true);
        query["crc"] = hashes.Crc32;
        query["md5"] = hashes.Md5;
        query["sha1"] = hashes.Sha1;
        query["systemeid"] = systemId.Trim();
        // Preserve the established ScreenScraper behavior: the archive filename
        // is the ROM identity. ZIP entry names are only fallback search terms in
        // the shared title matcher, not a replacement for the user's ROM name.
        query["romnom"] = Path.GetFileName(game.RomPath);
        query["romtaille"] = game.FileSizeBytes.ToString(System.Globalization.CultureInfo.InvariantCulture);

        string body;
        try
        {
            body = await GetJsonAsync("jeuInfos.php", query, cancellationToken);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            // A missing hash match is normal for renamed, patched, or non-standard ROMs.
            // Continue with filename matching instead of reporting the ROM as a failed task.
            return allowFilenameFallback
                ? await LookupByFilenameAsync(credentials, game, systemId, cancellationToken)
                : null;
        }
        using var document = JsonDocument.Parse(body);
        var gameElement = FindObjectProperty(document.RootElement, "jeu");
        if (gameElement.ValueKind == JsonValueKind.Undefined)
        {
            if (ContainsProperty(document.RootElement, "nom") || ContainsProperty(document.RootElement, "noms"))
                gameElement = FindProperty(document.RootElement, "response");
        }
        if (gameElement.ValueKind == JsonValueKind.Object &&
            (!string.IsNullOrWhiteSpace(ReadPreferredName(gameElement)) ||
             !string.IsNullOrWhiteSpace(ReadText(gameElement, "nom"))))
        {
            var hashMatch = ParseGame(gameElement);
            return hashMatch with
            {
                MatchMethod = GameMetadataManager.UiText.Get("Legacy_0808"),
                MatchedTitle = hashMatch.Name,
                MatchScore = 1d
            };
        }

        // Hash lookup can miss renamed, patched, archived, or non-standard ROM images.
        // Fall back to filename search, accepting only a clear high-confidence result.
        return allowFilenameFallback
            ? await LookupByFilenameAsync(credentials, game, systemId, cancellationToken)
            : null;
    }

    private async Task<ScreenScraperGame?> LookupByFilenameAsync(
        IReadOnlyDictionary<string, string> credentials, GameMetadata game, string systemId,
        CancellationToken cancellationToken)
    {
        var raw = Path.GetFileNameWithoutExtension(
            string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);
        var terms = GameNameMatcher.BuildSearchTerms(game, raw, game.PlatformId);
        if (terms.Count == 0) return null;

        var candidates = new List<ScreenScraperGame>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var term in terms)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var candidate in await SearchGamesAsync(
                credentials, term, systemId, cancellationToken))
                if (seen.Add(candidate.Id)) candidates.Add(candidate);
        }

        candidates = GameNameMatcher.FilterPlausibleCandidates(
            candidates, terms, raw,
            candidate => candidate.Name,
            candidate => candidate.AlternateNames).ToList();
        if (candidates.Count == 0) return null;

        var ranked = candidates.Select(candidate =>
        {
            var names = candidate.AlternateNames.Append(candidate.Name)
                .Where(name => !string.IsNullOrWhiteSpace(name)).ToArray();
            var bestName = names.Select(name => (Name: name,
                    Score: GameNameMatcher.ScoreBest(terms, [name])))
                .OrderByDescending(item => item.Score)
                .FirstOrDefault();
            return (Game: candidate, Score: bestName.Score, MatchedTitle: bestName.Name,
                RegionRank: RegionVersionPriority.GetRank(_settings, "ScreenScraper", candidate.CountryVersion));
        }).OrderBy(item => item.RegionRank).ThenByDescending(item => item.Score).ToArray();

        if (ranked.Length == 0 || ranked[0].Score < 0.84) return null;
        if (ranked.Length > 1 && ranked[0].RegionRank == ranked[1].RegionRank &&
            ranked[0].Score - ranked[1].Score < 0.08)
            return null;
        return ranked[0].Game with
        {
            MatchMethod = GameMetadataManager.UiText.Get("Legacy_0809"),
            MatchedTitle = ranked[0].MatchedTitle ?? "",
            MatchScore = ranked[0].Score,
            RunnerUpScore = ranked.Length > 1 ? ranked[1].Score : 0d
        };
    }

    private static double NameSimilarity(string left, string right)
    {
        static string Normalize(string value) =>
            new(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
        var a = Normalize(left);
        var b = Normalize(right);
        if (a.Length == 0 || b.Length == 0) return 0;
        if (a == b) return 1;
        var previous = Enumerable.Range(0, b.Length + 1).ToArray();
        var current = new int[b.Length + 1];
        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1),
                    previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            (previous, current) = (current, previous);
        }
        var edit = 1d - (double)previous[b.Length] / Math.Max(a.Length, b.Length);
        var leftTokens = a.ToHashSet();
        var rightTokens = b.ToHashSet();
        var overlap = leftTokens.Intersect(rightTokens).Count();
        var tokenScore = (double)overlap / leftTokens.Union(rightTokens).Count();
        return Math.Max(edit, tokenScore);
    }

    /// <summary>Searches ScreenScraper by title using filename-only matching.</summary>
    public async Task<IReadOnlyList<ScreenScraperGame>> SearchGamesAsync(
        IReadOnlyDictionary<string, string> credentials,
        string searchTerm,
        string? systemId = null,
        CancellationToken cancellationToken = default)
    {
        var requestedSystemIds = (systemId ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal).ToArray();
        if (requestedSystemIds.Length > 1)
        {
            var combined = new List<ScreenScraperGame>();
            foreach (var candidateSystemId in requestedSystemIds)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var candidates = await SearchGamesAsync(credentials, searchTerm, candidateSystemId, cancellationToken);
                combined.AddRange(candidates.Select(candidate => candidate with { MatchedSystemId = candidateSystemId }));
            }
            return combined.GroupBy(candidate => candidate.Id, StringComparer.Ordinal)
                .Select(group => group.First())
                .OrderBy(game => RegionVersionPriority.GetRank(_settings, "ScreenScraper", game.CountryVersion, game.LanguageVersion))
                .ThenBy(game => game.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToArray();
        }
        if (string.IsNullOrWhiteSpace(searchTerm))
            throw new ArgumentException(GameMetadataManager.UiText.Get("ScreenScraperClient_Message_012"), nameof(searchTerm));

        var query = BuildQuery(credentials, includeUser: true);
        query["recherche"] = searchTerm.Trim();
        if (!string.IsNullOrWhiteSpace(systemId))
            query["systemeid"] = systemId.Trim();

        string body;
        try
        {
            body = await GetJsonAsync("jeuRecherche.php", query, cancellationToken);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            // ScreenScraper uses HTTP 404 when a title search has no results.
            return Array.Empty<ScreenScraperGame>();
        }
        using var document = JsonDocument.Parse(body);
        var gamesElement = FindProperty(document.RootElement, "jeux");
        var entries = gamesElement.ValueKind switch
        {
            JsonValueKind.Array => gamesElement.EnumerateArray().ToArray(),
            JsonValueKind.Object => [gamesElement],
            _ => Array.Empty<JsonElement>()
        };

        return entries
            .Where(entry => entry.ValueKind == JsonValueKind.Object)
            .Select(ParseGame)
            .Where(game => !string.IsNullOrWhiteSpace(game.Id) && !string.IsNullOrWhiteSpace(game.Name))
            .OrderBy(game => RegionVersionPriority.GetRank(_settings, "ScreenScraper", game.CountryVersion))
            .Take(30)
            .ToArray();
    }

    private static ScreenScraperGame ParseGame(JsonElement element)
    {
        var name = ReadPreferredName(element);
        if (string.IsNullOrWhiteSpace(name)) name = ReadText(element, "nom");
        return new ScreenScraperGame(
            ReadText(element, "id"),
            name,
            ReadText(element, "developpeur"),
            ReadText(element, "editeur"),
            ReadText(element, "joueurs"),
            ReadText(element, "note"),
            ReadEnglishLocalizedText(element, "synopsis", "synopsis_"),
            ReadEarliestReleaseDate(element),
            ReadEnglishLocalizedText(element, "genres", "genre_"),
            ReadAllNames(element),
            ReadMediaAssets(element),
            ReadText(element, "region"),
            ReadText(element, "langue"));
    }

    public async Task<ScreenScraperMediaResult> DownloadMediaAsync(
        ScreenScraperMediaDefinition media,
        string destinationDirectory,
        string fileBaseName,
        IReadOnlyList<ScreenScraperMediaAsset> mediaAssets,
        CancellationToken cancellationToken = default,
        bool overwriteExisting = true)
    {
        ArgumentNullException.ThrowIfNull(media);
        ArgumentNullException.ThrowIfNull(mediaAssets);
        if (string.IsNullOrWhiteSpace(destinationDirectory))
            throw new ArgumentException(GameMetadataManager.UiText.Get("Legacy_0810"), nameof(destinationDirectory));

        if (media.Key.Equals("bezel", StringComparison.OrdinalIgnoreCase))
        {
            var variantResults = new List<ScreenScraperMediaResult>();
            var safeBaseName = SanitizeFileName(fileBaseName);
            foreach (var variant in new[] { ("bezel-4-3", "4:3"), ("bezel-16-9", "16:9") })
            {
                cancellationToken.ThrowIfCancellationRequested();
                var existing = Directory.Exists(destinationDirectory)
                    ? Directory.EnumerateFiles(destinationDirectory, safeBaseName + "-" + variant.Item1 + ".*")
                        .FirstOrDefault(path => new FileInfo(path).Length > 0)
                    : null;
                if (!overwriteExisting && existing is not null)
                {
                    variantResults.Add(new ScreenScraperMediaResult(variant.Item1, false, GameMetadataManager.UiText.Get("Legacy_0811"), existing));
                    continue;
                }

                var variantDefinition = media with { Key = variant.Item1, ApiName = variant.Item1 };
                var result = await DownloadMediaAsync(variantDefinition, destinationDirectory,
                    fileBaseName, mediaAssets, cancellationToken, overwriteExisting);
                variantResults.Add(result);
            }

            var downloadedVariants = variantResults.Where(result => result.Downloaded).ToArray();
            var summary = string.Join("；", variantResults.Select(result =>
                $"{(result.Key.EndsWith("4-3", StringComparison.Ordinal) ? "4:3" : "16:9")}：{result.Message}"));
            return new ScreenScraperMediaResult(media.Key, downloadedVariants.Length > 0,
                summary, downloadedVariants.FirstOrDefault()?.FilePath ??
                    variantResults.FirstOrDefault(result => !string.IsNullOrWhiteSpace(result.FilePath))?.FilePath ?? "");
        }

        var asset = SelectMediaAsset(media, mediaAssets);
        if (asset is null)
            return new ScreenScraperMediaResult(media.Key, false,
                GameMetadataManager.UiText.Get("Legacy_0769"), "");

        if (!Uri.TryCreate(asset.Url, UriKind.Absolute, out var mediaUri) ||
            mediaUri.Scheme is not ("http" or "https"))
            return new ScreenScraperMediaResult(media.Key, false, GameMetadataManager.UiText.Get("ScreenScraperClient_Message_013"), "");

        await RequestLimiter.WaitAsync(TimeSpan.FromMilliseconds(1200), cancellationToken);
        using var response = await _httpClient.GetAsync(mediaUri,
            HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw CreateApiException(response.StatusCode);

        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
        var tempDirectory = Path.GetFullPath(destinationDirectory);
        Directory.CreateDirectory(tempDirectory);
        var tempPath = Path.Combine(tempDirectory, $".{Guid.NewGuid():N}.download");
        try
        {
            await using (var target = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                128 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                await source.CopyToAsync(target, 128 * 1024, cancellationToken);
                await target.FlushAsync(cancellationToken);
            }

            var info = new FileInfo(tempPath);
            if (info.Length == 0)
                return new ScreenScraperMediaResult(media.Key, false, GameMetadataManager.UiText.Get("Legacy_0770"), "");

            var prefix = new byte[(int)Math.Min(128L, info.Length)];
            await using (var check = File.OpenRead(tempPath))
                await check.ReadExactlyAsync(prefix, cancellationToken);
            var textResult = System.Text.Encoding.UTF8.GetString(prefix).Trim('\0', '\r', '\n', ' ', '\t');
            if (textResult.StartsWith("NOMEDIA", StringComparison.OrdinalIgnoreCase))
                return new ScreenScraperMediaResult(media.Key, false, GameMetadataManager.UiText.Get("Legacy_0161"), "");
            if (textResult.StartsWith("CRCOK", StringComparison.OrdinalIgnoreCase) ||
                textResult.StartsWith("MD5OK", StringComparison.OrdinalIgnoreCase) ||
                textResult.StartsWith("SHA1OK", StringComparison.OrdinalIgnoreCase))
                return new ScreenScraperMediaResult(media.Key, false, GameMetadataManager.UiText.Get("ScreenScraperClient_Message_014"), "");
            var contentType = response.Content.Headers.ContentType?.MediaType;
            if (contentType?.StartsWith("text/", StringComparison.OrdinalIgnoreCase) == true ||
                contentType?.Contains("json", StringComparison.OrdinalIgnoreCase) == true)
                return new ScreenScraperMediaResult(media.Key, false,
                    string.IsNullOrWhiteSpace(textResult) ? GameMetadataManager.UiText.Get("Legacy_0771") : textResult, "");

            var extension = DetectMediaExtension(prefix, contentType, media);
            var safeBaseName = SanitizeFileName(fileBaseName);
            var mediaSuffix = media.Key.Equals("bezel-4-3", StringComparison.OrdinalIgnoreCase) ||
                media.Key.Equals("bezel-16-9", StringComparison.OrdinalIgnoreCase)
                    ? "-" + SanitizeFileName(media.Key)
                    : "";
            var finalName = safeBaseName + mediaSuffix + extension;
            var finalPath = Path.Combine(tempDirectory, finalName);
            File.Move(tempPath, finalPath, true);
            return new ScreenScraperMediaResult(media.Key, true, GameMetadataManager.UiText.Get("Legacy_0772"), finalPath);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    private static string DetectMediaExtension(byte[] prefix, string? contentType, ScreenScraperMediaDefinition media)
    {
        if (prefix.Length >= 4 && prefix[0] == 0x89 && prefix[1] == 0x50 && prefix[2] == 0x4E && prefix[3] == 0x47) return ".png";
        if (prefix.Length >= 3 && prefix[0] == 0xFF && prefix[1] == 0xD8 && prefix[2] == 0xFF) return ".jpg";
        if (prefix.Length >= 5 && prefix[0] == '%' && prefix[1] == 'P' && prefix[2] == 'D' && prefix[3] == 'F') return ".pdf";
        if (prefix.Length >= 12 && prefix[4] == 'f' && prefix[5] == 't' && prefix[6] == 'y' && prefix[7] == 'p') return ".mp4";
        if (contentType?.Contains("jpeg", StringComparison.OrdinalIgnoreCase) == true) return ".jpg";
        if (contentType?.Contains("png", StringComparison.OrdinalIgnoreCase) == true) return ".png";
        if (contentType?.Contains("pdf", StringComparison.OrdinalIgnoreCase) == true) return ".pdf";
        if (contentType?.Contains("mp4", StringComparison.OrdinalIgnoreCase) == true) return ".mp4";
        return "." + media.Format.TrimStart('.');
    }

    private static string SanitizeFileName(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var result = new string(value.Select(ch => invalid.Contains(ch) || ch is '/' or '\\' ? '_' : ch).ToArray()).Trim();
        return string.IsNullOrWhiteSpace(result) ? "game" : result;
    }

    private async Task<string> GetJsonAsync(
        string endpoint,
        Dictionary<string, string> query,
        CancellationToken cancellationToken)
    {
        query["output"] = "json";
        var queryString = string.Join("&", query.Select(pair =>
            Uri.EscapeDataString(pair.Key) + "=" + Uri.EscapeDataString(pair.Value)));
        var uri = new Uri(ApiBase + endpoint + "?" + queryString);
        await RequestLimiter.WaitAsync(TimeSpan.FromMilliseconds(1200), cancellationToken);
        using var response = await _httpClient.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw CreateApiException(response.StatusCode);
        var jsonBody = body.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
        if (string.IsNullOrWhiteSpace(jsonBody))
            throw new InvalidOperationException(UiText.Get("ScreenScraper_EmptyResponse"));
        try
        {
            using var document = JsonDocument.Parse(jsonBody);
            var header = FindObjectProperty(document.RootElement, "header");
            var success = ReadText(header, "success");
            if (!string.IsNullOrWhiteSpace(success) &&
                !success.Equals("true", StringComparison.OrdinalIgnoreCase))
            {
                var apiError = ReadText(header, "error");
                var message = GameMetadataManager.UiText.Get("Legacy_0774") +
                    (string.IsNullOrWhiteSpace(apiError) ? GameMetadataManager.UiText.Get("Legacy_0775") : apiError);
                if (IsQuotaError(apiError))
                    throw new ScreenScraperQuotaException(message);
                throw new InvalidOperationException(message);
            }
        }
        catch (JsonException ex)
        {
            var contentType = response.Content.Headers.ContentType?.MediaType ?? "unknown";
            var responseType = DescribeNonJsonResponse(jsonBody);
            var preview = CreateSafeResponsePreview(jsonBody);
            throw new InvalidOperationException(
                UiText.Format("ScreenScraper_InvalidJsonResponse",
                    (int)response.StatusCode, contentType, responseType, preview), ex);
        }
        return jsonBody;
    }

    private static string DescribeNonJsonResponse(string body)
    {
        var value = body.TrimStart();
        if (value.StartsWith("<!DOCTYPE html", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("<html", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("<html", StringComparison.OrdinalIgnoreCase))
        {
            return value.Contains("cloudflare", StringComparison.OrdinalIgnoreCase) ||
                   value.Contains("cf-chl-", StringComparison.OrdinalIgnoreCase) ||
                   value.Contains("captcha", StringComparison.OrdinalIgnoreCase)
                ? UiText.Get("ScreenScraper_ResponseType_SecurityHtml")
                : UiText.Get("ScreenScraper_ResponseType_Html");
        }
        if (value.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("<error", StringComparison.OrdinalIgnoreCase))
            return UiText.Get("ScreenScraper_ResponseType_Xml");
        if (value.StartsWith("{", StringComparison.Ordinal) ||
            value.StartsWith("[", StringComparison.Ordinal))
            return UiText.Get("ScreenScraper_ResponseType_MalformedJson");
        return UiText.Get("ScreenScraper_ResponseType_PlainText");
    }

    private static string CreateSafeResponsePreview(string body)
    {
        var preview = System.Text.RegularExpressions.Regex.Replace(body, "<[^>]+>", " ");
        preview = System.Net.WebUtility.HtmlDecode(preview);
        preview = System.Text.RegularExpressions.Regex.Replace(
            preview,
            @"(?i)\b(ssid|sspassword|devid|devpassword|password|token|api[_-]?key)\b\s*[:=]\s*[^&\s,;]+",
            "$1=[redacted]");
        preview = System.Text.RegularExpressions.Regex.Replace(preview, @"\s+", " ").Trim();
        if (preview.Length > 180) preview = preview[..180] + "…";
        return string.IsNullOrWhiteSpace(preview)
            ? UiText.Get("ScreenScraper_ResponsePreview_Empty")
            : preview;
    }

    private static bool IsQuotaError(string error)
    {
        if (string.IsNullOrWhiteSpace(error)) return false;
        return new[]
        {
            "quota", "limit", "limite", "too many", "rate", "frequence",
            "fréquence", "429", "430", "431", GameMetadataManager.UiText.Get("Legacy_0479"), GameMetadataManager.UiText.Get("Legacy_0480"), GameMetadataManager.UiText.Get("Legacy_0481")
        }.Any(term => error.Contains(term, StringComparison.OrdinalIgnoreCase));
    }

    private static HttpRequestException CreateApiException(HttpStatusCode statusCode)
    {
        var message = (int)statusCode switch
        {
                403 => GameMetadataManager.UiText.Get("Legacy_0777"),
                404 => GameMetadataManager.UiText.Get("Legacy_0778"),
                426 => GameMetadataManager.UiText.Get("Legacy_0779"),
                429 => GameMetadataManager.UiText.Get("ScreenScraperClient_Message_015"),
                430 => GameMetadataManager.UiText.Get("ScreenScraperClient_Message_016"),
                431 => GameMetadataManager.UiText.Get("ScreenScraperClient_Message_017"),
                _ => GameMetadataManager.UiText.Get("Legacy_0780") + (int)statusCode + "。"
        };
        return new HttpRequestException(message, null, statusCode);
    }

    private static string ResolveDeveloperCredential(
        IReadOnlyDictionary<string, string> credentials, string fieldName)
    {
        var metadataKey = "GMM.ScreenScraper." + fieldName;
        var packagedValue = typeof(ScreenScraperClient).Assembly
            .GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false)
            .OfType<System.Reflection.AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == metadataKey)?.Value;
        if (!string.IsNullOrWhiteSpace(packagedValue))
            return packagedValue;

        // Backward compatibility for existing local installations that already stored
        // their own developer pair. New users are not asked to enter these values.
        if (credentials.TryGetValue("ScreenScraper." + fieldName, out var legacyValue) &&
            !string.IsNullOrWhiteSpace(legacyValue))
            return legacyValue.Trim();

        throw new InvalidOperationException(
            GameMetadataManager.UiText.Get("Legacy_0781") +
            GameMetadataManager.UiText.Get("Legacy_0782") +
            GameMetadataManager.UiText.Get("Legacy_0783"));
    }

    private static Dictionary<string, string> BuildQuery(
        IReadOnlyDictionary<string, string> credentials, bool includeUser)
    {
        var query = new Dictionary<string, string>
        {
            ["devid"] = ResolveDeveloperCredential(credentials, "DeveloperId"),
            ["devpassword"] = ResolveDeveloperCredential(credentials, "DeveloperPassword"),
            ["softname"] = "GameMetadataManager"
        };
        if (includeUser)
        {
            var hasUserName = credentials.TryGetValue("ScreenScraper.UserName", out var userName) &&
                !string.IsNullOrWhiteSpace(userName);
            var hasPassword = credentials.TryGetValue("ScreenScraper.UserPassword", out var userPassword) &&
                !string.IsNullOrWhiteSpace(userPassword);
            if (hasUserName != hasPassword)
                throw new InvalidOperationException(GameMetadataManager.UiText.Get("Legacy_0388"));
            if (hasUserName && hasPassword)
            {
                query["ssid"] = userName!.Trim();
                query["sspassword"] = userPassword!.Trim();
            }
        }
        return query;
    }

    private static bool IsDiscImage(string path) =>
        new[] { ".iso", ".chd", ".cso", ".pbp", ".rvz", ".wbfs", ".ciso", ".cue" }
            .Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    private static string[] ReadAllNames(JsonElement element)
    {
        var names = FindProperty(element, "noms");
        if (names.ValueKind == JsonValueKind.Array)
            return names.EnumerateArray().Select(item => ReadText(item, "text"))
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (names.ValueKind == JsonValueKind.Object)
            return CollectStrings(names).Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return [];
    }

    private static string ReadPreferredName(JsonElement element)
    {
        var names = FindProperty(element, "noms");
        if (names.ValueKind == JsonValueKind.Array)
        {
            var entries = names.EnumerateArray().ToArray();
            foreach (var language in new[] { "zh", "zh-cn", "zh-tw", "tw" })
            {
                var value = entries.Where(item => ReadText(item, "langue").Equals(language, StringComparison.OrdinalIgnoreCase))
                    .Select(item => ReadText(item, "text")).FirstOrDefault(text => !string.IsNullOrWhiteSpace(text));
                if (!string.IsNullOrWhiteSpace(value)) return value;
            }
            foreach (var region in new[] { "eu", "us", "wor", "jp", "ss", "fr" })
            {
                var value = entries.Where(item => ReadText(item, "region").Equals(region, StringComparison.OrdinalIgnoreCase))
                    .Select(item => ReadText(item, "text")).FirstOrDefault(text => !string.IsNullOrWhiteSpace(text));
                if (!string.IsNullOrWhiteSpace(value)) return value;
            }
            return entries.Select(item => ReadText(item, "text"))
                .FirstOrDefault(text => !string.IsNullOrWhiteSpace(text)) ?? "";
        }
        if (names.ValueKind == JsonValueKind.Object)
        {
            foreach (var key in new[] { "nom_zh", "nom_tw", "nom_eu", "nom_us", "nom_jp", "nom_fr", "nom_ss", "text" })
            {
                var value = FirstString(FindProperty(names, key));
                if (!string.IsNullOrWhiteSpace(value)) return value;
            }
            foreach (var property in names.EnumerateObject())
            {
                var value = FirstString(property.Value);
                if (!string.IsNullOrWhiteSpace(value)) return value;
            }
        }
        return "";
    }

    private static string ReadEnglishLocalizedText(JsonElement element, string containerName, string keyPrefix)
    {
        var container = FindProperty(element, containerName);
        if (container.ValueKind == JsonValueKind.Object)
        {
            // ScreenScraper normally exposes language-specific keys such as synopsis_en / genre_en.
            foreach (var key in new[] { keyPrefix + "en", keyPrefix + "eng", keyPrefix + "english" })
            {
                var value = FirstString(FindProperty(container, key));
                if (!string.IsNullOrWhiteSpace(value)) return value;
            }

            foreach (var property in container.EnumerateObject())
            {
                if (property.Name.Equals(keyPrefix + "en", StringComparison.OrdinalIgnoreCase) ||
                    property.Name.Equals(keyPrefix + "eng", StringComparison.OrdinalIgnoreCase) ||
                    property.Name.Equals(keyPrefix + "english", StringComparison.OrdinalIgnoreCase))
                {
                    var value = FirstString(property.Value);
                    if (!string.IsNullOrWhiteSpace(value)) return value;
                }
            }
        }
        else if (container.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in container.EnumerateArray())
            {
                var language = ReadText(item, "langue");
                if (string.IsNullOrWhiteSpace(language)) language = ReadText(item, "language");
                if (language.Equals("en", StringComparison.OrdinalIgnoreCase) ||
                    language.Equals("eng", StringComparison.OrdinalIgnoreCase) ||
                    language.Equals("english", StringComparison.OrdinalIgnoreCase))
                {
                    var value = ReadText(item, "text");
                    if (!string.IsNullOrWhiteSpace(value)) return value;
                }
            }
        }
        return "";
    }

    private static string ReadEarliestReleaseDate(JsonElement element)
    {
        var dates = FindProperty(element, "dates");
        if (dates.ValueKind == JsonValueKind.Undefined || dates.ValueKind == JsonValueKind.Null)
            return "";

        var candidates = new List<(DateTime Date, string Original)>();
        CollectReleaseDates(dates, "", candidates);
        return candidates.OrderBy(item => item.Date).Select(item => item.Original).FirstOrDefault() ?? "";
    }

    private static void CollectReleaseDates(
        JsonElement element, string propertyName, List<(DateTime Date, string Original)> candidates)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
                CollectReleaseDates(property.Value, property.Name, candidates);
            return;
        }
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
                CollectReleaseDates(item, propertyName, candidates);
            return;
        }

        var value = element.ValueKind == JsonValueKind.String
            ? element.GetString() ?? ""
            : element.ValueKind == JsonValueKind.Number ? element.ToString() : "";
        if (string.IsNullOrWhiteSpace(value)) return;
        value = value.Trim();

        DateTime parsed;
        var formats = propertyName.EndsWith("_us", StringComparison.OrdinalIgnoreCase)
            ? new[] { "M/d/yyyy", "MM/dd/yyyy", "M/d/yy", "MM/dd/yy", "yyyy-MM-dd", "yyyy/MM/dd", "yyyy" }
            : new[] { "yyyy-MM-dd", "yyyy/MM/dd", "yyyy.M.d", "d/M/yyyy", "dd/MM/yyyy", "d.M.yyyy", "dd.MM.yyyy", "yyyy" };
        if (!DateTime.TryParseExact(value, formats, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AllowWhiteSpaces, out parsed) &&
            !DateTime.TryParse(value, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AllowWhiteSpaces, out parsed))
            return;

        // A year-only release date is represented as January 1 for chronological comparison.
        candidates.Add((parsed.Date, value));
    }

    private static string ReadLocalizedText(
        JsonElement element, string containerName, IReadOnlyList<string> preferredKeys, string keyPrefix)
    {
        var container = FindProperty(element, containerName);
        if (container.ValueKind == JsonValueKind.Object)
        {
            foreach (var key in preferredKeys)
            {
                var value = FindProperty(container, key);
                var text = FirstString(value);
                if (!string.IsNullOrWhiteSpace(text)) return text;
            }
            var matching = FindFirstStringByKeyPrefix(container, keyPrefix);
            if (!string.IsNullOrWhiteSpace(matching)) return matching;
        }
        else if (container.ValueKind == JsonValueKind.Array)
        {
            var values = CollectStrings(container);
            if (values.Count > 0) return string.Join(", ", values.Distinct(StringComparer.OrdinalIgnoreCase));
        }
        return "";
    }

    private static string FindFirstStringByKeyPrefix(JsonElement element, string prefix)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (property.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    var value = FirstString(property.Value);
                    if (!string.IsNullOrWhiteSpace(value)) return value;
                }
                var nested = FindFirstStringByKeyPrefix(property.Value, prefix);
                if (!string.IsNullOrWhiteSpace(nested)) return nested;
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                var nested = FindFirstStringByKeyPrefix(item, prefix);
                if (!string.IsNullOrWhiteSpace(nested)) return nested;
            }
        }
        return "";
    }

    private static List<string> CollectStrings(JsonElement element)
    {
        var values = new List<string>();
        if (element.ValueKind == JsonValueKind.String)
        {
            var value = element.GetString();
            if (!string.IsNullOrWhiteSpace(value)) values.Add(value);
        }
        else if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
                values.AddRange(CollectStrings(property.Value));
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
                values.AddRange(CollectStrings(item));
        }
        return values;
    }

    private static string FirstString(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.String) return element.GetString() ?? "";
        if (element.ValueKind == JsonValueKind.Array || element.ValueKind == JsonValueKind.Object)
            return string.Join(", ", CollectStrings(element).Distinct(StringComparer.OrdinalIgnoreCase));
        return "";
    }

    private static string ReadObjectText(JsonElement value)
    {
        foreach (var key in new[] { "text", "nom", "value" })
        {
            if (value.TryGetProperty(key, out var nested))
            {
                var text = nested.ValueKind == JsonValueKind.String
                    ? nested.GetString() ?? ""
                    : FirstString(nested);
                if (!string.IsNullOrWhiteSpace(text)) return text;
            }
        }
        return FirstString(value);
    }

    private static IReadOnlyList<ScreenScraperMediaAsset> ReadMediaAssets(JsonElement gameElement)
    {
        var medias = FindProperty(gameElement, "medias");
        if (medias.ValueKind != JsonValueKind.Array) return Array.Empty<ScreenScraperMediaAsset>();
        var assets = new List<ScreenScraperMediaAsset>();
        foreach (var item in medias.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) continue;
            var type = ReadDirectText(item, "type");
            var url = ReadDirectText(item, "url");
            if (string.IsNullOrWhiteSpace(type) || string.IsNullOrWhiteSpace(url)) continue;
            assets.Add(new ScreenScraperMediaAsset(
                type.Trim(), url.Trim(), ReadDirectText(item, "region").Trim(),
                ReadDirectText(item, "langue").Trim(), ReadDirectText(item, "format").Trim()));
        }
        return assets;
    }

    private static string ReadDirectText(JsonElement element, string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object) return "";
        foreach (var property in element.EnumerateObject())
            if (property.Name.Equals(propertyName, StringComparison.OrdinalIgnoreCase))
                return property.Value.ValueKind == JsonValueKind.String
                    ? property.Value.GetString() ?? ""
                    : property.Value.ToString();
        return "";
    }

    private ScreenScraperMediaAsset? SelectMediaAsset(
        ScreenScraperMediaDefinition media, IReadOnlyList<ScreenScraperMediaAsset> assets)
    {
        var acceptedTypes = media.Key.ToLowerInvariant() switch
        {
            "image" => new[] { "box-2d", "flyer" },
            "screenshot" => new[] { "ss" },
            "titlescreen" => new[] { "sstitle" },
            "wheel" => new[] { "wheel-hd", "wheel" },
            "marquee" => new[] { "screenmarquee", "marquee" },
            "fanart" => new[] { "fanart" },
            "bezel" => new[] { "bezel-4-3", "bezel-16-9", "bezel-4-3-v", "bezel-16-9-v", "bezel-4-3-cocktail", "bezel-16-9-cocktail" },
            "bezel-4-3" => new[] { "bezel-4-3", "bezel-4-3-v", "bezel-4-3-cocktail" },
            "bezel-16-9" => new[] { "bezel-16-9", "bezel-16-9-v", "bezel-16-9-cocktail" },
            "video" => new[] { "video-normalized", "video" },
            "manual" => new[] { "manuel" },
            _ => Array.Empty<string>()
        };
        var matches = assets.Where(asset => acceptedTypes.Contains(asset.Type, StringComparer.OrdinalIgnoreCase)).ToArray();
        if (matches.Length == 0) return null;

        // Video and fanart are not region-specific in Skyscraper's ScreenScraper adapter.
        if (media.Key.Equals("video", StringComparison.OrdinalIgnoreCase) ||
            media.Key.Equals("fanart", StringComparison.OrdinalIgnoreCase))
            return matches[0];

        var typeRanks = acceptedTypes
            .Select((type, index) => (type, index))
            .ToDictionary(item => item.type, item => item.index, StringComparer.OrdinalIgnoreCase);
        return matches.Select((asset, index) => (
                asset, index,
                typeRank: typeRanks.TryGetValue(asset.Type, out var rank) ? rank : int.MaxValue,
                regionRank: RegionVersionPriority.GetRank(_settings, "ScreenScraper", asset.Region)))
            .OrderBy(item => item.typeRank)
            .ThenBy(item => item.regionRank)
            .ThenBy(item => item.index)
            .Select(item => item.asset).First();
    }

    private static string ReadText(JsonElement element, string propertyName)
    {
        var value = FindProperty(element, propertyName);
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? "",
            JsonValueKind.Number => value.ToString(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Object => ReadObjectText(value),
            JsonValueKind.Array => FirstString(value),
            _ => ""
        };
    }

    private static JsonElement FindProperty(JsonElement element, string propertyName)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                    return property.Value;
                var nested = FindProperty(property.Value, propertyName);
                if (nested.ValueKind != JsonValueKind.Undefined) return nested;
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                var nested = FindProperty(item, propertyName);
                if (nested.ValueKind != JsonValueKind.Undefined) return nested;
            }
        }
        return default;
    }

    private static JsonElement FindObjectProperty(JsonElement element, string propertyName)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase) &&
                    property.Value.ValueKind == JsonValueKind.Object)
                    return property.Value;
                var nested = FindObjectProperty(property.Value, propertyName);
                if (nested.ValueKind != JsonValueKind.Undefined) return nested;
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                var nested = FindObjectProperty(item, propertyName);
                if (nested.ValueKind != JsonValueKind.Undefined) return nested;
            }
        }
        return default;
    }

    private static bool ContainsProperty(JsonElement element, string propertyName) =>
        FindProperty(element, propertyName).ValueKind != JsonValueKind.Undefined;

    private static string Required(IReadOnlyDictionary<string, string> credentials, string key)
    {
        if (!credentials.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException(GameMetadataManager.UiText.Get("Legacy_0784") + key);
        return value.Trim();
    }

    public void Dispose() => _httpClient.Dispose();
}

public sealed class ScreenScraperQuotaException(string message) : InvalidOperationException(message);

public sealed record ScreenScraperQuota(
    int MaxRequestsPerMinute, int MaxRequestsPerDay, int MaxFailedRequestsPerDay,
    int RequestsToday, int FailedRequestsToday, int MaxThreads);
public sealed record ScreenScraperSystem(string Id, string Name, string ParentId, string[]? AlternateNames = null);
public sealed record ScreenScraperGame(
    string Id, string Name, string Developer, string Publisher, string Players,
    string Rating, string Synopsis, string ReleaseDate, string Genre, string[] AlternateNames,
    IReadOnlyList<ScreenScraperMediaAsset> MediaAssets,
    string CountryVersion = "", string LanguageVersion = "",
    string MatchMethod = "", string MatchedTitle = "", double MatchScore = 0d,
    double RunnerUpScore = 0d, string? MatchedSystemId = null);

public enum ScreenScraperMediaKind { Image, Video, Manual }

public sealed record ScreenScraperMediaDefinition(
    string Key, string ApiName, string Format, ScreenScraperMediaKind Kind,
    int MaxWidth = 0, int MaxHeight = 0)
{
    public static IReadOnlyList<ScreenScraperMediaDefinition> All { get; } =
    [
        new("image", "box-2D", "png", ScreenScraperMediaKind.Image, 1000, 1400),
        new("screenshot", "ss", "jpg", ScreenScraperMediaKind.Image, 1280, 960),
        new("titlescreen", "sstitle", "jpg", ScreenScraperMediaKind.Image, 1280, 960),
        new("wheel", "wheel", "png", ScreenScraperMediaKind.Image, 1200, 1200),
        new("marquee", "marquee", "png", ScreenScraperMediaKind.Image, 1200, 600),
        new("fanart", "fanart", "jpg", ScreenScraperMediaKind.Image, 1920, 1080),
        new("bezel", "bezel-4-3", "png", ScreenScraperMediaKind.Image, 1920, 1080),
        new("video", "video", "mp4", ScreenScraperMediaKind.Video),
        new("manual", "manuel(eu)", "pdf", ScreenScraperMediaKind.Manual)
    ];
}

public sealed record ScreenScraperMediaResult(string Key, bool Downloaded, string Message, string FilePath);
/// <summary>Serializes ScreenScraper request starts across every client and worker in this process.</summary>
internal sealed class ScreenScraperRequestLimiter
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private long _nextAllowedTimestamp;
    private long _configuredMinimumIntervalTicks =
        (long)(TimeSpan.FromMilliseconds(1200).TotalSeconds * System.Diagnostics.Stopwatch.Frequency);

    public void ConfigureMinimumInterval(TimeSpan minimumInterval)
    {
        var ticks = (long)(minimumInterval.TotalSeconds * System.Diagnostics.Stopwatch.Frequency);
        Interlocked.Exchange(ref _configuredMinimumIntervalTicks, Math.Max(
            (long)(TimeSpan.FromMilliseconds(1200).TotalSeconds * System.Diagnostics.Stopwatch.Frequency),
            ticks));
    }

    public async Task WaitAsync(TimeSpan minimumInterval, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var configuredTicks = Interlocked.Read(ref _configuredMinimumIntervalTicks);
            var requestedTicks = (long)(minimumInterval.TotalSeconds * System.Diagnostics.Stopwatch.Frequency);
            var intervalTicks = Math.Max(configuredTicks, requestedTicks);
            var remainingTicks = _nextAllowedTimestamp - System.Diagnostics.Stopwatch.GetTimestamp();
            if (remainingTicks > 0)
            {
                var remaining = TimeSpan.FromSeconds((double)remainingTicks / System.Diagnostics.Stopwatch.Frequency);
                await Task.Delay(remaining, cancellationToken);
            }
            _nextAllowedTimestamp = System.Diagnostics.Stopwatch.GetTimestamp() + intervalTicks;
        }
        finally { _gate.Release(); }
    }
}
