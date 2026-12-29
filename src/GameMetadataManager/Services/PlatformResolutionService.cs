using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Resolves platform identifiers and local GameData namespaces from user selections
/// and ROM folder paths. UI controls remain outside this service.
/// </summary>
public static class PlatformResolutionService
{
    private static readonly IReadOnlyDictionary<string, string> PlatformAliases =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["FC"] = "fc",
            ["Famicom"] = "fc",
            ["Nintendo FC"] = "fc",
            ["NES"] = "fc",
            ["SFC"] = "sfc",
            ["Super NES"] = "sfc",
            ["Super Famicom"] = "sfc",
            ["Super Nintendo"] = "sfc",
            ["Mega-CD"] = "megacd",
            ["Mega CD"] = "megacd",
            ["Sega CD"] = "megacd",
            ["Sega 32X"] = "megadrive32x",
            ["32X"] = "megadrive32x",
            ["Symbian"] = "symbian",
            ["DOSBox"] = "dos",
            ["PC DOS"] = "dos",
            ["PC Windows"] = "windows",
            ["Windows PC"] = "windows",
            ["MD"] = "megadrive",
            ["GENESIS"] = "megadrive",
            ["MegaDrive"] = "megadrive",
            ["Mega Drive"] = "megadrive",
            ["Sega Mega Drive"] = "megadrive",
            ["Sega Genesis"] = "megadrive",
            ["PS"] = "ps",
            ["PSX"] = "ps",
            ["PlayStation"] = "ps",
            ["PSV"] = "psvita",
            ["PS Vita"] = "psvita",
            ["Game Watch"] = "gameandwatch",
            ["Game & Watch"] = "gameandwatch",
            ["Lynx"] = "atarilynx",
            ["Atari Lynx"] = "atarilynx",
            ["N-Gage"] = "symbian",
            ["Nokia N-Gage"] = "symbian",
            ["Neo Geo Pocket"] = "ngp",
            ["NeoGeo Pocket"] = "ngp",
            ["Neo Geo Pocket Color"] = "ngpc",
            ["NeoGeo Pocket Color"] = "ngpc",
            ["WonderSwan"] = "wonderswan",
            ["WonderSwan Color"] = "wonderswancolor",
            ["Bandai WonderSwan"] = "wonderswan",
            ["Bandai WonderSwan Color"] = "wonderswancolor",
            ["ScummVM"] = "scummvm",
            ["TIC-80"] = "tic80",
            ["PrBoom"] = "prboom"
        };

    private static readonly HashSet<string> ArcadeRomFolderNames = new(StringComparer.OrdinalIgnoreCase)
    {
        // Names are normalized (letters/digits only) before lookup.
        "arcade", "atomiswave", "consolearcade", "cps", "cps1", "cps2", "cps3",
        "fba", "fbneo", "fbalpha", "finalburnalpha", "finalburnneo", "mame",
        "mameadvmame", "model2", "model3", "naomi", "naomi2", "naomigd",
        "neogeo", "pcarcade", "stv", "triforce", "typex", "hbmame", "raine"
    };

    public static string? ResolvePlatformId(string? value, string unrecognizedPlatformLabel)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Equals(unrecognizedPlatformLabel, StringComparison.OrdinalIgnoreCase))
            return null;
        var trimmed = value.Trim();
        if (PlatformAliases.TryGetValue(trimmed, out var aliasId)) return aliasId;
        if (EsDeSystemCatalog.TryResolvePlatformId(trimmed, out var esdePlatformId) &&
            PlatformDefinition.All.Any(platform =>
                platform.Id.Equals(esdePlatformId, StringComparison.OrdinalIgnoreCase)))
            return esdePlatformId;
        var match = PlatformDefinition.All.FirstOrDefault(platform =>
            platform.Id.Equals(trimmed, StringComparison.OrdinalIgnoreCase) ||
            platform.DisplayName.Equals(trimmed, StringComparison.OrdinalIgnoreCase));
        return match?.Id;
    }

    public static string GetScrapePlatformId(
        GameMetadata game, string currentFolder, string selectedPlatformValue, string directoryPlatformId,
        string unrecognizedPlatformLabel)
    {
        var selected = ResolvePlatformId(selectedPlatformValue, unrecognizedPlatformLabel);
        var directory = PlatformDefinition.All.Any(platform =>
            platform.Id.Equals(directoryPlatformId, StringComparison.OrdinalIgnoreCase))
            ? directoryPlatformId : null;
        var gamePlatform = ResolvePlatformId(game.PlatformId, unrecognizedPlatformLabel);

        // A top-level selection that changes the directory's platform wins.
        if (!string.IsNullOrWhiteSpace(selected) &&
            (directory is null || !selected.Equals(directory, StringComparison.OrdinalIgnoreCase)))
            return selected;

        // In an unknown directory, or after a per-game fuzzy-search choice, the
        // individual game's resolved platform must not be replaced by another
        // game's or the directory's platform.
        if (!string.IsNullOrWhiteSpace(gamePlatform) &&
            (directory is null || !gamePlatform.Equals(directory, StringComparison.OrdinalIgnoreCase)))
            return gamePlatform;

        if (!string.IsNullOrWhiteSpace(selected))
            return selected;
        if (!string.IsNullOrWhiteSpace(gamePlatform))
            return gamePlatform;

        // Arcade ROM collections can be stored in separate folders (cps1, mame,
        // fbneo, etc.), but all metadata providers must query them as arcade.
        if (TryGetArcadeRomFolderName(currentFolder, out _))
            return "arcade";

        return directory ?? "";
    }

    public static string GetRecognizedDirectoryPlatformId(
        string? selectedPlatformValue, string directoryPlatformId, string unrecognizedPlatformLabel)
    {
        var selected = ResolvePlatformId(selectedPlatformValue, unrecognizedPlatformLabel);
        if (!string.IsNullOrWhiteSpace(selected))
            return selected;

        return PlatformDefinition.All.Any(platform =>
            platform.Id.Equals(directoryPlatformId, StringComparison.OrdinalIgnoreCase))
            ? directoryPlatformId
            : "";
    }

    public static string GetGameDataFolderName(
        string? fallbackPlatformId, string romRootFolder, string directoryPlatformId)
    {
        // A manually selected non-arcade platform overrides a conflicting
        // arcade-looking folder name. The canonical arcade platform still keeps
        // the physical collection folder (cps1, mame, fbneo, etc.) as its namespace.
        if (!string.IsNullOrWhiteSpace(directoryPlatformId) &&
            !directoryPlatformId.Equals("arcade", StringComparison.OrdinalIgnoreCase) &&
            PlatformDefinition.All.Any(platform =>
                platform.Id.Equals(directoryPlatformId, StringComparison.OrdinalIgnoreCase)))
            return directoryPlatformId;

        if (TryGetArcadeRomFolderName(romRootFolder, out var arcadeFolderName))
            return arcadeFolderName;

        if (PlatformDefinition.All.Any(platform =>
                platform.Id.Equals(directoryPlatformId, StringComparison.OrdinalIgnoreCase)))
            return directoryPlatformId;

        if (!string.IsNullOrWhiteSpace(fallbackPlatformId) &&
            PlatformDefinition.All.Any(platform =>
                platform.Id.Equals(fallbackPlatformId, StringComparison.OrdinalIgnoreCase)))
            return fallbackPlatformId;

        return string.IsNullOrWhiteSpace(fallbackPlatformId) ? "" : fallbackPlatformId;
    }

    public static string GetGameDataFolderNameForDirectory(
        string romRootFolder, string directoryPlatformId)
    {
        var hasDirectoryPlatform = PlatformDefinition.All.Any(platform =>
            platform.Id.Equals(directoryPlatformId, StringComparison.OrdinalIgnoreCase));
        if (!hasDirectoryPlatform && !TryGetArcadeRomFolderName(romRootFolder, out _))
            return GetUnknownDirectoryDataFolderName(romRootFolder);

        return GetGameDataFolderName(directoryPlatformId, romRootFolder, directoryPlatformId);
    }

    public static string GetUnknownDirectoryDataFolderName(string romRootFolder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(romRootFolder);
        var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(romRootFolder));
        var folderName = Path.GetFileName(fullPath);
        if (string.IsNullOrWhiteSpace(folderName))
            throw new ArgumentException("ROM root must have a directory name.", nameof(romRootFolder));
        return folderName.ToLowerInvariant();
    }

    public static string GetGameMediaRelativeDirectory(
        GameMetadata game, string romRootFolder, string gameDataFolderName)
    {
        ArgumentNullException.ThrowIfNull(game);
        var relativeDirectory = GamelistWorkspaceService.GetGameRomRelativeDirectory(
            game, romRootFolder);
        if (string.IsNullOrWhiteSpace(relativeDirectory)) return "";

        var segments = relativeDirectory.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar, '/', '\\'],
            StringSplitOptions.RemoveEmptyEntries);
        var storageIndex = Array.FindIndex(segments, segment =>
            segment.Equals(gameDataFolderName, StringComparison.OrdinalIgnoreCase));
        if (storageIndex >= 0)
            segments = segments.Skip(storageIndex + 1).ToArray();

        return segments.Length == 0 ? "" : Path.Combine(segments);
    }

    public static bool TryGetArcadeRomFolderName(string folder, out string folderName)
    {
        folderName = "";
        if (string.IsNullOrWhiteSpace(folder)) return false;

        string current;
        try { current = Path.GetFullPath(folder); }
        catch { return false; }

        while (!string.IsNullOrWhiteSpace(current))
        {
            var candidate = Path.GetFileName(Path.TrimEndingDirectorySeparator(current));
            var normalized = new string(candidate.Where(char.IsLetterOrDigit).ToArray());
            if (ArcadeRomFolderNames.Contains(normalized) ||
                normalized.StartsWith("mame", StringComparison.OrdinalIgnoreCase) ||
                normalized.StartsWith("fbneo", StringComparison.OrdinalIgnoreCase) ||
                normalized.StartsWith("fbalpha", StringComparison.OrdinalIgnoreCase))
            {
                folderName = candidate;
                return true;
            }

            var parent = Directory.GetParent(current)?.FullName;
            if (string.IsNullOrWhiteSpace(parent) ||
                parent.Equals(current, StringComparison.OrdinalIgnoreCase))
                break;
            current = parent;
        }

        return false;
    }

    public static string? InferPlatformIdFromFolderName(string folder)
    {
        if (TryGetArcadeRomFolderName(folder, out _))
            return "arcade";

        var folderName = Path.GetFileName(Path.TrimEndingDirectorySeparator(folder));
        var normalized = new string(folderName.Where(char.IsLetterOrDigit).ToArray());
        var alias = PlatformAliases.FirstOrDefault(pair =>
            new string(pair.Key.Where(char.IsLetterOrDigit).ToArray())
                .Equals(normalized, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrEmpty(alias.Value)) return alias.Value;
        if (EsDeSystemCatalog.TryResolvePlatformId(folderName, out var esdePlatformId) &&
            PlatformDefinition.All.Any(platform =>
                platform.Id.Equals(esdePlatformId, StringComparison.OrdinalIgnoreCase)))
            return esdePlatformId;
        var match = PlatformDefinition.All.FirstOrDefault(platform =>
            platform.Id.Equals(folderName, StringComparison.OrdinalIgnoreCase) ||
            new string(platform.DisplayName.Where(char.IsLetterOrDigit).ToArray())
                .Equals(normalized, StringComparison.OrdinalIgnoreCase));
        return match?.Id;
    }

    public static string GetPlatformCategoryKey(string platformId)
    {
        var id = platformId.ToLowerInvariant();

        if (id is "arcade" or "daphne")
            return "PlatformCategory_Arcade";

        if (id is "fc" or "sfc" or "n64" or "gc" or "wii" or "wiiu" or "switch" or
            "gb" or "gbc" or "gba" or "nds" or "3ds" or "virtualboy" or "gameandwatch" or
            "fds" or "pokemonmini" or "satellaview" or "sgb" or "sufami")
            return "PlatformCategory_Nintendo";

        if (id is "megadrive" or "mastersystem" or "gamegear" or "saturn" or "dreamcast" or
            "megacd" or "megadrive32x" or "sg-1000")
            return "PlatformCategory_Sega";

        if (id is "ps" or "ps2" or "ps3" or "ps4" or "psp" or "psvita" or "pspminis")
            return "PlatformCategory_Sony";

        if (id is "xbox" or "xbox360" or "xboxone")
            return "PlatformCategory_Microsoft";

        if (id is "adam" or "amiga" or "amstradcpc" or "apple2" or "apple2gs" or
            "archimedes" or "atari800" or "atarist" or "atarixe" or "bbcmicro" or
            "c64" or "coco" or "dos" or "dragon32" or "electron" or "fm7" or
            "fmtowns" or "macintosh" or "msx" or "msx2" or "msxturbor" or
            "moto" or "pc" or "pc88" or "pc98" or "plus4" or "samcoupe" or
            "spectravideo" or "steam" or "ti99" or "trs-80" or "vic20" or
            "windows" or "windows3x" or "x1" or "x68000" or "zx81" or
            "zxnext" or "zxspectrum")
            return "PlatformCategory_Computers";

        if (id is "android" or "arduboy" or "chailove" or "easyrpg" or "flash" or
            "fpinball" or "j2me" or "love" or "lowresnx" or "lutro" or "mess" or
            "mugen" or "openbor" or "palm" or "pico8" or "prboom" or "scummvm" or
            "solarus" or "symbian" or "tic80" or "vircon32" or "vpinball" or
            "wasm4" or "zmachine")
            return "PlatformCategory_OtherEmerging";

        // Any newly added ES-DE platform remains visible even before it receives
        // a more specific classification.
        return "PlatformCategory_OtherConsoles";
    }
}
