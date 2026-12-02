namespace GameMetadataManager.Domain;

public sealed record PlatformDefinition(string Id, string DisplayName, string[] Extensions)
{
    public static IReadOnlyList<PlatformDefinition> All { get; } =
    [
        new("nes", "Nintendo Entertainment System", [".nes", ".unf", ".unif"]),
        new("snes", "Super Nintendo", [".sfc", ".smc"]),
        new("gb", "Game Boy", [".gb"]),
        new("gbc", "Game Boy Color", [".gbc"]),
        new("gba", "Game Boy Advance", [".gba"]),
        new("nds", "Nintendo DS", [".nds"]),
        new("3ds", "Nintendo 3DS", [".3ds", ".3dsx", ".cia", ".cxi", ".cci", ".bcci"]),
        new("n64", "Nintendo 64", [".z64", ".n64", ".v64"]),
        new("gc", "Nintendo GameCube", [".iso", ".gcm", ".rvz", ".ciso", ".wbfs"]),
        new("wii", "Nintendo Wii", [".wbfs", ".wud", ".wux", ".rvz"]),
        new("psx", "Sony PlayStation", [".cue", ".chd", ".pbp", ".iso", ".bin"]),
        new("ps2", "Sony PlayStation 2", [".iso", ".chd", ".cso", ".bin"]),
        new("psp", "Sony PSP", [".iso", ".cso", ".pbp"]),
        new("megadrive", "Sega Mega Drive", [".md", ".gen", ".bin"]),
        new("mastersystem", "Sega Master System", [".sms"]),
        new("gamegear", "Sega Game Gear", [".gg"]),
        new("arcade", "Arcade", [".zip", ".7z"]),
        new("pcengine", "PC Engine", [".pce", ".cue", ".chd"]),
        new("neogeo", "Neo Geo", [".zip"]),
        new("switch", "Nintendo Switch", [".nsp", ".xci"])
    ];
}
