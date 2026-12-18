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
            ["nes"] = "3",
            ["snes"] = "4",
            ["gb"] = "9",
            ["gbc"] = "10",
            ["gba"] = "12",
            ["gc"] = "13",
            ["n64"] = "14",
            ["nds"] = "15",
            ["wii"] = "16",
            ["3ds"] = "17",
            ["psx"] = "57",
            ["ps2"] = "58",
            ["psp"] = "61",
            ["arcade"] = "75",
            ["gamegear"] = "21",
            ["pcengine"] = "31",
            ["neogeo"] = "142",
            ["switch"] = "225",
            ["3do"] = "29",
            ["adam"] = "135",
            ["amiga"] = "64",
            ["amigacd32"] = "130",
            ["amstradcpc"] = "65",
            ["android"] = "63",
            ["apple2"] = "86",
            ["apple2gs"] = "217",
            ["archimedes"] = "84",
            ["arduboy"] = "263",
            ["arcadia"] = "94",
            ["astrocde"] = "44",
            ["atari800"] = "43",
            ["atarixe"] = "43",
            ["atomiswave"] = "53",
            ["bbcmicro"] = "37",
            ["cdtv"] = "129",
            ["channelf"] = "80",
            ["coco"] = "144",
            ["colecovision"] = "48",
            ["crvision"] = "241",
            ["daphne"] = "49",
            ["dragon32"] = "91",
            ["easyrpg"] = "231",
            ["electron"] = "85",
            ["fds"] = "106",
            ["flash"] = "135",
            ["fm7"] = "97",
            ["fmtowns"] = "253",
            ["fpinball"] = "199",
            ["gamate"] = "266",
            ["gamecom"] = "121",
            ["gmaster"] = "103",
            ["gx4000"] = "65",
            ["intellivision"] = "115",
            ["lcdgames"] = "75",
            ["lowresnx"] = "244",
            ["lutro"] = "206",
            ["macintosh"] = "146",
            ["megaduck"] = "90",
            ["msxturbor"] = "118",
            ["oric"] = "131",
            ["palm"] = "219",
            ["pc"] = "135",
            ["pcwindows"] = "138",
            ["pc88"] = "221",
            ["pc98"] = "208",
            ["pcfx"] = "72",
            ["plus4"] = "99",
            ["pokemonmini"] = "211",
            ["pv1000"] = "74",
            ["samcoupe"] = "213",
            ["satellaview"] = "107",
            ["scv"] = "67",
            ["sega32x"] = "19",
            ["sg-1000"] = "109",
            ["sgb"] = "127",
            ["solarus"] = "223",
            ["spectravideo"] = "218",
            ["steam"] = "138",
            ["sufami"] = "108",
            ["supergrafx"] = "105",
            ["supervision"] = "207",
            ["supracan"] = "100",
            ["ti99"] = "205",
            ["trs-80"] = "144",
            ["vircon32"] = "272",
            ["vpinball"] = "198",
            ["vsmile"] = "120",
            ["wasm4"] = "262",
            ["windows3x"] = "136",
            ["wonderswan"] = "45",
            ["wonderswancolor"] = "46",
            ["x1"] = "220",
            ["x68000"] = "79",
            ["xbox"] = "32",
            ["xbox360"] = "33",
            ["xboxone"] = "34",
            ["zmachine"] = "215",
            ["zx81"] = "77",
            ["ngage"] = "30",
            ["openbor"] = "214",
            ["pico8"] = "234",
            ["ngp"] = "25",
            ["ngpc"] = "82",
            ["pcenginecd"] = "114",
            ["psvita"] = "62",
            ["ps3"] = "59",
            ["ps4"] = "60",
            ["naomi"] = "56",
            ["windows"] = "138",
            ["dos"] = "135",
            ["neogeocd"] = "70",
            ["segacd"] = "20",
            ["saturn"] = "22",
            ["dreamcast"] = "23",
            ["atarijaguarcd"] = "171",
            ["atari5200"] = "40",
            ["atari7800"] = "41",
            ["atarijaguar"] = "27",
            ["atarilynx"] = "28",
            ["atarist"] = "42",
            ["atari2600"] = "26",
            ["vic20"] = "73",
            ["c64"] = "66",
            ["vectrex"] = "102",
            ["odyssey2"] = "104",
            ["msx2"] = "116",
            ["msx"] = "113",
            ["zxspectrum"] = "76",
            ["wiiu"] = "18",
            ["virtualboy"] = "11",
            ["pokemini"] = "211",
            ["n3ds"] = "17",
            ["famicom"] = "3",
            ["genesis"] = "1",
            ["sfc"] = "4",
            ["tg16"] = "31",
            ["tg-cd"] = "114",
            ["megacd"] = "20",
            ["megacdjp"] = "20",
            ["megadrivejp"] = "1",
            ["snesna"] = "4",
            ["sega32xjp"] = "19",
            ["sega32xna"] = "19",
            ["mark3"] = "2",
            ["neogeocdjp"] = "70",
            ["saturnjp"] = "22",
            ["n64dd"] = "14",
            ["naomi2"] = "56",
            ["naomigd"] = "56",
            ["videopac"] = "104",
            ["tanodragon"] = "91",
            ["symbian"] = "30",
            ["model2"] = "75",
            ["model3"] = "75",
            ["stv"] = "75",
            ["triforce"] = "75",
            ["type-x"] = "75",
            ["cps"] = "75",
            ["cps1"] = "75",
            ["cps2"] = "75",
            ["cps3"] = "75",
            ["mame"] = "75",
            ["fba"] = "75",
            ["fbneo"] = "75",
            ["consolearcade"] = "75",
            ["pcarcade"] = "75",
            ["laserdisc"] = "49",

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
            ["ngp"] = ["4922"], ["ngpc"] = ["4923"], ["nes"] = ["7"],
            ["odyssey2"] = ["4927"], ["pcengine"] = ["34"], ["pcenginecd"] = ["4955"],
            ["ps2"] = ["11"], ["ps3"] = ["12"], ["ps4"] = ["4919"], ["psp"] = ["13"],
            ["psvita"] = ["39"], ["psx"] = ["10"], ["pokemonmini"] = ["4957"],
            ["saturn"] = ["17"], ["scummvm"] = ["1"], ["segacd"] = ["21"],
            ["snes"] = ["6"], ["switch"] = ["4971"], ["32x"] = ["33"],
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
            ["nes"] = "22", ["snes"] = "15", ["n64"] = "9", ["gc"] = "14",
            ["wii"] = "82", ["wiiu"] = "132", ["switch"] = "203",
            ["gb"] = "10", ["gbc"] = "11", ["gba"] = "12", ["nds"] = "44",
            ["3ds"] = "101", ["virtualboy"] = "38", ["gamegear"] = "25",
            ["megadrive"] = "16", ["mastersystem"] = "26", ["saturn"] = "23",
            ["dreamcast"] = "8", ["segacd"] = "20", ["32x"] = "21",
            ["psx"] = "6", ["ps2"] = "7", ["ps3"] = "81", ["ps4"] = "141",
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
            ["nes"] = ["Nintendo NES", "NES"],
            ["snes"] = ["Super Nintendo Entertainment System", "SNES"],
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
            ["psx"] = ["PlayStation", "Sony PlayStation"],
            ["gb"] = ["Game Boy"], ["gbc"] = ["Game Boy Color"],
            ["gba"] = ["Game Boy Advance"]
        };

    private static readonly IReadOnlyDictionary<string, string[]> TheGamesDbAliases =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["nes"] = ["Nintendo NES", "NES"],
            ["snes"] = ["Super Nintendo Entertainment System", "SNES"],
            ["n64"] = ["Nintendo 64"], ["gc"] = ["GameCube", "Nintendo GameCube"],
            ["nds"] = ["Nintendo DS"], ["3ds"] = ["Nintendo 3DS", "3DS"],
            ["gb"] = ["Game Boy"], ["gbc"] = ["Game Boy Color"], ["gba"] = ["Game Boy Advance"],
            ["psx"] = ["PlayStation", "Sony PlayStation"],
            ["ps2"] = ["PlayStation 2", "Sony PlayStation 2"], ["ps3"] = ["PlayStation 3"],
            ["ps4"] = ["PlayStation 4"], ["psp"] = ["PlayStation Portable", "PSP"],
            ["psvita"] = ["PlayStation Vita", "PS Vita"],
            ["megadrive"] = ["Sega Genesis", "Mega Drive", "Genesis"],
            ["mastersystem"] = ["Sega Master System"], ["gamegear"] = ["Sega Game Gear"],
            ["saturn"] = ["Sega Saturn"], ["dreamcast"] = ["Sega Dreamcast"],
            ["segacd"] = ["Sega CD", "Mega-CD"], ["32x"] = ["Sega 32X"],
            ["naomi"] = ["Sega Naomi"], ["wii"] = ["Nintendo Wii", "Wii"],
            ["switch"] = ["Nintendo Switch"], ["wiiu"] = ["Wii U", "Nintendo Wii U"],
            ["arcade"] = ["Arcade", "Arcade Systems"], ["neogeo"] = ["Neo Geo", "SNK Neo Geo"],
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
            ["nes"] = ["Nintendo Entertainment System", "Nintendo NES"],
            ["snes"] = ["Super Nintendo Entertainment System", "SNES"],
            ["n64"] = ["Nintendo 64"], ["gc"] = ["Nintendo GameCube", "GameCube"],
            ["nds"] = ["Nintendo DS"], ["3ds"] = ["Nintendo 3DS"],
            ["gb"] = ["Game Boy"], ["gbc"] = ["Game Boy Color"], ["gba"] = ["Game Boy Advance"],
            ["psx"] = ["PlayStation", "PlayStation (PS1)"], ["ps2"] = ["PlayStation 2"],
            ["ps3"] = ["PlayStation 3"], ["ps4"] = ["PlayStation 4"],
            ["psp"] = ["PlayStation Portable"], ["psvita"] = ["PlayStation Vita", "PS Vita"],
            ["megadrive"] = ["Mega Drive", "Genesis"], ["mastersystem"] = ["Master System"],
            ["gamegear"] = ["Game Gear"], ["saturn"] = ["Sega Saturn"],
            ["dreamcast"] = ["Dreamcast", "Sega Dreamcast"], ["naomi"] = ["Sega NAOMI", "Sega Naomi"],
            ["segacd"] = ["Sega CD"], ["32x"] = ["Sega 32X"], ["switch"] = ["Nintendo Switch"],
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
            ["arcade"] = ["Arcade"]
        };

    private static readonly IReadOnlyDictionary<string, string[]> MobyGamesAliases =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["nes"] = ["NES"], ["snes"] = ["SNES", "Super Nintendo Entertainment System"],
            ["gb"] = ["Game Boy"], ["gbc"] = ["Game Boy Color"], ["gba"] = ["Game Boy Advance"],
            ["n64"] = ["Nintendo 64"], ["gc"] = ["GameCube"], ["nds"] = ["Nintendo DS"],
            ["3ds"] = ["Nintendo 3DS"], ["psx"] = ["PlayStation"], ["ps2"] = ["PlayStation 2"],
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
            ["dreamcast"] = ["Dreamcast"], ["segacd"] = ["SEGA CD"], ["32x"] = ["SEGA 32X"],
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
        yield return displayName;
        var map = provider switch
        {
            "ScreenScraper" => ScreenScraperAliases,
            "TheGamesDB" => TheGamesDbAliases,
            "IGDB" => IgdbAliases,
            "MobyGames" => MobyGamesAliases,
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
            "nes" => "Nintendo Entertainment System",
            "snes" => "Super Nintendo Entertainment System",
            "n64" => "Nintendo 64",
            "gc" => "Nintendo GameCube",
            "wii" => "Nintendo Wii",
            "wiiu" => "Nintendo Wii U",
            "switch" => "Nintendo Switch",
            "psx" => "Sony PlayStation",
            "ps2" => "Sony PlayStation 2",
            "ps3" => "Sony PlayStation 3",
            "ps4" => "Sony PlayStation 4",
            "megadrive" => "Sega Genesis",
            "mastersystem" => "Sega Master System",
            "pcengine" => "TurboGrafx-16",
            _ => fallbackName
        };
}
