using System.Xml;
using System.Xml.Linq;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class GamelistXmlStoreRegressionTests
{
    [Fact]
    public async Task ExportAndLoadAsync_RoundTripsXmlSpecialCharacters()
    {
        using var temp = new TemporaryDirectory();
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        var game = new GameMetadata
        {
            RomPath = Path.Combine(temp.Path, "Game.zip"),
            FileName = "Game.zip",
            Name = "Game & <B> \"quoted\"",
            Description = "A <description> & B"
        };

        var store = new GamelistXmlStore();
        await store.ExportAsync(xmlPath, [game], romRootPath: temp.Path);
        var loaded = Assert.Single(await store.LoadAsync(xmlPath, romRootPath: temp.Path));

        Assert.Equal(game.Name, loaded.Name);
        Assert.Equal(game.Description, loaded.Description);
        var xml = await File.ReadAllTextAsync(xmlPath);
        Assert.Contains("&amp;", xml);
        Assert.Contains("&lt;", xml);
    }

    [Fact]
    public async Task LoadAsync_ResolvesLegacyMediaPathsRelativeToProviderWorkspace()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        var romPath = Path.Combine(romRoot, "arcade", "cps1", "GameB.zip");
        var providerDirectory = Path.Combine(temp.Path, "GameData", "arcade", "ScreenScraper");
        var mediaPath = Path.Combine(providerDirectory, "covers", "cps1", "GameB.png");
        var xmlPath = Path.Combine(providerDirectory, "gamelist.xml");
        Directory.CreateDirectory(Path.GetDirectoryName(romPath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(mediaPath)!);
        await File.WriteAllTextAsync(xmlPath, """
            <gameList>
              <game>
                <path>./arcade/cps1/GameB.zip</path>
                <name>Legacy Arcade Game</name>
                <image>./covers/cps1/GameB.png</image>
                <manual>./manuals/cps1/GameB.pdf</manual>
              </game>
            </gameList>
            """);

        var game = Assert.Single(await new GamelistXmlStore().LoadAsync(
            xmlPath, romRootPath: romRoot));

        Assert.Equal(Path.GetFullPath(romPath), game.RomPath);
        Assert.Equal("arcade", game.PlatformId);
        Assert.Equal(Path.GetFullPath(mediaPath), game.Media["image"]);
        Assert.Equal(
            Path.GetFullPath(Path.Combine(providerDirectory, "manuals", "cps1", "GameB.pdf")),
            game.Media["manual"]);
    }

    [Fact]
    public async Task LoadAsync_RejectsUnexpectedRootElement()
    {
        using var temp = new TemporaryDirectory();
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        await File.WriteAllTextAsync(xmlPath, "<notAGameList />");

        await Assert.ThrowsAsync<InvalidDataException>(
            () => new GamelistXmlStore().LoadAsync(xmlPath));
    }

    [Fact]
    public async Task LoadAsync_RejectsDtdDeclarations()
    {
        using var temp = new TemporaryDirectory();
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        await File.WriteAllTextAsync(xmlPath, """
            <!DOCTYPE gameList [<!ENTITY external SYSTEM "file:///should-not-be-read">]>
            <gameList><game><name>&external;</name></game></gameList>
            """);

        await Assert.ThrowsAsync<XmlException>(
            () => new GamelistXmlStore().LoadAsync(xmlPath));
    }

    [Fact]
    public async Task ImportAsync_RejectsDtdDeclarations()
    {
        using var temp = new TemporaryDirectory();
        var xmlPath = await WriteDtdGamelistAsync(temp);

        await Assert.ThrowsAsync<XmlException>(() =>
            new GamelistXmlStore().ImportAsync(xmlPath, new List<GameMetadata>()));
    }

    [Fact]
    public async Task UpdateLocalizationAsync_RejectsDtdDeclarations()
    {
        using var temp = new TemporaryDirectory();
        var xmlPath = await WriteDtdGamelistAsync(temp);

        await Assert.ThrowsAsync<XmlException>(() =>
            new GamelistXmlStore().UpdateLocalizationAsync(xmlPath, Array.Empty<GameMetadata>()));
    }

    [Fact]
    public async Task AdaptDescriptionsForEsDeAsync_RejectsDtdDeclarations()
    {
        using var temp = new TemporaryDirectory();
        var xmlPath = await WriteDtdGamelistAsync(temp);

        await Assert.ThrowsAsync<XmlException>(() =>
            new GamelistXmlStore().AdaptDescriptionsForEsDeAsync(xmlPath));
    }

    [Fact]
    public async Task RestoreDescriptionsForEsDeAsync_RejectsDtdDeclarations()
    {
        using var temp = new TemporaryDirectory();
        var xmlPath = await WriteDtdGamelistAsync(temp);

        await Assert.ThrowsAsync<XmlException>(() =>
            new GamelistXmlStore().RestoreDescriptionsForEsDeAsync(xmlPath));
    }


    [Fact]
    public async Task ImportAsync_KeepsProviderMetadataAndMediaInSeparateWorkspaces()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        var romPath = Path.Combine(romRoot, "arcade", "cps1", "GameB.zip");
        var screenScraperDirectory = Path.Combine(temp.Path, "GameData", "arcade", "ScreenScraper");
        var launchBoxDirectory = Path.Combine(temp.Path, "GameData", "arcade", "LaunchBox");
        Directory.CreateDirectory(Path.GetDirectoryName(romPath)!);
        Directory.CreateDirectory(Path.Combine(screenScraperDirectory, "covers", "cps1"));
        Directory.CreateDirectory(Path.Combine(launchBoxDirectory, "covers", "cps1"));

        var screenScraperXml = Path.Combine(screenScraperDirectory, "gamelist.xml");
        var launchBoxXml = Path.Combine(launchBoxDirectory, "gamelist.xml");
        await File.WriteAllTextAsync(screenScraperXml, """
            <gameList>
              <game>
                <path>./arcade/cps1/GameB.zip</path>
                <name>ScreenScraper title</name>
                <desc>ScreenScraper description</desc>
                <image>./covers/cps1/GameB.png</image>
              </game>
            </gameList>
            """);
        await File.WriteAllTextAsync(launchBoxXml, """
            <gameList>
              <game>
                <path>./arcade/cps1/GameB.zip</path>
                <name>LaunchBox title</name>
                <desc>LaunchBox description</desc>
                <image>./covers/cps1/GameB.jpg</image>
              </game>
            </gameList>
            """);

        var screenScraperGame = new GameMetadata
        {
            RomPath = romPath,
            FileName = "GameB.zip",
            Name = "Original ScreenScraper"
        };
        var launchBoxGame = new GameMetadata
        {
            RomPath = romPath,
            FileName = "GameB.zip",
            Name = "Original LaunchBox"
        };
        var store = new GamelistXmlStore();

        var screenScraperImported = await store.ImportAsync(
            screenScraperXml, [screenScraperGame], romRootPath: romRoot);
        var launchBoxImported = await store.ImportAsync(
            launchBoxXml, [launchBoxGame], romRootPath: romRoot);

        Assert.Equal(1, screenScraperImported);
        Assert.Equal(1, launchBoxImported);
        Assert.Equal("ScreenScraper title", screenScraperGame.Name);
        Assert.Equal("ScreenScraper description", screenScraperGame.Description);
        Assert.Equal("LaunchBox title", launchBoxGame.Name);
        Assert.Equal("LaunchBox description", launchBoxGame.Description);
        Assert.Equal(
            Path.GetFullPath(Path.Combine(screenScraperDirectory, "covers", "cps1", "GameB.png")),
            screenScraperGame.Media["image"]);
        Assert.Equal(
            Path.GetFullPath(Path.Combine(launchBoxDirectory, "covers", "cps1", "GameB.jpg")),
            launchBoxGame.Media["image"]);
        Assert.NotSame(screenScraperGame, launchBoxGame);
    }

    [Fact]
    public async Task ImportAsync_PrefersExactFullRomPath()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        var romPath = Path.Combine(romRoot, "cps1", "GameB.zip");
        var xmlPath = Path.Combine(romRoot, "gamelist.xml");
        Directory.CreateDirectory(Path.GetDirectoryName(romPath)!);
        await File.WriteAllTextAsync(xmlPath, """
            <gameList>
              <game><path>./cps1/GameB.zip</path><name>Imported Game B</name><desc>Imported description</desc></game>
            </gameList>
            """);
        var game = new GameMetadata
        {
            RomPath = romPath,
            FileName = "GameB.zip",
            Name = "Original Game B"
        };

        var imported = await new GamelistXmlStore().ImportAsync(xmlPath, [game]);

        Assert.Equal(1, imported);
        Assert.Equal("Imported Game B", game.Name);
        Assert.Equal("Imported description", game.Description);
    }

    [Fact]
    public async Task ImportAsync_DoesNotGuessWhenDuplicateFilenamePathsDoNotMatch()
    {
        using var temp = new TemporaryDirectory();
        var metadataDirectory = Path.Combine(temp.Path, "metadata");
        Directory.CreateDirectory(metadataDirectory);
        var xmlPath = Path.Combine(metadataDirectory, "gamelist.xml");
        await File.WriteAllTextAsync(xmlPath, """
            <gameList>
              <game><path>./unknown/GameB.zip</path><name>Wrong Match</name></game>
            </gameList>
            """);
        var cps1 = new GameMetadata
        {
            RomPath = Path.Combine(temp.Path, "roms", "cps1", "GameB.zip"),
            FileName = "GameB.zip",
            Name = "CPS-1 Game"
        };
        var cps2 = new GameMetadata
        {
            RomPath = Path.Combine(temp.Path, "roms", "cps2", "GameB.zip"),
            FileName = "GameB.zip",
            Name = "CPS-2 Game"
        };

        var imported = await new GamelistXmlStore().ImportAsync(xmlPath, [cps1, cps2]);

        Assert.Equal(0, imported);
        Assert.Equal("CPS-1 Game", cps1.Name);
        Assert.Equal("CPS-2 Game", cps2.Name);
    }

    [Fact]
    public async Task ImportAsync_UsesFilenameFallbackWhenItIsUnambiguous()
    {
        using var temp = new TemporaryDirectory();
        var metadataDirectory = Path.Combine(temp.Path, "metadata");
        Directory.CreateDirectory(metadataDirectory);
        var xmlPath = Path.Combine(metadataDirectory, "gamelist.xml");
        await File.WriteAllTextAsync(xmlPath, """
            <gameList>
              <game><path>./previous-folder/GameB.zip</path><name>Imported Game B</name></game>
            </gameList>
            """);
        var game = new GameMetadata
        {
            RomPath = Path.Combine(temp.Path, "roms", "cps1", "GameB.zip"),
            FileName = "GameB.zip",
            Name = "Original Game B"
        };

        var imported = await new GamelistXmlStore().ImportAsync(xmlPath, [game]);

        Assert.Equal(1, imported);
        Assert.Equal("Imported Game B", game.Name);
    }

    [Fact]
    public async Task AdaptAndRestoreDescriptionsForEsDeAsync_AreIdempotentAndPreserveVisibleText()
    {
        using var temp = new TemporaryDirectory();
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        const string original = "中文ABC测试。";
        await File.WriteAllTextAsync(xmlPath,
            new XDocument(new XElement("gameList",
                new XElement("game", new XElement("desc", original)))).ToString());

        var store = new GamelistXmlStore();
        var firstAdapt = await store.AdaptDescriptionsForEsDeAsync(xmlPath);
        var adapted = XDocument.Load(xmlPath).Root!.Element("game")!.Element("desc")!.Value;
        var secondAdapt = await store.AdaptDescriptionsForEsDeAsync(xmlPath);

        Assert.Equal(1, firstAdapt.Descriptions);
        Assert.Equal(1, firstAdapt.Changed);
        Assert.Contains('\u200B', adapted);
        Assert.Contains('\u2060', adapted);
        Assert.Equal(0, secondAdapt.Changed);

        var restored = await store.RestoreDescriptionsForEsDeAsync(xmlPath);
        var restoredText = XDocument.Load(xmlPath).Root!.Element("game")!.Element("desc")!.Value;

        Assert.Equal(1, restored.Descriptions);
        Assert.Equal(1, restored.Changed);
        Assert.Equal(original, restoredText);
    }

    [Fact]
    public async Task RestoreDescriptionsForEsDeAsync_RemovesLegacyZeroWidthJoiners()
    {
        using var temp = new TemporaryDirectory();
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        const string original = "中文测试";
        var decorated = "中\u200D文\u200B测\u2060试";
        await File.WriteAllTextAsync(xmlPath,
            new XDocument(new XElement("gameList",
                new XElement("game", new XElement("desc", decorated)))).ToString());

        var result = await new GamelistXmlStore().RestoreDescriptionsForEsDeAsync(xmlPath);
        var restored = XDocument.Load(xmlPath).Root!.Element("game")!.Element("desc")!.Value;

        Assert.Equal(1, result.Changed);
        Assert.Equal(original, restored);
    }

    [Fact]
    public async Task ImportAsync_UsesRomRootForNestedProviderGamelistsWithDuplicateFileNames()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        var cps1Path = Path.Combine(romRoot, "arcade", "cps1", "GameB.zip");
        var cps2Path = Path.Combine(romRoot, "arcade", "cps2", "GameB.zip");
        var xmlPath = Path.Combine(temp.Path, "GameData", "arcade", "ScreenScraper", "gamelist.xml");
        Directory.CreateDirectory(Path.GetDirectoryName(cps1Path)!);
        Directory.CreateDirectory(Path.GetDirectoryName(cps2Path)!);
        Directory.CreateDirectory(Path.GetDirectoryName(xmlPath)!);
        await File.WriteAllTextAsync(xmlPath, """
            <gameList>
              <game><path>./arcade/cps1/GameB.zip</path><name>街机游戏甲</name></game>
              <game><path>./arcade/cps2/GameB.zip</path><name>街机游戏乙</name></game>
            </gameList>
            """);

        var cps1 = new GameMetadata { RomPath = cps1Path, FileName = "GameB.zip", Name = "GameB" };
        var cps2 = new GameMetadata { RomPath = cps2Path, FileName = "GameB.zip", Name = "GameB" };
        var games = new List<GameMetadata> { cps1, cps2 };

        var imported = await new GamelistXmlStore().ImportAsync(xmlPath, games, romRootPath: romRoot);

        Assert.Equal(2, imported);
        Assert.Equal("街机游戏甲", cps1.Name);
        Assert.Equal("街机游戏乙", cps2.Name);
        Assert.True(cps1.HasLocalizedName);
        Assert.True(cps2.HasLocalizedName);
    }

    [Fact]
    public async Task UpdateLocalizationAsync_UsesRomRootForNestedProviderGamelistsWithDuplicateFileNames()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "roms");
        var cps1Path = Path.Combine(romRoot, "arcade", "cps1", "GameB.zip");
        var cps2Path = Path.Combine(romRoot, "arcade", "cps2", "GameB.zip");
        var xmlPath = Path.Combine(temp.Path, "GameData", "arcade", "ScreenScraper", "gamelist.xml");
        Directory.CreateDirectory(Path.GetDirectoryName(cps1Path)!);
        Directory.CreateDirectory(Path.GetDirectoryName(cps2Path)!);
        Directory.CreateDirectory(Path.GetDirectoryName(xmlPath)!);
        await File.WriteAllTextAsync(xmlPath, """
            <gameList>
              <game><path>./arcade/cps1/GameB.zip</path><name>Old A</name></game>
              <game><path>./arcade/cps2/GameB.zip</path><name>Old B</name></game>
            </gameList>
            """);

        var games = new[]
        {
            new GameMetadata { RomPath = cps1Path, FileName = "GameB.zip", Name = "中文游戏甲" },
            new GameMetadata { RomPath = cps2Path, FileName = "GameB.zip", Name = "中文游戏乙" }
        };

        var updated = await new GamelistXmlStore().UpdateLocalizationAsync(
            xmlPath, games, romRootPath: romRoot);

        var document = XDocument.Load(xmlPath);
        Assert.Equal(2, updated);
        Assert.Equal(new[] { "中文游戏甲", "中文游戏乙" },
            document.Root!.Elements("game").Select(game => game.Element("name")!.Value));
    }

    [Fact]
    public async Task ImportAndUpdateLocalizationAsync_MatchesRootAndCps1CopiesWithSameFileNamesAcrossFullList()
    {
        using var temp = new TemporaryDirectory();
        var romRoot = Path.Combine(temp.Path, "Arcade");
        var xmlPath = Path.Combine(temp.Path, "GameData", "Arcade", "ScreenScraper", "gamelist.xml");
        Directory.CreateDirectory(romRoot);
        Directory.CreateDirectory(Path.GetDirectoryName(xmlPath)!);

        var games = new List<GameMetadata>();
        var xmlGames = new List<XElement>();

        for (var i = 0; i < 116; i++)
        {
            var fileName = $"unique-{i:D3}.zip";
            var romPath = Path.Combine(romRoot, fileName);
            games.Add(new GameMetadata { RomPath = romPath, FileName = fileName, Name = $"Original {i:D3}" });
            xmlGames.Add(new XElement("game",
                new XElement("path", "./" + fileName),
                new XElement("name", $"Provider {i:D3}"),
                new XElement("desc", $"Description {i:D3}")));
        }

        for (var i = 0; i < 6; i++)
        {
            var fileName = $"duplicate-{i:D2}.zip";
            var rootGame = new GameMetadata
            {
                RomPath = Path.Combine(romRoot, fileName),
                FileName = fileName,
                Name = $"Original root {i:D2}"
            };
            var nestedGame = new GameMetadata
            {
                RomPath = Path.Combine(romRoot, "cps1", fileName),
                FileName = fileName,
                Name = $"Original cps1 {i:D2}"
            };
            games.Add(rootGame);
            games.Add(nestedGame);
            xmlGames.Add(new XElement("game",
                new XElement("path", "./" + fileName),
                new XElement("name", $"Provider root {i:D2}"),
                new XElement("desc", $"Root description {i:D2}")));
            xmlGames.Add(new XElement("game",
                new XElement("path", "./cps1/" + fileName),
                new XElement("name", $"Provider cps1 {i:D2}"),
                new XElement("desc", $"CPS1 description {i:D2}")));
        }

        await File.WriteAllTextAsync(xmlPath, new XDocument(new XElement("gameList", xmlGames)).ToString());
        var store = new GamelistXmlStore();
        var unmatchedDuringImport = new List<string>();

        var imported = await store.ImportAsync(xmlPath, games,
            romRootPath: romRoot, unmatchedRomPaths: unmatchedDuringImport);

        Assert.Equal(128, imported);
        Assert.Empty(unmatchedDuringImport);
        for (var i = 0; i < 6; i++)
        {
            Assert.Equal($"Provider root {i:D2}", games[116 + i * 2].Name);
            Assert.Equal($"Provider cps1 {i:D2}", games[117 + i * 2].Name);
        }

        for (var i = 0; i < games.Count; i++)
        {
            games[i].Name = $"简体中文名称 {i:D3}";
            games[i].Description = $"简体中文简介 {i:D3}";
        }

        var unmatchedDuringSave = new List<string>();
        var updated = await store.UpdateLocalizationAsync(xmlPath, games,
            romRootPath: romRoot, unmatchedRomPaths: unmatchedDuringSave);

        Assert.Equal(128, updated);
        Assert.Empty(unmatchedDuringSave);

        var reloaded = await store.LoadAsync(xmlPath, romRootPath: romRoot);
        Assert.Equal(128, reloaded.Count);
        for (var i = 0; i < 6; i++)
        {
            Assert.Equal($"简体中文名称 {116 + i * 2:D3}", reloaded[116 + i * 2].Name);
            Assert.Equal($"简体中文名称 {117 + i * 2:D3}", reloaded[117 + i * 2].Name);
        }
    }

    private static async Task<string> WriteDtdGamelistAsync(TemporaryDirectory temp)
    {
        var xmlPath = Path.Combine(temp.Path, "gamelist.xml");
        await File.WriteAllTextAsync(xmlPath, """
            <!DOCTYPE gameList [<!ENTITY external SYSTEM "file:///should-not-be-read">]>
            <gameList><game><name>&external;</name><desc>&external;</desc></game></gameList>
            """);
        return xmlPath;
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
