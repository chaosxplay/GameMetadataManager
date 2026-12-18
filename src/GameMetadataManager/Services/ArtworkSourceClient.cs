using System.Net;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;
using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Direct artwork integrations that do not require API credentials.
/// GitHub Raw uses the official libretro-thumbnails repository layout.
/// GameTDB uses exact Nintendo ROM identifiers (NDS game code / 3DS Title ID).
/// </summary>
public static class ArtworkSourceClient
{
    private static readonly string[] Regions =
        ["EN", "US", "JA", "EU", "FR", "DE"];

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
            ["nes"] = "Nintendo_-_Nintendo_Entertainment_System",
            ["snes"] = "Nintendo_-_Super_Nintendo_Entertainment_System",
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
            ["psx"] = "Sony_-_PlayStation",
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
            ["segacd"] = "Sega_-_Mega-CD_-_Sega_CD",
            ["32x"] = "Sega_-_32X",
            ["naomi"] = "Sega_-_Naomi",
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

    public static async Task<string?> GetGameTdbCoverUrlAsync(
        GameMetadata game, HttpClient http, CancellationToken cancellationToken = default,
        Action<string>? diagnostic = null)
    {
        var platformId = game.PlatformId;
        string console;
        string gameId;

        if (platformId.Equals("nds", StringComparison.OrdinalIgnoreCase))
        {
            console = "ds";
            gameId = await ReadNdsGameCodeAsync(game.RomPath, cancellationToken);
        }
        else if (platformId.Equals("3ds", StringComparison.OrdinalIgnoreCase))
        {
            var extension = Path.GetExtension(game.RomPath);
            if (extension.Equals(".gba", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(GameMetadataManager.UiText.Format(
                    "GameTDB_PlatformMismatch", extension));
            console = "3ds";
            gameId = await ReadThreeDsGameCodeAsync(game.RomPath, cancellationToken);
        }
        else if (platformId.Equals("wii", StringComparison.OrdinalIgnoreCase) ||
                 platformId.Equals("gc", StringComparison.OrdinalIgnoreCase) ||
                 platformId.Equals("gamecube", StringComparison.OrdinalIgnoreCase))
        {
            // GameTDB combines Wii and GameCube artwork in the Wii database.
            console = "wii";
            gameId = await ReadWiiOrGameCubeDiscIdAsync(game.RomPath, platformId, cancellationToken);
        }
        else
        {
            throw new NotSupportedException(GameMetadataManager.UiText.Get("GameTDB_UnsupportedPlatform"));
        }

        if (string.IsNullOrWhiteSpace(gameId))
            throw new InvalidDataException(GameMetadataManager.UiText.Get(
                platformId.ToLowerInvariant() switch
                {
                    "nds" => "GameTDB_InvalidNdsGameCode",
                    "3ds" => "GameTDB_Invalid3dsGameCode",
                    "wii" or "gc" or "gamecube" => "GameTDB_InvalidDiscId",
                    _ => "GameTDB_UnsupportedPlatform"
                }));

        diagnostic?.Invoke(GameMetadataManager.UiText.Format("ArtworkSourceClient_Message_002", platformId, game.RomPath, gameId));
        var coverTypes = console == "3ds" ? new[] { "coverHQ", "cover" } : new[] { "cover" };
        var statusCounts = new Dictionary<int, int>();
        foreach (var coverType in coverTypes)
        foreach (var region in Regions)
        foreach (var extension in new[] { "png", "jpg" })
        {
            cancellationToken.ThrowIfCancellationRequested();
            var url = $"https://art.gametdb.com/{console}/{coverType}/{region}/{gameId}.{extension}";
            var status = await GetHttpStatusAsync(http, url, cancellationToken);
            if (status is int code)
            {
                statusCounts[code] = statusCounts.TryGetValue(code, out var count) ? count + 1 : 1;
                if (code is >= 200 and < 300)
                {
                    diagnostic?.Invoke(GameMetadataManager.UiText.Format("ArtworkSourceClient_Message_003", url, code));
                    return url;
                }
            }
        }
        var summary = statusCounts.Count == 0
            ? GameMetadataManager.UiText.Get("Legacy_0766")
            : string.Join(", ", statusCounts.OrderBy(pair => pair.Key).Select(pair => $"HTTP {pair.Key} × {pair.Value}"));
        diagnostic?.Invoke(GameMetadataManager.UiText.Format("ArtworkSourceClient_Message_004", gameId, summary));
        return null;
    }

    private static async Task<string> ReadWiiOrGameCubeDiscIdAsync(
        string romPath, string platformId, CancellationToken cancellationToken)
    {
        if (!File.Exists(romPath)) return "";
        var extension = Path.GetExtension(romPath);
        var isGameCube = platformId.Equals("gc", StringComparison.OrdinalIgnoreCase) ||
                         platformId.Equals("gamecube", StringComparison.OrdinalIgnoreCase);
        if (!new[] { ".iso", ".gcm", ".wbfs", ".wia", ".rvz" }
            .Contains(extension, StringComparer.OrdinalIgnoreCase))
            return "";

        await using var stream = new FileStream(romPath, FileMode.Open, FileAccess.Read, FileShare.Read,
            4096, FileOptions.Asynchronous | FileOptions.RandomAccess);

        // Dolphin WIA/RVZ stores the original 0x80-byte disc header verbatim
        // at file offset 0x58, after the 0x48-byte file header and 0x10-byte
        // fixed portion of the disc structure.
        if (extension.Equals(".wia", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".rvz", StringComparison.OrdinalIgnoreCase))
        {
            const int discHeaderOffset = 0x58;
            const int minimumHeaderLength = discHeaderOffset + 0x80;
            if (stream.Length < minimumHeaderLength) return "";
            var header = new byte[minimumHeaderLength];
            await stream.ReadExactlyAsync(header, cancellationToken);
            var isWia = header.AsSpan(0, 4).SequenceEqual(
                new byte[] { (byte)'W', (byte)'I', (byte)'A', 0x01 });
            var isRvz = header.AsSpan(0, 4).SequenceEqual(
                new byte[] { (byte)'R', (byte)'V', (byte)'Z', 0x01 });
            if (!isWia && !isRvz) return "";
            var discType = BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(0x48, 4));
            var expectedType = isGameCube ? 1u : 2u;
            if (discType != expectedType) return "";
            var compressedHeaderId = System.Text.Encoding.ASCII.GetString(
                header, discHeaderOffset, 6).ToUpperInvariant();
            return Regex.IsMatch(compressedHeaderId, "^[A-Z0-9]{6}$")
                ? compressedHeaderId : "";
        }

        if (stream.Length < 0x20) return "";
        long headerOffset = 0;
        if (extension.Equals(".wbfs", StringComparison.OrdinalIgnoreCase))
        {
            if (isGameCube) return "";
            var wbfsMagic = new byte[4];
            await stream.ReadExactlyAsync(wbfsMagic, cancellationToken);
            if (System.Text.Encoding.ASCII.GetString(wbfsMagic) != "WBFS") return "";
            headerOffset = 0x200;
        }

        var discHeaderLength = 0x20;
        if (headerOffset + discHeaderLength > stream.Length) return "";
        stream.Position = headerOffset;
        var discHeader = new byte[discHeaderLength];
        await stream.ReadExactlyAsync(discHeader, cancellationToken);
        var expectedMagic = isGameCube
            ? new byte[] { 0xC2, 0x33, 0x9F, 0x3D }
            : new byte[] { 0x5D, 0x1C, 0x9E, 0xA3 };
        var magicOffset = isGameCube ? 0x1C : 0x18;
        if (!discHeader.AsSpan(magicOffset, 4).SequenceEqual(expectedMagic)) return "";

        var gameId = System.Text.Encoding.ASCII.GetString(discHeader, 0, 6).ToUpperInvariant();
        return Regex.IsMatch(gameId, "^[A-Z0-9]{6}$") ? gameId : "";
    }

    private static async Task<string> ReadNdsGameCodeAsync(
        string romPath, CancellationToken cancellationToken)
    {
        if (!File.Exists(romPath))
            throw new FileNotFoundException(GameMetadataManager.UiText.Get("ArtworkSourceClient_Message_005"), romPath);
        var extension = Path.GetExtension(romPath);
        byte[] header;
        if (extension.Equals(".zip", StringComparison.OrdinalIgnoreCase))
        {
            header = await RomArchiveSupport.ReadEntryPrefixAsync(
                romPath, ".nds", 0x10, cancellationToken)
                ?? throw new InvalidDataException(GameMetadataManager.UiText.Format(
                    "ArtworkSourceClient_Message_006", romPath, extension, 0));
        }
        else
        {
            header = new byte[0x10];
            await using var stream = new FileStream(romPath, FileMode.Open, FileAccess.Read, FileShare.Read,
                4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
            if (stream.Length < header.Length)
                throw new InvalidDataException(GameMetadataManager.UiText.Format(
                    "ArtworkSourceClient_Message_006", romPath, extension, stream.Length));
            await stream.ReadExactlyAsync(header, cancellationToken);
        }
        var raw = Convert.ToHexString(header.AsSpan(0x0C, 4));
        var code = System.Text.Encoding.ASCII.GetString(header, 0x0C, 4).ToUpperInvariant();
        if (!Regex.IsMatch(code, "^[A-Z0-9]{4}$"))
            throw new InvalidDataException(GameMetadataManager.UiText.Format("ArtworkSourceClient_Message_007", romPath, extension, new FileInfo(romPath).Length, raw, code));
        return code;
    }

    private static async Task<string> ReadThreeDsGameCodeAsync(
        string romPath, CancellationToken cancellationToken)
    {
        if (!File.Exists(romPath)) return "";
        var extension = Path.GetExtension(romPath);
        await using var stream = new FileStream(romPath, FileMode.Open, FileAccess.Read, FileShare.Read,
            4096, FileOptions.Asynchronous | FileOptions.RandomAccess);

        long ncchOffset;
        if (extension.Equals(".cia", StringComparison.OrdinalIgnoreCase))
        {
            // A CIA contains one or more NCCH content files after its TMD.
            // Use the TMD boot index to locate the executable content, then
            // read the NCCH product code used by GameTDB (not the 64-bit Title ID).
            var ciaHeader = new byte[0x20];
            if (stream.Length < ciaHeader.Length) return "";
            await stream.ReadExactlyAsync(ciaHeader, cancellationToken);
            var headerSize = BinaryPrimitives.ReadUInt32LittleEndian(ciaHeader.AsSpan(0, 4));
            var certSize = BinaryPrimitives.ReadUInt32LittleEndian(ciaHeader.AsSpan(4, 4));
            var ticketSize = BinaryPrimitives.ReadUInt32LittleEndian(ciaHeader.AsSpan(8, 4));
            var tmdSize = BinaryPrimitives.ReadUInt32LittleEndian(ciaHeader.AsSpan(12, 4));
            if (headerSize < 0x20 || tmdSize < 0x100) return "";

            var tmdOffset = Align64(headerSize) + Align64(certSize) + Align64(ticketSize);
            if (tmdOffset < 0 || tmdOffset + 4 > stream.Length) return "";
            stream.Position = tmdOffset;
            var signatureTypeBytes = new byte[4];
            await stream.ReadExactlyAsync(signatureTypeBytes, cancellationToken);
            var signatureType = BinaryPrimitives.ReadUInt32BigEndian(signatureTypeBytes);
            var signatureSize = signatureType switch
            {
                0x00010000 => 0x200, // RSA-4096
                0x00010001 => 0x100, // RSA-2048
                0x00010002 => 0x3C,  // ECC
                _ => 0
            };
            if (signatureSize == 0) return "";

            var bodyOffset = 4L + signatureSize;
            var contentCountOffset = bodyOffset + 0x9E;
            var bootIndexOffset = bodyOffset + 0xA0;
            var recordsOffset = bodyOffset + 0xA4;
            if (recordsOffset > tmdSize || contentCountOffset + 2 > tmdSize ||
                bootIndexOffset + 2 > tmdSize) return "";

            var tmdPrefix = new byte[checked((int)(recordsOffset))];
            stream.Position = tmdOffset;
            await stream.ReadExactlyAsync(tmdPrefix, cancellationToken);
            var contentCount = BinaryPrimitives.ReadUInt16BigEndian(
                tmdPrefix.AsSpan((int)contentCountOffset, 2));
            var bootIndex = BinaryPrimitives.ReadUInt16BigEndian(
                tmdPrefix.AsSpan((int)bootIndexOffset, 2));
            if (contentCount == 0 || contentCount > 4096 ||
                recordsOffset + (long)contentCount * 0x30 > tmdSize) return "";

            var records = new byte[contentCount * 0x30];
            stream.Position = tmdOffset + recordsOffset;
            await stream.ReadExactlyAsync(records, cancellationToken);

            ulong precedingContentSize = 0;
            var bootContentFound = false;
            for (var i = 0; i < contentCount; i++)
            {
                var recordOffset = i * 0x30;
                var contentIndex = BinaryPrimitives.ReadUInt16BigEndian(records.AsSpan(recordOffset + 4, 2));
                var contentSize = BinaryPrimitives.ReadUInt64BigEndian(records.AsSpan(recordOffset + 8, 8));
                if (contentIndex == bootIndex)
                {
                    bootContentFound = true;
                    break;
                }
                if (contentIndex < bootIndex)
                {
                    if (contentSize > long.MaxValue || precedingContentSize > (ulong)long.MaxValue - contentSize)
                        return "";
                    precedingContentSize += (contentSize + 0x3FUL) & ~0x3FUL;
                }
            }
            if (!bootContentFound || precedingContentSize > long.MaxValue) return "";

            var contentBase = tmdOffset + Align64(tmdSize);
            // CIA content files are individually aligned to 64-byte boundaries.
            ncchOffset = contentBase + (long)precedingContentSize;
        }
        else
        {
            // A retail .3ds/.cci is an NCSD container. The first partition
            // contains the NCCH header; raw .cxi files start with NCCH at 0x100.
            if (stream.Length < 0x130) return "";
            var header = new byte[0x130];
            stream.Position = 0;
            await stream.ReadExactlyAsync(header, cancellationToken);
            var magic = System.Text.Encoding.ASCII.GetString(header, 0x100, 4);
            if (magic == "NCSD")
            {
                var partitionOffsetUnits = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(0x120, 4));
                ncchOffset = (long)partitionOffsetUnits * 0x200;
                if (ncchOffset == 0) ncchOffset = 0x4000;
            }
            else if (magic == "NCCH")
            {
                ncchOffset = 0;
            }
            else
            {
                return "";
            }
        }

        // GameTDB's 3DS database keys are the four-character suffix of the
        // NCCH product code (for example CTR-P-AJAE), located at NCCH + 0x150.
        // The 64-bit Program ID at NCCH + 0x118 is not a GameTDB ID.
        var productCodeOffset = ncchOffset + 0x150;
        if (productCodeOffset < 0 || productCodeOffset + 0x10 > stream.Length) return "";
        stream.Position = productCodeOffset;
        var productCodeBytes = new byte[0x10];
        await stream.ReadExactlyAsync(productCodeBytes, cancellationToken);
        var productCode = System.Text.Encoding.ASCII.GetString(productCodeBytes)
            .TrimEnd('\0', ' ', '\t', '\r', '\n').ToUpperInvariant();
        var match = Regex.Match(productCode, @"([A-Z0-9]{4})$");
        if (!match.Success) return "";
        var gameCode = match.Groups[1].Value;
        return gameCode == "CTAP" ? "" : gameCode;
    }

    private static long Align64(uint value) => ((long)value + 0x3F) & ~0x3F;

    private static string SanitizeLibretroName(string value)
    {
        var result = Regex.Replace(value, "[&*/:<>?\\\\|]", "_");
        return result.Trim().TrimEnd('.');
    }

    private static async Task<int?> GetHttpStatusAsync(
        HttpClient http, string url, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Head, url);
            using var response = await http.SendAsync(request,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (response.IsSuccessStatusCode ||
                response.StatusCode is not (HttpStatusCode.MethodNotAllowed or
                    HttpStatusCode.NotImplemented or HttpStatusCode.Forbidden))
                return (int)response.StatusCode;
        }
        catch (OperationCanceledException) { throw; }
        catch (HttpRequestException) { return null; }

        try
        {
            using var response = await http.GetAsync(url,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            return (int)response.StatusCode;
        }
        catch (OperationCanceledException) { throw; }
        catch (HttpRequestException) { return null; }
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
