using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class PlatformResolutionServiceTests
{
    [Theory]
    [InlineData("FC", "fc")]
    [InlineData("Famicom", "fc")]
    [InlineData("NES", "fc")]
    [InlineData("SNES", "sfc")]
    [InlineData("PSX", "ps")]
    [InlineData("32X", "megadrive32x")]
    [InlineData("N-Gage", "symbian")]
    [InlineData("DOSBox", "dos")]
    public void ResolvePlatformId_MapsKnownAliases(string value, string expected)
    {
        Assert.Equal(expected,
            PlatformResolutionService.ResolvePlatformId(value, "Unknown"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Unknown")]
    [InlineData("unknown")]
    [InlineData("not-a-platform")]
    public void ResolvePlatformId_ReturnsNullForBlankUnknownOrUnrecognizedLabel(string? value)
    {
        Assert.Null(PlatformResolutionService.ResolvePlatformId(value, "Unknown"));
    }

    [Theory]
    [InlineData("fc", "fc")]
    [InlineData("FC", "fc")]
    [InlineData("Nintendo Family Computer / NES", "fc")]
    [InlineData("Sony PlayStation 2", "ps2")]
    public void ResolvePlatformId_ResolvesCanonicalIdsAndDisplayNames(string value, string expected)
    {
        Assert.Equal(expected,
            PlatformResolutionService.ResolvePlatformId(value, "Unknown"));
    }

    [Theory]
    [InlineData("arcade", "arcade")]
    [InlineData("cps1", "arcade")]
    [InlineData("cps2", "arcade")]
    [InlineData("mame", "arcade")]
    [InlineData("fbneo", "arcade")]
    [InlineData("naomi", "arcade")]
    [InlineData("naomi2", "arcade")]
    [InlineData("atomiswave", "arcade")]
    public void InferPlatformIdFromFolderName_MapsArcadeFoldersToUnifiedPlatform(
        string folderName, string expected)
    {
        var folder = Path.Combine(Path.GetTempPath(), "gmm-platform-tests", folderName);
        Assert.Equal(expected, PlatformResolutionService.InferPlatformIdFromFolderName(folder));
    }

    [Fact]
    public void TryGetArcadeRomFolderName_PreservesActualNestedArcadeFolderName()
    {
        var folder = Path.Combine(Path.GetTempPath(), "gmm-platform-tests", "arcade", "cps1");
        Assert.True(PlatformResolutionService.TryGetArcadeRomFolderName(folder, out var actual));
        Assert.Equal("cps1", actual);
    }

    [Fact]
    public void TryGetArcadeRomFolderName_ReturnsFalseForNonArcadePath()
    {
        var folder = Path.Combine(Path.GetTempPath(), "gmm-platform-tests", "sfc");
        Assert.False(PlatformResolutionService.TryGetArcadeRomFolderName(folder, out var actual));
        Assert.Equal("", actual);
    }

    [Fact]
    public void GetScrapePlatformId_UsesUnifiedArcadeIdForArcadeSubfoldersWhenNoManualSelection()
    {
        var game = new GameMetadata { PlatformId = "" };
        var folder = Path.Combine(Path.GetTempPath(), "gmm-platform-tests", "cps1");

        Assert.Equal("arcade", PlatformResolutionService.GetScrapePlatformId(
            game, folder, "Unknown", "arcade", "Unknown"));
    }

    [Fact]
    public void GetScrapePlatformId_ManualSelectionOverridesArcadeFolder()
    {
        var game = new GameMetadata { PlatformId = "fc" };
        var folder = Path.Combine(Path.GetTempPath(), "gmm-platform-tests", "cps1");

        Assert.Equal("fc", PlatformResolutionService.GetScrapePlatformId(
            game, folder, "FC", "fc", "Unknown"));
    }

    [Fact]
    public void GetScrapePlatformId_PrefersRecognizedUserSelection()
    {
        var game = new GameMetadata { PlatformId = "fc" };
        var folder = Path.Combine(Path.GetTempPath(), "gmm-platform-tests", "roms");

        Assert.Equal("sfc", PlatformResolutionService.GetScrapePlatformId(
            game, folder, "SNES", "fc", "Unknown"));
    }

    [Fact]
    public void GetScrapePlatformId_PreservesPerGamePlatformAfterFuzzySelection()
    {
        var game = new GameMetadata { PlatformId = "sfc" };
        var folder = Path.Combine(Path.GetTempPath(), "gmm-platform-tests", "roms");

        Assert.Equal("sfc", PlatformResolutionService.GetScrapePlatformId(
            game, folder, "FC", "fc", "Unknown"));
    }

    [Fact]
    public void GetScrapePlatformId_UsesPerGamePlatformInUnknownDirectory()
    {
        var game = new GameMetadata { PlatformId = "gba" };
        var folder = Path.Combine(Path.GetTempPath(), "gmm-platform-tests", "roms");

        Assert.Equal("gba", PlatformResolutionService.GetScrapePlatformId(
            game, folder, "Unknown", "", "Unknown"));
    }

    [Fact]
    public void GetScrapePlatformId_FallsBackToDirectoryThenGamePlatform()
    {
        var game = new GameMetadata { PlatformId = "" };
        var folder = Path.Combine(Path.GetTempPath(), "gmm-platform-tests", "roms");

        Assert.Equal("sfc", PlatformResolutionService.GetScrapePlatformId(
            game, folder, "Unknown", "sfc", "Unknown"));

        game.PlatformId = "ps";
        Assert.Equal("ps", PlatformResolutionService.GetScrapePlatformId(
            game, folder, "Unknown", "", "Unknown"));
    }

    [Fact]
    public void GetScrapePlatformId_RejectsUnknownFallbackPlatform()
    {
        var game = new GameMetadata { PlatformId = "not-a-platform" };
        var folder = Path.Combine(Path.GetTempPath(), "gmm-platform-tests", "roms");

        Assert.Equal("", PlatformResolutionService.GetScrapePlatformId(
            game, folder, "Unknown", "", "Unknown"));
    }

    [Theory]
    [InlineData("FC", "sfc", "fc")]
    [InlineData("Unknown", "sfc", "sfc")]
    [InlineData("Unknown", "", "")]
    public void GetRecognizedDirectoryPlatformId_UsesOnlyCurrentDirectoryRecognition(
        string selected, string directoryPlatform, string expected)
    {
        Assert.Equal(expected,
            PlatformResolutionService.GetRecognizedDirectoryPlatformId(
                selected, directoryPlatform, "Unknown"));
    }

    [Fact]
    public void GetGameDataFolderName_IsIndependentOfPerGameFuzzyPlatformSelection()
    {
        var selectedGamePlatforms = new[] { "fc", "ps2", "gba", "windows" };

        var storageFolders = selectedGamePlatforms
            .Select(gamePlatform =>
                PlatformResolutionService.GetGameDataFolderName(gamePlatform, "roms", "sfc"))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        Assert.Equal(new[] { "sfc" }, storageFolders);
    }

    [Theory]
    [InlineData("roms", "sfc", "sfc")]
    [InlineData("NextGen", "", "nextgen")]
    [InlineData("roms", "fc", "fc")]
    public void GetGameDataFolderNameForDirectory_IsAnchoredToDirectory(
        string romRootName, string directoryPlatformId, string expected)
    {
        var romRoot = Path.Combine(Path.GetTempPath(), "gmm-platform-tests", romRootName);

        Assert.Equal(expected,
            PlatformResolutionService.GetGameDataFolderNameForDirectory(
                romRoot, directoryPlatformId));
    }

    [Fact]
    public void GetGameDataFolderNameForDirectory_PreservesPhysicalArcadeFolder()
    {
        var romRoot = Path.Combine(Path.GetTempPath(), "gmm-platform-tests", "cps1");

        Assert.Equal("cps1",
            PlatformResolutionService.GetGameDataFolderNameForDirectory(romRoot, "arcade"));
    }

    [Fact]
    public void GetGameDataFolderName_PreservesArcadeStorageNamespace()
    {
        var folder = Path.Combine(Path.GetTempPath(), "gmm-platform-tests", "cps1");

        Assert.Equal("cps1",
            PlatformResolutionService.GetGameDataFolderName("arcade", folder, "arcade"));
    }

    [Fact]
    public void GetGameDataFolderName_UsesResolvedDirectoryPlatformBeforeFallback()
    {
        Assert.Equal("sfc",
            PlatformResolutionService.GetGameDataFolderName("fc", "roms", "sfc"));
        Assert.Equal("fc",
            PlatformResolutionService.GetGameDataFolderName("fc", "roms", ""));
    }

    [Fact]
    public void GetGameDataFolderName_ManualNonArcadePlatformOverridesArcadeFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "gmm-platform-tests", "cps1");

        Assert.Equal("fc",
            PlatformResolutionService.GetGameDataFolderName("arcade", folder, "fc"));
    }

    [Theory]
    [InlineData("NextGen", "nextgen")]
    [InlineData("Mixed Systems", "mixed systems")]
    public void GetUnknownDirectoryDataFolderName_UsesLowercaseRomRootName(
        string folderName, string expected)
    {
        var romRoot = Path.Combine(Path.GetTempPath(), "gmm-platform-tests", folderName);

        Assert.Equal(expected,
            PlatformResolutionService.GetUnknownDirectoryDataFolderName(romRoot));
    }

    [Fact]
    public void GetUnknownDirectoryDataFolderName_IsIndependentOfEachGamesPlatform()
    {
        var romRoot = Path.Combine(Path.GetTempPath(), "gmm-platform-tests", "NextGen");
        var storageFolder = PlatformResolutionService.GetUnknownDirectoryDataFolderName(romRoot);
        var gameDataPaths = new[]
        {
            AppPaths.GetGamelistPath(storageFolder, "ScreenScraper"),
            AppPaths.GetGamelistPath(storageFolder, "ScreenScraper"),
            AppPaths.GetGamelistPath(storageFolder, "ScreenScraper")
        };

        Assert.All(gameDataPaths, path => Assert.EndsWith(
            Path.Combine("GameData", "nextgen", "gamelist.xml"), path));
        Assert.Single(gameDataPaths.Distinct(StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public void GetGameMediaRelativeDirectory_StripsStorageFolderFromMixedRootPaths()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        var romPath = Path.Combine(romRoot, "cps1", "Game.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(romPath)!);
        var game = new GameMetadata { RomPath = romPath, FileName = "Game.zip", PlatformId = "arcade" };

        Assert.Equal("", PlatformResolutionService.GetGameMediaRelativeDirectory(
            game, romRoot, "cps1"));
    }

    [Fact]
    public void GetGameMediaRelativeDirectory_PreservesSubfoldersBelowStorageNamespace()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        var romPath = Path.Combine(romRoot, "fc", "genre", "Game.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(romPath)!);
        var game = new GameMetadata { RomPath = romPath, FileName = "Game.zip", PlatformId = "fc" };

        Assert.Equal("genre", PlatformResolutionService.GetGameMediaRelativeDirectory(
            game, romRoot, "fc"));
    }

    [Fact]
    public void GetGameMediaRelativeDirectory_KeepsArcadeSubfolderWhenDataNamespaceIsArcade()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms", "arcade");
        var romPath = Path.Combine(romRoot, "cps1", "Game.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(romPath)!);
        var game = new GameMetadata { RomPath = romPath, FileName = "Game.zip", PlatformId = "arcade" };

        Assert.Equal("cps1", PlatformResolutionService.GetGameMediaRelativeDirectory(
            game, romRoot, "arcade"));
    }

    [Fact]
    public void GetGameMediaRelativeDirectory_StripsNestedArcadeNamespaceFromParentRoot()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        var romPath = Path.Combine(romRoot, "arcade", "cps1", "Game.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(romPath)!);
        var game = new GameMetadata { RomPath = romPath, FileName = "Game.zip", PlatformId = "arcade" };

        Assert.Equal("", PlatformResolutionService.GetGameMediaRelativeDirectory(
            game, romRoot, "cps1"));
    }

    [Theory]
    [InlineData("arcade", "PlatformCategory_Arcade")]
    [InlineData("fc", "PlatformCategory_Nintendo")]
    [InlineData("megadrive", "PlatformCategory_Sega")]
    [InlineData("ps2", "PlatformCategory_Sony")]
    [InlineData("xbox", "PlatformCategory_Microsoft")]
    [InlineData("dos", "PlatformCategory_Computers")]
    [InlineData("symbian", "PlatformCategory_OtherEmerging")]
    public void GetPlatformCategoryKey_MapsKnownPlatformGroups(string platformId, string expected)
    {
        Assert.Equal(expected, PlatformResolutionService.GetPlatformCategoryKey(platformId));
    }
    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "gmm-platform-resolution-tests",
            Guid.NewGuid().ToString("N"));

        public TemporaryDirectory() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
    }

}
