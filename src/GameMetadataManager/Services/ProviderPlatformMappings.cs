using System.Text;

namespace GameMetadataManager.Services;

/// <summary>
/// Central source-specific platform identifiers and aliases. GMM platform IDs
/// remain the stable keys; provider IDs and names are never interchanged.
/// </summary>
internal static class ProviderPlatformMappings
{
    private static readonly IReadOnlyDictionary<string, string> ScreenScraperIds =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["megadrive"] = "1",
            ["mastersystem"] = "2",
            ["fc"] = "3",
            ["sfc"] = "4",
            ["megadrive32x"] = "19",
            ["3do"] = "29",
            ["atari2600"] = "26",
            ["atari5200"] = "40",
            ["atari7800"] = "41",
            ["atarijaguar"] = "27",
            ["atarijaguarcd"] = "171",
            ["pcenginecd"] = "114",
            ["pcfx"] = "72",
            ["saturn"] = "22",
            ["sg-1000"] = "109",
            ["megacd"] = "20",
            ["gb"] = "9",
            ["gbc"] = "10",
            ["gba"] = "12",
            ["gc"] = "13",
            ["n64"] = "14",
            ["nds"] = "15",
            ["wii"] = "16",
            ["3ds"] = "17",
            ["ps"] = "57",
            ["ps2"] = "58",
            ["psp"] = "61",
            ["arcade"] = "75",
            ["gamegear"] = "21",
            ["pcengine"] = "31",
            ["neogeo"] = "142",
            ["switch"] = "225",

        };

    private static readonly IReadOnlyDictionary<string, string[]> TheGamesDbIds =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["3do"] = ["25"], ["amiga"] = ["4911"], ["amigacd32"] = ["4947"],
            ["amstradcpc"] = ["4914"], ["android"] = ["4916"], ["arcade"] = ["23"],
            ["atari2600"] = ["22"], ["atari5200"] = ["26"], ["atari7800"] = ["27"],
            ["atarijaguar"] = ["28"], ["atarijaguarcd"] = ["29"], ["atarilynx"] = ["4924"],
            ["atarist"] = ["4937"], ["c64"] = ["40"], ["cdimono1"] = ["4917"],
            ["colecovision"] = ["31"], ["dreamcast"] = ["16"], ["gameandwatch"] = ["4950"],
            ["gamegear"] = ["20"], ["gb"] = ["4"], ["gba"] = ["5"], ["gbc"] = ["41"],
            ["gc"] = ["2"], ["j2me"] = ["5018"], ["mastersystem"] = ["35"],
            ["megadrive"] = ["18", "36"], ["msx"] = ["4929"], ["n64"] = ["3"],
            ["nds"] = ["8"], ["neogeo"] = ["24"], ["neogeocd"] = ["4956"],
            ["ngp"] = ["4922"], ["ngpc"] = ["4923"], ["fc"] = ["7"],
            ["odyssey2"] = ["4927"], ["pcengine"] = ["34"], ["pcenginecd"] = ["4955"],
            ["ps2"] = ["11"], ["ps3"] = ["12"], ["ps4"] = ["4919"], ["psp"] = ["13"],
            ["psvita"] = ["39"], ["ps"] = ["10"], ["pokemonmini"] = ["4957"],
            ["saturn"] = ["17"], ["scummvm"] = ["1"], ["megacd"] = ["21"],
            ["sfc"] = ["6"], ["switch"] = ["4971"], ["megadrive32x"] = ["33"],
            ["vic20"] = ["4945"], ["vectrex"] = ["4939"], ["virtualboy"] = ["4918"],
            ["wii"] = ["9"], ["wiiu"] = ["38"], ["wonderswan"] = ["4925"],
            ["wonderswancolor"] = ["4926"], ["xbox"] = ["14"], ["xbox360"] = ["15"],
            ["zxspectrum"] = ["4913"]
        };

    private static readonly IReadOnlyDictionary<string, string> MobyGamesIds =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["3do"] = "35", ["amiga"] = "19", ["amigacd32"] = "56",
            ["amstradcpc"] = "60", ["arcade"] = "143", ["atari2600"] = "28",
            ["atari5200"] = "33", ["atari7800"] = "34", ["atarilynx"] = "18",
            ["atarijaguar"] = "17", ["atarist"] = "24", ["c64"] = "27",
            ["vic20"] = "43", ["cdimono1"] = "73", ["colecovision"] = "29",
            ["intellivision"] = "30", ["odyssey2"] = "78", ["vectrex"] = "37",
            ["fc"] = "22", ["sfc"] = "15", ["n64"] = "9", ["gc"] = "14",
            ["wii"] = "82", ["wiiu"] = "132", ["switch"] = "203",
            ["gb"] = "10", ["gbc"] = "11", ["gba"] = "12", ["nds"] = "44",
            ["3ds"] = "101", ["virtualboy"] = "38", ["gamegear"] = "25",
            ["megadrive"] = "16", ["mastersystem"] = "26", ["saturn"] = "23",
            ["dreamcast"] = "8", ["megacd"] = "20", ["megadrive32x"] = "21",
            ["ps"] = "6", ["ps2"] = "7", ["ps3"] = "81", ["ps4"] = "141",
            ["psp"] = "46", ["psvita"] = "105", ["xbox"] = "13", ["xbox360"] = "69",
            ["neogeo"] = "36", ["neogeocd"] = "54", ["pcengine"] = "40",
            ["pcenginecd"] = "45", ["wonderswan"] = "48", ["wonderswancolor"] = "49",
            ["ngp"] = "52", ["ngpc"] = "53", ["msx"] = "57",
            ["zxspectrum"] = "41", ["dos"] = "2", ["j2me"] = "64",
            ["android"] = "91", ["pokemonmini"] = "152"
        };

    private static readonly IReadOnlyDictionary<string, string[]> ScreenScraperAliases =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["fc"] = ["Nintendo NES", "NES"],
            ["sfc"] = ["Super Nintendo Entertainment System", "SNES"],
            ["nds"] = ["Nintendo DS"], ["n64"] = ["Nintendo 64"],
            ["gc"] = ["GameCube", "Nintendo GameCube"],
            ["wii"] = ["Nintendo Wii", "Wii"],
            ["ps2"] = ["PlayStation 2", "Sony PlayStation 2"],
            ["psp"] = ["PlayStation Portable", "Sony PSP", "PSP"],
            ["mastersystem"] = ["Sega Master System"],
            ["gamegear"] = ["Sega Game Gear"],
            ["switch"] = ["Nintendo Switch"],
            ["3ds"] = ["Nintendo 3DS", "3DS"],
            ["megadrive"] = ["Sega Genesis", "Genesis", "Sega Megadrive", "Megadrive", "Mega Drive"],
            ["pcengine"] = ["PC Engine", "TurboGrafx-16", "TurboGrafx 16"],
            ["ps"] = ["PlayStation", "Sony PlayStation"],
            ["gb"] = ["Game Boy"], ["gbc"] = ["Game Boy Color"],
            ["gba"] = ["Game Boy Advance"]
        };

    private static readonly IReadOnlyDictionary<string, string[]> TheGamesDbAliases =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["fc"] = ["Nintendo NES", "NES"],
            ["sfc"] = ["Super Nintendo Entertainment System", "SNES"],
            ["n64"] = ["Nintendo 64"], ["gc"] = ["GameCube", "Nintendo GameCube"],
            ["nds"] = ["Nintendo DS"], ["3ds"] = ["Nintendo 3DS", "3DS"],
            ["gb"] = ["Game Boy"], ["gbc"] = ["Game Boy Color"], ["gba"] = ["Game Boy Advance"],
            ["ps"] = ["PlayStation", "Sony PlayStation"],
            ["ps2"] = ["PlayStation 2", "Sony PlayStation 2"], ["ps3"] = ["PlayStation 3"],
            ["ps4"] = ["PlayStation 4"], ["psp"] = ["PlayStation Portable", "PSP"],
            ["psvita"] = ["PlayStation Vita", "PS Vita"],
            ["megadrive"] = ["Sega Genesis", "Mega Drive", "Genesis"],
            ["mastersystem"] = ["Sega Master System"], ["gamegear"] = ["Sega Game Gear"],
            ["saturn"] = ["Sega Saturn"], ["dreamcast"] = ["Sega Dreamcast"],
            ["megacd"] = ["Sega CD", "Mega-CD"], ["megadrive32x"] = ["Sega 32X"],
            ["wii"] = ["Nintendo Wii", "Wii"],
            ["switch"] = ["Nintendo Switch"], ["wiiu"] = ["Wii U", "Nintendo Wii U"],
            ["arcade"] = ["Arcade", "Arcade Systems", "Sega Naomi", "Sega NAOMI 2", "Sega NAOMI GD-ROM", "Sammy Atomiswave"], ["neogeo"] = ["Neo Geo", "SNK Neo Geo"],
            ["neogeocd"] = ["Neo Geo CD"], ["pcengine"] = ["PC Engine", "TurboGrafx-16"],
            ["pcenginecd"] = ["TurboGrafx CD"], ["atari2600"] = ["Atari 2600"],
            ["atari5200"] = ["Atari 5200"], ["atari7800"] = ["Atari 7800"],
            ["atarilynx"] = ["Atari Lynx", "Lynx"], ["atarijaguar"] = ["Atari Jaguar", "Jaguar"],
            ["atarijaguarcd"] = ["Atari Jaguar CD"], ["atarist"] = ["Atari ST"],
            ["amiga"] = ["Commodore Amiga", "Amiga"], ["amigacd32"] = ["Amiga CD32"],
            ["c64"] = ["Commodore 64"], ["vic20"] = ["Commodore VIC-20"],
            ["amstradcpc"] = ["Amstrad CPC"], ["zxspectrum"] = ["ZX Spectrum"],
            ["msx"] = ["MSX"], ["msx2"] = ["MSX2"], ["dos"] = ["DOS"],
            ["3do"] = ["3DO"], ["cdimono1"] = ["Philips CD-i", "CD-i"],
            ["wonderswan"] = ["WonderSwan"], ["gameandwatch"] = ["Game & Watch"],
            ["pokemonmini"] = ["Pokémon mini"], ["wonderswancolor"] = ["WonderSwan Color"],
            ["ngp"] = ["Neo Geo Pocket"], ["ngpc"] = ["Neo Geo Pocket Color"],
            ["colecovision"] = ["ColecoVision"], ["intellivision"] = ["Intellivision"],
            ["vectrex"] = ["Vectrex"], ["odyssey2"] = ["Magnavox Odyssey 2"],
            ["scummvm"] = ["ScummVM"], ["pspminis"] = ["PlayStation Minis"],
            ["xbox"] = ["Xbox", "Microsoft Xbox"], ["xbox360"] = ["Xbox 360", "Microsoft Xbox 360"]
        };

    private static readonly IReadOnlyDictionary<string, string[]> IgdbAliases =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["fc"] = ["Nintendo Entertainment System", "Nintendo NES"],
            ["sfc"] = ["Super Nintendo Entertainment System", "SNES"],
            ["n64"] = ["Nintendo 64"], ["gc"] = ["Nintendo GameCube", "GameCube"],
            ["nds"] = ["Nintendo DS"], ["3ds"] = ["Nintendo 3DS"],
            ["gb"] = ["Game Boy"], ["gbc"] = ["Game Boy Color"], ["gba"] = ["Game Boy Advance"],
            ["ps"] = ["PlayStation", "PlayStation (PS1)"], ["ps2"] = ["PlayStation 2"],
            ["ps3"] = ["PlayStation 3"], ["ps4"] = ["PlayStation 4"],
            ["psp"] = ["PlayStation Portable"], ["psvita"] = ["PlayStation Vita", "PS Vita"],
            ["megadrive"] = ["Mega Drive", "Genesis"], ["mastersystem"] = ["Master System"],
            ["gamegear"] = ["Game Gear"], ["saturn"] = ["Sega Saturn"],
            ["dreamcast"] = ["Dreamcast", "Sega Dreamcast"],
            ["megacd"] = ["Sega CD"], ["megadrive32x"] = ["Sega 32X"], ["switch"] = ["Nintendo Switch"],
            ["wii"] = ["Nintendo Wii", "Wii"], ["wiiu"] = ["Wii U"],
            ["neogeo"] = ["Neo Geo"], ["neogeocd"] = ["Neo Geo CD"],
            ["pcengine"] = ["PC Engine", "TurboGrafx-16"], ["pcenginecd"] = ["TurboGrafx CD"],
            ["atari2600"] = ["Atari 2600"], ["atari5200"] = ["Atari 5200"],
            ["atari7800"] = ["Atari 7800"], ["atarilynx"] = ["Atari Lynx", "Lynx"],
            ["atarijaguar"] = ["Atari Jaguar", "Jaguar"], ["atarijaguarcd"] = ["Atari Jaguar CD"],
            ["atarist"] = ["Atari ST"], ["amiga"] = ["Amiga"], ["vic20"] = ["Commodore VIC-20"],
            ["amigacd32"] = ["Amiga CD32"], ["c64"] = ["Commodore 64"],
            ["amstradcpc"] = ["Amstrad CPC"], ["zxspectrum"] = ["ZX Spectrum"],
            ["msx"] = ["MSX"], ["msx2"] = ["MSX2"], ["dos"] = ["DOS"],
            ["3do"] = ["3DO"], ["cdimono1"] = ["CD-i", "Philips CD-i"],
            ["wonderswan"] = ["WonderSwan"], ["gameandwatch"] = ["Game & Watch"],
            ["pokemonmini"] = ["Pokémon mini"], ["wonderswancolor"] = ["WonderSwan Color"],
            ["ngp"] = ["Neo Geo Pocket"], ["ngpc"] = ["Neo Geo Pocket Color"],
            ["colecovision"] = ["ColecoVision"], ["intellivision"] = ["Intellivision"],
            ["vectrex"] = ["Vectrex"], ["xbox"] = ["Xbox"], ["xbox360"] = ["Xbox 360"],
            ["arcade"] = ["Arcade", "Sega NAOMI", "Sega NAOMI 2", "Sega NAOMI GD-ROM", "Sammy Atomiswave"]
        };

    private static readonly IReadOnlyDictionary<string, string[]> LaunchBoxAliases =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["fc"] = ["Nintendo Entertainment System", "Nintendo NES"],
            ["sfc"] = ["Super Nintendo Entertainment System", "Super Nintendo", "SNES"],
            ["n64"] = ["Nintendo 64"], ["gc"] = ["Nintendo GameCube", "GameCube"],
            ["wii"] = ["Nintendo Wii", "Wii"], ["wiiu"] = ["Nintendo Wii U", "Wii U"],
            ["switch"] = ["Nintendo Switch"],
            ["ps"] = ["Sony PlayStation", "PlayStation"],
            ["ps2"] = ["Sony PlayStation 2", "PlayStation 2"],
            ["ps3"] = ["Sony PlayStation 3", "PlayStation 3"],
            ["ps4"] = ["Sony PlayStation 4", "PlayStation 4"],
            ["psp"] = ["Sony PSP", "PlayStation Portable"],
            ["megadrive"] = ["Sega Genesis", "Sega Mega Drive", "Mega Drive", "Genesis"],
            ["mastersystem"] = ["Sega Master System", "Master System"],
            ["gamegear"] = ["Sega Game Gear", "Game Gear"],
            ["pcengine"] = ["TurboGrafx-16", "PC Engine"],
            ["megacd"] = ["Sega CD", "Mega-CD"], ["megadrive32x"] = ["Sega 32X"]
        };

    private static readonly IReadOnlyDictionary<string, string[]> EsDeAliases = BuildEsDeAliases();

    private static IReadOnlyDictionary<string, string[]> BuildEsDeAliases()
    {
        var systems = GameMetadataManager.Domain.EsDeSystemCatalog.All;
        var tagOwners = systems
            .SelectMany(system => system.PlatformIds.Select(tag =>
                (Tag: tag, CanonicalId: GameMetadataManager.Domain.EsDeSystemCatalog.GetCanonicalId(system))))
            .GroupBy(item => item.Tag, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key,
                group => group.Select(item => item.CanonicalId)
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
                StringComparer.OrdinalIgnoreCase);

        var aliases = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var group in systems.GroupBy(
            GameMetadataManager.Domain.EsDeSystemCatalog.GetCanonicalId,
            StringComparer.OrdinalIgnoreCase))
        {
            var values = group.SelectMany(system =>
                    new[] { system.Name, system.FullName }
                        .Concat(system.PlatformIds.Where(tag =>
                            tagOwners.TryGetValue(tag, out var owners) && owners.Length == 1)))
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            aliases[group.Key] = values;
        }
        return aliases;
    }

    private static readonly IReadOnlyDictionary<string, string[]> MobyGamesAliases =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["fc"] = ["NES"], ["sfc"] = ["SNES", "Super Nintendo Entertainment System"],
            ["gb"] = ["Game Boy"], ["gbc"] = ["Game Boy Color"], ["gba"] = ["Game Boy Advance"],
            ["n64"] = ["Nintendo 64"], ["gc"] = ["GameCube"], ["nds"] = ["Nintendo DS"],
            ["3ds"] = ["Nintendo 3DS"], ["ps"] = ["PlayStation"], ["ps2"] = ["PlayStation 2"],
            ["ps3"] = ["PlayStation 3"], ["ps4"] = ["PlayStation 4"],
            ["psp"] = ["PSP", "PlayStation Portable"], ["psvita"] = ["PlayStation Vita", "PS Vita"],
            ["megadrive"] = ["Genesis", "Mega Drive"], ["mastersystem"] = ["Master System"],
            ["gamegear"] = ["Game Gear"], ["pcengine"] = ["TurboGrafx-16"],
            ["pcenginecd"] = ["TurboGrafx CD"], ["neogeo"] = ["Neo Geo"],
            ["neogeocd"] = ["Neo Geo CD"], ["ngp"] = ["Neo Geo Pocket"],
            ["ngpc"] = ["Neo Geo Pocket Color"], ["virtualboy"] = ["Virtual Boy"],
            ["atari2600"] = ["Atari 2600"], ["atari5200"] = ["Atari 5200"],
            ["atari7800"] = ["Atari 7800"], ["atarilynx"] = ["Lynx"],
            ["atarijaguar"] = ["Jaguar"], ["atarijaguarcd"] = ["Atari Jaguar CD"],
            ["amiga"] = ["Amiga"], ["amigacd32"] = ["Amiga CD32"],
            ["c64"] = ["Commodore 64"], ["vic20"] = ["Commodore VIC-20"],
            ["amstradcpc"] = ["Amstrad CPC"], ["zxspectrum"] = ["ZX Spectrum"],
            ["msx"] = ["MSX"], ["dos"] = ["DOS"], ["3do"] = ["3DO"],
            ["cdimono1"] = ["CD-i"], ["wonderswan"] = ["WonderSwan"],
            ["wonderswancolor"] = ["WonderSwan Color"], ["gameandwatch"] = ["Game & Watch"],
            ["pokemonmini"] = ["Pokémon mini"], ["odyssey2"] = ["Magnavox Odyssey 2"],
            ["colecovision"] = ["ColecoVision"], ["intellivision"] = ["Intellivision"],
            ["vectrex"] = ["Vectrex"], ["saturn"] = ["SEGA Saturn"],
            ["dreamcast"] = ["Dreamcast"], ["megacd"] = ["SEGA CD"], ["megadrive32x"] = ["SEGA 32X"],
            ["wii"] = ["Wii", "Nintendo Wii"], ["wiiu"] = ["Wii U"],
            ["xbox"] = ["Xbox"], ["xbox360"] = ["Xbox 360"], ["arcade"] = ["Arcade"]
        };

    public static bool TryGetScreenScraperId(string platformId, out string systemId) =>
        ScreenScraperIds.TryGetValue(platformId, out systemId!);

    public static string[] GetTheGamesDbIds(string platformId) =>
        TheGamesDbIds.TryGetValue(platformId, out var ids) ? ids : [];

    public static bool TryGetMobyGamesId(string platformId, out string sourceId) =>
        MobyGamesIds.TryGetValue(platformId, out sourceId!);

    public static IEnumerable<string> GetAliases(string provider, string platformId, string displayName)
    {
        // Every provider resolves against the same canonical GMM platform key.
        // ES-DE directory names and full names are useful provider aliases, but
        // shared tags (for example "arcade") must never identify one system.
        yield return displayName;
        if (EsDeAliases.TryGetValue(platformId, out var esdeAliases))
            foreach (var alias in esdeAliases)
                yield return alias;

        var map = provider switch
        {
            "ScreenScraper" => ScreenScraperAliases,
            "TheGamesDB" => TheGamesDbAliases,
            "IGDB" => IgdbAliases,
            "MobyGames" => MobyGamesAliases,
            "LaunchBox" => LaunchBoxAliases,
            _ => null
        };
        if (map is not null && map.TryGetValue(platformId, out var aliases))
            foreach (var alias in aliases)
                yield return alias;
    }

    public static string NormalizeName(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormKC);
        return new string(normalized.Where(char.IsLetterOrDigit)
            .Select(char.ToLowerInvariant).ToArray());
    }

    public static string GetLaunchBoxName(string platformId, string fallbackName) =>
        platformId.ToLowerInvariant() switch
        {
            "fc" => "Nintendo Entertainment System",
            "sfc" => "Super Nintendo Entertainment System",
            "n64" => "Nintendo 64",
            "gc" => "Nintendo GameCube",
            "wii" => "Nintendo Wii",
            "wiiu" => "Nintendo Wii U",
            "switch" => "Nintendo Switch",
            "ps" => "Sony PlayStation",
            "ps2" => "Sony PlayStation 2",
            "ps3" => "Sony PlayStation 3",
            "ps4" => "Sony PlayStation 4",
            "megadrive" => "Sega Genesis",
            "megacd" => "Sega CD",
            "megadrive32x" => "Sega 32X",
            "mastersystem" => "Sega Master System",
            "pcengine" => "TurboGrafx-16",
            _ => fallbackName
        };
}
