using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class RomLibraryScanServiceTests
{
    [Fact]
    public async Task ScanAsync_AssignsManuallySelectedPlatformToAmbiguousExtensions()
    {
        using var temp = new TemporaryDirectory();
        WriteFile(temp.Path, "Game.bin");

        var result = await CreateService().ScanAsync(
            temp.Path, "FC", "", temp.Path, "TestProvider", "Unrecognized");

        var game = Assert.Single(result.Games);
        Assert.Equal("fc", game.PlatformId);
        Assert.Equal("fc", result.DirectoryPlatformId);
        Assert.False(result.ImportedExistingGamelist);
        Assert.True(result.MissingProviderGamelist);
        Assert.Empty(result.GamelistPath);
    }

    [Fact]
    public async Task ScanAsync_UnknownDirectoryPreservesIndependentRomPlatformDetection()
    {
        using var temp = new TemporaryDirectory();
        WriteFile(temp.Path, "01-ArduboyGame.arduboy");
        WriteFile(temp.Path, "02-GameBoyGame.gba");
        WriteFile(temp.Path, "03-NintendoGame.nes");
        WriteFile(temp.Path, "99-Nintendo64Game.z64");

        var result = await CreateService().ScanAsync(
            temp.Path, "Unrecognized", "", temp.Path, "TestProvider", "Unrecognized");

        Assert.Equal("", result.DirectoryPlatformId);
        Assert.Equal(4, result.Games.Count);
        Assert.Equal("arduboy", result.Games.Single(game => game.FileName == "01-ArduboyGame.arduboy").PlatformId);
        Assert.Equal("gba", result.Games.Single(game => game.FileName == "02-GameBoyGame.gba").PlatformId);
        // .nes is shared by NES, Famicom and Famicom Disk System in the ES-DE catalogue.
        // It must stay unknown so the game can be handled through per-game fuzzy search.
        Assert.Equal("unknown", result.Games.Single(game => game.FileName == "03-NintendoGame.nes").PlatformId);
        Assert.Equal("n64", result.Games.Single(game => game.FileName == "99-Nintendo64Game.z64").PlatformId);
        Assert.Empty(result.GamelistPath);
        Assert.Equal(4, result.MainMetadataMissingRomPaths.Count);
    }

    [Fact]
    public async Task ScanAsync_UnknownDirectoryImportsExistingSharedProviderGamelist()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Directory.CreateDirectory(Path.Combine(temp.Path, "NextGen")).FullName;
        WriteFile(romRoot, "ps/PlayStationGame.bin");
        WriteFile(romRoot, "saturn/SaturnGame.cue");

        var storageFolder = "nextgen";
        var gamelistPath = AppPaths.GetGamelistPath(storageFolder, "TestProvider");
        Directory.CreateDirectory(Path.GetDirectoryName(gamelistPath)!);
        try
        {
            await File.WriteAllTextAsync(gamelistPath,
                "<gameList>" +
                "<game><path>./ps/PlayStationGame.bin</path><name>PlayStation metadata</name><desc>PS description</desc></game>" +
                "<game><path>./saturn/SaturnGame.cue</path><name>Saturn metadata</name><desc>Saturn description</desc></game>" +
                "</gameList>");

            var result = await CreateService().ScanAsync(
                romRoot, "Unrecognized", "", romRoot, "TestProvider", "Unrecognized");

            Assert.Equal("", result.DirectoryPlatformId);
            Assert.True(result.ImportedExistingGamelist);
            Assert.False(result.MissingProviderGamelist);
            Assert.Equal(gamelistPath, result.GamelistPath);
            Assert.Equal(2, result.ImportedCount);
            Assert.Equal("PlayStation metadata",
                result.Games.Single(game => game.FileName == "PlayStationGame.bin").Name);
            Assert.Equal("Saturn metadata",
                result.Games.Single(game => game.FileName == "SaturnGame.cue").Name);
        }
        finally
        {
            if (File.Exists(gamelistPath)) File.Delete(gamelistPath);
            var providerDirectory = Path.GetDirectoryName(gamelistPath)!;
            if (Directory.Exists(providerDirectory) &&
                !Directory.EnumerateFileSystemEntries(providerDirectory).Any())
                Directory.Delete(providerDirectory);
        }
    }

    [Fact]
    public async Task ScanAsync_UnknownDirectoryDoesNotPromoteLastN64RomToDirectoryPlatform()
    {
        using var temp = new TemporaryDirectory();
        WriteFile(temp.Path, "01-Game.arduboy");
        WriteFile(temp.Path, "02-Game.gba");
        WriteFile(temp.Path, "99-Game.z64");

        var result = await CreateService().ScanAsync(
            temp.Path, "Unrecognized", "", temp.Path, "TestProvider", "Unrecognized");

        Assert.Equal("", result.DirectoryPlatformId);
        Assert.Equal("n64", result.Games.Single(game => game.FileName == "99-Game.z64").PlatformId);
        Assert.Equal(new[] { "arduboy", "gba", "n64" }, result.Games
            .OrderBy(game => game.FileName, StringComparer.OrdinalIgnoreCase)
            .Select(game => game.PlatformId));
    }

    [Fact]
    public async Task ScanAsync_PersistedManualPlatformOverridesRecognizedFolderName()
    {
        using var temp = new TemporaryDirectory();
        var folder = Directory.CreateDirectory(Path.Combine(temp.Path, "cps1")).FullName;
        WriteFile(folder, "Game.nes");

        var result = await CreateService().ScanAsync(
            folder, "Unrecognized", "sfc", temp.Path, "TestProvider", "Unrecognized");

        Assert.Equal("sfc", result.DirectoryPlatformId);
        Assert.Equal("sfc", Assert.Single(result.Games).PlatformId);
    }

    [Fact]
    public async Task ScanAsync_ManualPlatformSelectionOverridesArcadeFolderName()
    {
        using var temp = new TemporaryDirectory();
        var folder = Directory.CreateDirectory(Path.Combine(temp.Path, "cps1")).FullName;
        WriteFile(folder, "Game.nes");

        var result = await CreateService().ScanAsync(
            folder, "FC", "", temp.Path, "TestProvider", "Unrecognized");

        Assert.Equal("fc", result.DirectoryPlatformId);
        Assert.Equal("fc", Assert.Single(result.Games).PlatformId);
    }

    [Fact]
    public async Task ScanAsync_ManualPlatformSelectionOverridesPerRomDetection()
    {
        using var temp = new TemporaryDirectory();
        WriteFile(temp.Path, "NintendoGame.nes");
        WriteFile(temp.Path, "GameBoyGame.gba");

        var result = await CreateService().ScanAsync(
            temp.Path, "FC", "", temp.Path, "TestProvider", "Unrecognized");

        Assert.Equal("fc", result.DirectoryPlatformId);
        Assert.All(result.Games, game => Assert.Equal("fc", game.PlatformId));
    }

    [Fact]
    public async Task ScanAsync_RecognizedFolderPlatformOverridesPerRomDetection()
    {
        using var temp = new TemporaryDirectory();
        var folder = Directory.CreateDirectory(Path.Combine(temp.Path, "fc")).FullName;
        WriteFile(folder, "GameBoyGame.gba");

        var result = await CreateService().ScanAsync(
            folder, "Unrecognized", "", temp.Path, "TestProvider", "Unrecognized");

        Assert.Equal("fc", result.DirectoryPlatformId);
        Assert.Equal("fc", Assert.Single(result.Games).PlatformId);
    }

    [Fact]
    public async Task ScanAsync_DoesNotTreatPngArtworkAsRomForOtherPlatforms()
    {
        using var temp = new TemporaryDirectory();
        WriteFile(temp.Path, "Game.nes");
        WriteFile(temp.Path, "cover.png");

        var result = await CreateService().ScanAsync(
            temp.Path, "FC", "", temp.Path, "TestProvider", "Unrecognized");

        Assert.Equal(new[] { "Game.nes" }, result.Games.Select(game => game.FileName));
    }

    [Fact]
    public async Task ScanAsync_KeepsPico8PngCartridgesWhenPico8IsSelected()
    {
        using var temp = new TemporaryDirectory();
        WriteFile(temp.Path, "Cartridge.png");

        var result = await CreateService().ScanAsync(
            temp.Path, "pico8", "", temp.Path, "TestProvider", "Unrecognized");

        var game = Assert.Single(result.Games);
        Assert.Equal("Cartridge.png", game.FileName);
        Assert.Equal("pico8", game.PlatformId);
    }

    [Fact]
    public async Task ScanAsync_KeepsTic80PngCartridgesWhenTic80IsSelected()
    {
        using var temp = new TemporaryDirectory();
        WriteFile(temp.Path, "Cartridge.png");

        var result = await CreateService().ScanAsync(
            temp.Path, "tic80", "", temp.Path, "TestProvider", "Unrecognized");

        var game = Assert.Single(result.Games);
        Assert.Equal("Cartridge.png", game.FileName);
        Assert.Equal("tic80", game.PlatformId);
    }

    [Fact]
    public async Task ScanAsync_ExplicitPlatformSelectionOverridesPreviousPico8Selection()
    {
        using var temp = new TemporaryDirectory();
        WriteFile(temp.Path, "Game.nes");
        WriteFile(temp.Path, "cover.png");

        var result = await CreateService().ScanAsync(
            temp.Path, "FC", "pico8", temp.Path, "TestProvider", "Unrecognized");

        Assert.Equal(new[] { "Game.nes" }, result.Games.Select(game => game.FileName));
    }

    [Fact]
    public async Task ScanAsync_KeepsPico8PngCartridgesWhenFolderIdentifiesPico8()
    {
        using var temp = new TemporaryDirectory();
        var folder = Directory.CreateDirectory(Path.Combine(temp.Path, "pico8")).FullName;
        WriteFile(folder, "Cartridge.png");
        WriteFile(folder, Path.Combine("images", "cover.png"));

        var result = await CreateService().ScanAsync(
            folder, "Unrecognized", "", temp.Path, "TestProvider", "Unrecognized");

        var game = Assert.Single(result.Games);
        Assert.Equal("Cartridge.png", game.FileName);
        Assert.All(result.Games, game => Assert.Equal("pico8", game.PlatformId));
    }

    [Fact]
    public async Task ScanAsync_UsesArcadeCollectionForEveryRomInArcadeSubfolder()
    {
        using var temp = new TemporaryDirectory();
        var folder = Directory.CreateDirectory(Path.Combine(temp.Path, "cps1")).FullName;
        WriteFile(folder, "Game.zip");

        var result = await CreateService().ScanAsync(
            folder, "Unrecognized", "", temp.Path, "TestProvider", "Unrecognized");

        var game = Assert.Single(result.Games);
        Assert.Equal("arcade", game.PlatformId);
        Assert.Equal("arcade", result.DirectoryPlatformId);
        Assert.True(result.IsArcadeRomFolder);
    }

    [Fact]
    public async Task ScanAsync_InfersDirectoryPlatformFromFolderWhenNoPlatformIsSelected()
    {
        using var temp = new TemporaryDirectory();
        var folder = Directory.CreateDirectory(Path.Combine(temp.Path, "fc")).FullName;
        WriteFile(folder, "Game.nes");

        var result = await CreateService().ScanAsync(
            folder, "Unrecognized", "", temp.Path, "TestProvider", "Unrecognized");

        Assert.Equal("fc", result.DirectoryPlatformId);
        Assert.Single(result.Games);
    }

    [Fact]
    public async Task ScanAsync_ImportsOnlyTheSelectedProviderGamelist()
    {
        using var temp = new TemporaryDirectory();
        var romFolder = Directory.CreateDirectory(Path.Combine(temp.Path, "fc")).FullName;
        WriteFile(romFolder, "Game.nes");

        var gamelistPath = AppPaths.GetGamelistPath("fc", "TestProvider");
        var otherProviderPath = AppPaths.GetGamelistPath("fc", "OtherProvider");
        Directory.CreateDirectory(Path.GetDirectoryName(gamelistPath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(otherProviderPath)!);
        var createdFiles = new[] { gamelistPath, otherProviderPath };
        try
        {
            await File.WriteAllTextAsync(gamelistPath,
                "<gameList><game><path>./Game.nes</path><name>Selected Provider</name></game></gameList>");
            await File.WriteAllTextAsync(otherProviderPath,
                "<gameList><game><path>./Game.nes</path><name>Other Provider</name></game></gameList>");

            var result = await CreateService().ScanAsync(
                romFolder, "fc", "", temp.Path, "TestProvider", "Unrecognized");

            Assert.True(result.ImportedExistingGamelist);
            Assert.False(result.MissingProviderGamelist);
            Assert.Equal(gamelistPath, result.GamelistPath);
            Assert.Equal(1, result.ImportedCount);
            Assert.Equal("Selected Provider", Assert.Single(result.Games).Name);
        }
        finally
        {
            foreach (var file in createdFiles)
                if (File.Exists(file)) File.Delete(file);
            foreach (var directory in createdFiles.Select(Path.GetDirectoryName).Distinct())
                if (directory is not null && Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any())
                    Directory.Delete(directory);
        }
    }

    [Fact]
    public async Task ScanAsync_ReportsMissingProviderGamelistWithoutCreatingOne()
    {
        using var temp = new TemporaryDirectory();
        var folder = Directory.CreateDirectory(Path.Combine(temp.Path, "fc")).FullName;
        WriteFile(folder, "Game.nes");
        var path = AppPaths.GetGamelistPath("fc", "DefinitelyMissingProvider");
        Assert.False(File.Exists(path));

        var result = await CreateService().ScanAsync(
            folder, "fc", "", temp.Path, "DefinitelyMissingProvider", "Unrecognized");

        Assert.True(result.MissingProviderGamelist);
        Assert.False(result.ImportedExistingGamelist);
        Assert.Equal(0, result.ImportedCount);
        Assert.Empty(result.GamelistPath);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task ScanAsync_PropagatesCancellationToRomScanner()
    {
        using var temp = new TemporaryDirectory();
        WriteFile(temp.Path, "Game.nes");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CreateService().ScanAsync(temp.Path, "fc", "", temp.Path,
                "TestProvider", "Unrecognized", cancellationToken: cancellation.Token));
    }

    [Fact]
    public async Task ScanAsync_RejectsMissingFolderAndProvider()
    {
        using var temp = new TemporaryDirectory();
        var service = CreateService();

        await Assert.ThrowsAsync<ArgumentException>(() => service.ScanAsync(
            " ", "fc", "", temp.Path, "TestProvider", "Unrecognized"));
        await Assert.ThrowsAsync<ArgumentException>(() => service.ScanAsync(
            temp.Path, "fc", "", temp.Path, "", "Unrecognized"));
    }

    [Fact]
    public void Constructor_RejectsNullDependencies()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new RomLibraryScanService(null!, new GamelistXmlStore()));
        Assert.Throws<ArgumentNullException>(() =>
            new RomLibraryScanService(new RomScanner(), null!));
    }

    private static RomLibraryScanService CreateService() =>
        new(new RomScanner(), new GamelistXmlStore());

    private static void WriteFile(string root, string relativePath)
    {
        var path = Path.Combine(root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, []);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "GMM.Tests", Guid.NewGuid().ToString("N"));

        public TemporaryDirectory() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            if (Directory.Exists(Path)) Directory.Delete(Path, recursive: true);
        }
    }
}
