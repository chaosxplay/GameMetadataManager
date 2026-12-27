using System.Xml.Linq;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class GamelistXmlStoreMutationBackupTests
{
    [Fact]
    public async Task UpdateLocalizationAsync_BacksUpOriginalXmlBeforeUpdating()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        var romPath = Path.Combine(romRoot, "cps1", "Game.zip");
        var xmlPath = Path.Combine(temp.Path, "GameData", "arcade", "ScreenScraper", "gamelist.xml");
        Directory.CreateDirectory(Path.GetDirectoryName(xmlPath)!);
        const string originalXml = """
            <gameList>
              <game><path>./cps1/Game.zip</path><name>Old name</name><desc>Old description</desc></game>
            </gameList>
            """;
        await File.WriteAllTextAsync(xmlPath, originalXml);

        var game = new GameMetadata
        {
            RomPath = romPath,
            FileName = "Game.zip",
            Name = "新游戏名称",
            Description = "新游戏简介"
        };

        var updated = await new GamelistXmlStore().UpdateLocalizationAsync(
            xmlPath, [game], romRootPath: romRoot);

        Assert.Equal(1, updated);
        var document = XDocument.Load(xmlPath);
        Assert.Equal("新游戏名称", document.Root!.Element("game")!.Element("name")!.Value);
        Assert.Equal("新游戏简介", document.Root!.Element("game")!.Element("desc")!.Value);

        var backupPath = Assert.Single(Directory.GetFiles(
            Path.GetDirectoryName(xmlPath)!, "gamelist-*backup.xml"));
        Assert.Equal(originalXml, await File.ReadAllTextAsync(backupPath));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(xmlPath)!, "*.tmp"));
    }

    [Fact]
    public async Task UpdateLocalizationAsync_DoesNotChangeOrBackupXmlWhenNoRomMatches()
    {
        using var temp = new TemporaryDirectory();
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        const string originalXml = """
            <gameList>
              <game><path>./unknown/Other.zip</path><name>Keep this name</name></game>
            </gameList>
            """;
        await File.WriteAllTextAsync(xmlPath, originalXml);

        var game = new GameMetadata
        {
            RomPath = Path.Combine(temp.Path, "roms", "Game.zip"),
            FileName = "Game.zip",
            Name = "不应写入"
        };

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            new GamelistXmlStore().UpdateLocalizationAsync(xmlPath, [game]));

        Assert.Equal(originalXml, await File.ReadAllTextAsync(xmlPath));
        Assert.Empty(Directory.GetFiles(temp.Path, "gamelist-*backup.xml"));
        Assert.Empty(Directory.GetFiles(temp.Path, "*.tmp"));
    }

    [Fact]
    public async Task UpdateDescriptionAsync_ChangesOnlyTheMatchingDescriptionAndBacksUpOriginalXml()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        var romPath = Path.Combine(romRoot, "arcade", "cps1", "vertical", "Game.zip");
        var xmlPath = Path.Combine(temp.Path, "GameData", "arcade", "gamelist.xml");
        Directory.CreateDirectory(Path.GetDirectoryName(xmlPath)!);
        const string originalXml = """
            <gameList>
              <game><path>./arcade/cps1/vertical/Game.zip</path><name>Main name</name><desc>Old main description</desc><developer>Main developer</developer></game>
            </gameList>
            """;
        await File.WriteAllTextAsync(xmlPath, originalXml);
        var game = new GameMetadata
        {
            RomPath = romPath, FileName = "Game.zip", Name = "Provider name",
            Description = "New main description", Developer = "Provider developer"
        };

        var updated = await new GamelistXmlStore().UpdateDescriptionAsync(xmlPath, game, romRoot);

        Assert.True(updated);
        var element = XDocument.Load(xmlPath).Root!.Element("game")!;
        Assert.Equal("Main name", element.Element("name")!.Value);
        Assert.Equal("New main description", element.Element("desc")!.Value);
        Assert.Equal("Main developer", element.Element("developer")!.Value);
        var backupPath = Assert.Single(Directory.GetFiles(Path.GetDirectoryName(xmlPath)!, "gamelist-*backup.xml"));
        Assert.Equal(originalXml, await File.ReadAllTextAsync(backupPath));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(xmlPath)!, "*.tmp"));
    }

    [Fact]
    public async Task UpdateDescriptionAsync_DoesNotUseFilenameFallbackForDifferentRomSubdirectories()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        var romPath = Path.Combine(romRoot, "cps2", "Game.zip");
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        const string originalXml = "<gameList><game><path>./cps1/Game.zip</path><desc>Keep this description</desc></game></gameList>";
        await File.WriteAllTextAsync(xmlPath, originalXml);
        var game = new GameMetadata { RomPath = romPath, FileName = "Game.zip", Description = "Must not be written" };

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            new GamelistXmlStore().UpdateDescriptionAsync(xmlPath, game, romRoot));

        Assert.Equal(originalXml, await File.ReadAllTextAsync(xmlPath));
        Assert.Empty(Directory.GetFiles(temp.Path, "gamelist-*backup.xml"));
        Assert.Empty(Directory.GetFiles(temp.Path, "*.tmp"));
    }

    [Fact]
    public async Task UpdateDescriptionAsync_RejectsDuplicateRomPathEntries()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        var romPath = Path.Combine(romRoot, "cps1", "Game.zip");
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        const string originalXml = "<gameList><game><path>./cps1/Game.zip</path><desc>First</desc></game><game><path>./cps1/Game.zip</path><desc>Second</desc></game></gameList>";
        await File.WriteAllTextAsync(xmlPath, originalXml);
        var game = new GameMetadata { RomPath = romPath, FileName = "Game.zip", Description = "New description" };

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            new GamelistXmlStore().UpdateDescriptionAsync(xmlPath, game, romRoot));

        Assert.Equal(originalXml, await File.ReadAllTextAsync(xmlPath));
        Assert.Empty(Directory.GetFiles(temp.Path, "gamelist-*backup.xml"));
    }

    [Fact]
    public async Task UpdateDescriptionAsync_ReturnsFalseWithoutBackupWhenDescriptionIsAlreadyCurrent()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        var romPath = Path.Combine(romRoot, "Game.zip");
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        const string originalXml = "<gameList><game><path>./Game.zip</path><desc>Current description</desc></game></gameList>";
        await File.WriteAllTextAsync(xmlPath, originalXml);
        var game = new GameMetadata { RomPath = romPath, FileName = "Game.zip", Description = "Current description" };

        var updated = await new GamelistXmlStore().UpdateDescriptionAsync(xmlPath, game, romRoot);

        Assert.False(updated);
        Assert.Equal(originalXml, await File.ReadAllTextAsync(xmlPath));
        Assert.Empty(Directory.GetFiles(temp.Path, "gamelist-*backup.xml"));
    }

    [Fact]
    public async Task AdaptDescriptionsForEsDeAsync_BacksUpOriginalXmlBeforeChangingDescriptions()
    {
        using var temp = new TemporaryDirectory();
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        const string originalXml = "<gameList><game><desc>中文ABC测试。</desc></game></gameList>";
        await File.WriteAllTextAsync(xmlPath, originalXml);

        var result = await new GamelistXmlStore().AdaptDescriptionsForEsDeAsync(xmlPath);

        Assert.Equal(1, result.Changed);
        var adapted = XDocument.Load(xmlPath).Root!.Element("game")!.Element("desc")!.Value;
        Assert.Contains('\u200B', adapted);
        Assert.Contains('\u2060', adapted);

        var backupPath = Assert.Single(Directory.GetFiles(temp.Path, "gamelist-*backup.xml"));
        Assert.Equal(originalXml, await File.ReadAllTextAsync(backupPath));
        Assert.Empty(Directory.GetFiles(temp.Path, "*.tmp"));
    }

    [Fact]
    public async Task RestoreDescriptionsForEsDeAsync_BacksUpDecoratedXmlBeforeRestoringDescriptions()
    {
        using var temp = new TemporaryDirectory();
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        const string originalXml = "<gameList><game><desc>中\u200B\u2060文ABC</desc></game></gameList>";
        await File.WriteAllTextAsync(xmlPath, originalXml);

        var result = await new GamelistXmlStore().RestoreDescriptionsForEsDeAsync(xmlPath);

        Assert.Equal(1, result.Changed);
        Assert.Equal("中文ABC", XDocument.Load(xmlPath).Root!.Element("game")!.Element("desc")!.Value);

        var backupPath = Assert.Single(Directory.GetFiles(temp.Path, "gamelist-*backup.xml"));
        Assert.Equal(originalXml, await File.ReadAllTextAsync(backupPath));
        Assert.Empty(Directory.GetFiles(temp.Path, "*.tmp"));
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "GMM.Tests", Guid.NewGuid().ToString("N"));

        public TemporaryDirectory() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
    }
}
