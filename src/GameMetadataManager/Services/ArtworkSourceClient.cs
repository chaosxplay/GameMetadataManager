using System.Net;
using System.Buffers.Binary;
using System.Text.RegularExpressions;
using System.Text.Json;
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

    // The PSP thumbnail repository is small enough to index once per app session.
    // A cached tree lets us recover from naming differences without issuing
    // thousands of individual GitHub requests for every ROM.
    private static readonly SemaphoreSlim PspTreeLock = new(1, 1);
    private static string[]? _pspThumbnailTree;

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

    public static async Task<IReadOnlyDictionary<string, string>> GetLibretroMediaUrlsAsync(
        GameMetadata game, IReadOnlyCollection<string> selectedCategories,
        HttpClient http, CancellationToken cancellationToken = default,
        Action<string>? diagnostic = null)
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

        foreach (var category in categories)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!folders.TryGetValue(category, out var folder)) continue;
            foreach (var name in names)
            {
                var url = $"https://raw.githubusercontent.com/libretro-thumbnails/{repository}/master/{folder}/{Uri.EscapeDataString(name)}.png";
                if (await ExistsAsync(http, url, cancellationToken))
                {
                    result[category] = url;
                    break;
                }
            }
        }

        // PSP ROM collections frequently use localized/custom names, while
        // Libretro uses its canonical No-Intro-style title names. If direct
        // candidates miss, rank the repository's actual filenames locally and
        // try only a small, high-confidence shortlist.
        if (platformId.Equals("psp", StringComparison.OrdinalIgnoreCase) &&
            categories.Any(category => folders.ContainsKey(category) && !result.ContainsKey(category)))
        {
            diagnostic?.Invoke($"GitHub Raw PSP: exact filename lookup found {result.Count}/{categories.Count} selected media categories; trying indexed title matching.");
            var tree = await GetPspThumbnailTreeAsync(http, cancellationToken, diagnostic);
            if (tree.Length > 0)
            {
                var searchTerms = names
                    .Concat(GameNameMatcher.BuildTitleCandidates(fileName))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                foreach (var category in categories.Where(category =>
                             folders.ContainsKey(category) && !result.ContainsKey(category)))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var folder = folders[category];
                    var ranked = tree
                        .Where(path => path.StartsWith(folder + "/", StringComparison.Ordinal))
                        .Select(path =>
                        {
                            var title = Path.GetFileNameWithoutExtension(path);
                            // Normalize release metadata on BOTH sides. PSP DAT
                            // filenames often differ only by region, language or
                            // revision tags (e.g. ROM "(USA)" vs thumbnail
                            // "(Europe) (En,Fr,De,Es,It)").
                            var candidateTerms = GameNameMatcher.BuildTitleCandidates(title).ToList();
                            var leadingArticle = Regex.Match(title, @"^(The|A|An)\\s+(.+)$", RegexOptions.IgnoreCase);
                            if (leadingArticle.Success)
                                candidateTerms.Add(leadingArticle.Groups[2].Value + ", " + leadingArticle.Groups[1].Value);
                            return new
                            {
                                Path = path,
                                Title = title,
                                Score = GameNameMatcher.ScoreBest(searchTerms, candidateTerms)
                            };
                        })
                        .Where(item => item.Score >= 0.76)
                        .OrderByDescending(item => item.Score)
                        .ThenBy(item => item.Title, StringComparer.OrdinalIgnoreCase)
                        .Take(5)
                        .ToArray();

                    foreach (var candidate in ranked)
                    {
                        var url = $"https://raw.githubusercontent.com/libretro-thumbnails/{repository}/master/{folder}/{Uri.EscapeDataString(candidate.Title)}.png";
                        diagnostic?.Invoke($"GitHub Raw PSP: fuzzy candidate '{candidate.Title}' (score {candidate.Score:P0}) for {category}.");
                        if (await ExistsAsync(http, url, cancellationToken))
                        {
                            result[category] = url;
                            break;
                        }
                    }

                    if (!result.ContainsKey(category))
                        diagnostic?.Invoke($"GitHub Raw PSP: no suitable Libretro thumbnail found for {category} (ROM: {fileName}).");
                }
            }
            else
            {
                diagnostic?.Invoke("GitHub Raw PSP: could not load the Libretro PSP filename index; exact filename lookup was exhausted.");
            }
        }

        return result;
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
            gameId = await ReadThreeDsTitleIdAsync(game.RomPath, cancellationToken);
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
                    "3ds" => "GameTDB_Invalid3dsTitleId",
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
        var header = new byte[0x10];
        await using var stream = new FileStream(romPath, FileMode.Open, FileAccess.Read, FileShare.Read,
            4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
        if (stream.Length < header.Length)
            throw new InvalidDataException(GameMetadataManager.UiText.Format("ArtworkSourceClient_Message_006", romPath, extension, stream.Length));
        await stream.ReadExactlyAsync(header, cancellationToken);
        var raw = Convert.ToHexString(header.AsSpan(0x0C, 4));
        var code = System.Text.Encoding.ASCII.GetString(header, 0x0C, 4).ToUpperInvariant();
        if (!Regex.IsMatch(code, "^[A-Z0-9]{4}$"))
            throw new InvalidDataException(GameMetadataManager.UiText.Format("ArtworkSourceClient_Message_007", romPath, extension, stream.Length, raw, code));
        return code;
    }

    private static async Task<string> ReadThreeDsTitleIdAsync(
        string romPath, CancellationToken cancellationToken)
    {
        if (!File.Exists(romPath)) return "";
        var extension = Path.GetExtension(romPath);
        await using var stream = new FileStream(romPath, FileMode.Open, FileAccess.Read, FileShare.Read,
            4096, FileOptions.Asynchronous | FileOptions.RandomAccess);

        byte[] titleId;
        if (extension.Equals(".cia", StringComparison.OrdinalIgnoreCase))
        {
            // CIA header: header, certificate chain, ticket, then TMD. TMD Title ID
            // follows its signature, issuer, version/CRL fields and system version.
            var header = new byte[0x20];
            if (stream.Length < header.Length) return "";
            await stream.ReadExactlyAsync(header, cancellationToken);
            var headerSize = BitConverter.ToUInt32(header, 0);
            var certSize = BitConverter.ToUInt32(header, 4);
            var ticketSize = BitConverter.ToUInt32(header, 8);
            var tmdSize = BitConverter.ToUInt32(header, 12);
            if (headerSize < 0x20 || tmdSize < 0x160) return "";
            var tmdOffset = Align64(headerSize) + Align64(certSize) + Align64(ticketSize);
            if (tmdOffset < 0 || tmdOffset + 0x260 > stream.Length) return "";
            stream.Position = tmdOffset;
            var tmdHeader = new byte[0x260];
            await stream.ReadExactlyAsync(tmdHeader, cancellationToken);
            var signatureType = BinaryPrimitives.ReadUInt32BigEndian(tmdHeader.AsSpan(0, 4));
            var signatureSize = signatureType switch
            {
                0x00010000 => 0x200, // RSA-4096
                0x00010001 => 0x100, // RSA-2048
                0x00010002 => 0x3C,  // ECC
                _ => 0
            };
            if (signatureSize == 0) return "";
            var titleIdOffset = 4 + signatureSize + 0x40 + 4 + 8;
            if (titleIdOffset + 8 > tmdHeader.Length || tmdSize < titleIdOffset + 8) return "";
            titleId = tmdHeader.AsSpan(titleIdOffset, 8).ToArray();
        }
        else
        {
            // A retail .3ds/.cci is an NCSD container. Its 0x108 field is a
            // media ID, not the game's Title ID. Read partition 0's NCCH
            // Program ID at partitionOffset + 0x118 instead.
            if (stream.Length < 0x130) return "";
            var header = new byte[0x130];
            stream.Position = 0;
            await stream.ReadExactlyAsync(header, cancellationToken);
            var magic = System.Text.Encoding.ASCII.GetString(header, 0x100, 4);
            long ncchOffset;
            if (magic == "NCSD")
            {
                var partitionOffsetUnits = BitConverter.ToUInt32(header, 0x120);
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

            var programIdOffset = ncchOffset + 0x118;
            if (programIdOffset < 0 || programIdOffset + 8 > stream.Length) return "";
            stream.Position = programIdOffset;
            titleId = new byte[8];
            await stream.ReadExactlyAsync(titleId, cancellationToken);
            Array.Reverse(titleId);
        }

        var value = Convert.ToHexString(titleId);
        return Regex.IsMatch(value, "^[0-9A-F]{16}$") && value != "0000000000000000" ? value : "";
    }

    private static long Align64(uint value) => ((long)value + 0x3F) & ~0x3F;

    private static async Task<string[]> GetPspThumbnailTreeAsync(
        HttpClient http, CancellationToken cancellationToken,
        Action<string>? diagnostic)
    {
        if (_pspThumbnailTree is not null) return _pspThumbnailTree;

        await PspTreeLock.WaitAsync(cancellationToken);
        try
        {
            if (_pspThumbnailTree is not null) return _pspThumbnailTree;

            const string treeUrl =
                "https://api.github.com/repos/libretro-thumbnails/Sony_-_PlayStation_Portable/git/trees/master?recursive=1";
            using var response = await http.GetAsync(treeUrl,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                diagnostic?.Invoke($"GitHub Raw PSP: Libretro filename index request returned HTTP {(int)response.StatusCode}.");
                return [];
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream,
                cancellationToken: cancellationToken);
            if (!document.RootElement.TryGetProperty("tree", out var entries) ||
                entries.ValueKind != JsonValueKind.Array)
                return [];

            _pspThumbnailTree = entries.EnumerateArray()
                .Where(entry => entry.TryGetProperty("type", out var type) &&
                                type.GetString() == "blob" &&
                                entry.TryGetProperty("path", out var path) &&
                                path.GetString() is string value &&
                                (value.StartsWith("Named_Boxarts/", StringComparison.Ordinal) ||
                                 value.StartsWith("Named_Snaps/", StringComparison.Ordinal) ||
                                 value.StartsWith("Named_Titles/", StringComparison.Ordinal) ||
                                 value.StartsWith("Named_Logos/", StringComparison.Ordinal)) &&
                                value.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                .Select(entry => entry.GetProperty("path").GetString()!)
                .ToArray();

            diagnostic?.Invoke($"GitHub Raw PSP: loaded {_pspThumbnailTree.Length} filenames from the Libretro index.");
            return _pspThumbnailTree;
        }
        catch (OperationCanceledException) { throw; }
        catch (HttpRequestException ex)
        {
            diagnostic?.Invoke($"GitHub Raw PSP: filename index request failed: {ex.Message}");
            return [];
        }
        catch (JsonException ex)
        {
            diagnostic?.Invoke($"GitHub Raw PSP: filename index response was invalid: {ex.Message}");
            return [];
        }
        finally
        {
            PspTreeLock.Release();
        }
    }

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
