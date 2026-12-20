using System.Text;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class RomNameCnStoreTests
{
    [Fact]
    public void ApplyLocalTables_MapsConsoleRomUsingPlatformCsv()
    {
        using var temp = new TemporaryDirectory();
        File.WriteAllText(
            Path.Combine(temp.Path, "Nintendo - Nintendo Entertainment System.csv"),
            "Name EN,Name CN\nTest Game,测试游戏\n",
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        var game = new GameMetadata
        {
            PlatformId = "nes",
            FileName = "Test Game.zip",
            Name = "Test Game"
        };

        var result = new RomNameCnStore(temp.Path).ApplyLocalTables([game]);

        Assert.Equal(1, result.Applied);
        Assert.Equal("测试游戏", game.Name);
        Assert.True(game.HasLocalizedName);
        Assert.Equal(1, result.TablesLoaded);
        Assert.Empty(result.MissingPlatforms);
    }

    [Fact]
    public void ApplyLocalTables_MapsArcadeRomByMameShortName()
    {
        using var temp = new TemporaryDirectory();
        File.WriteAllText(
            Path.Combine(temp.Path, "arcade.csv"),
            "MAME Name,EN Name,CN Name\nsf2,Street Fighter II,街头霸王II\n",
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        var game = new GameMetadata
        {
            PlatformId = "arcade",
            FileName = "sf2.zip",
            Name = "Street Fighter II"
        };

        var result = new RomNameCnStore(temp.Path).ApplyLocalTables([game]);

        Assert.Equal(1, result.Applied);
        Assert.Equal("街头霸王II", game.Name);
        Assert.True(game.HasLocalizedName);
        Assert.Equal(1, result.TablesLoaded);
    }

    [Fact]
    public void ApplyLocalTables_MarksAnAlreadyMappedChineseNameAsLocalized()
    {
        using var temp = new TemporaryDirectory();
        File.WriteAllText(
            Path.Combine(temp.Path, "Nintendo - Nintendo Entertainment System.csv"),
            "Name EN,Name CN\nTest Game,测试游戏\n",
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        var game = new GameMetadata
        {
            PlatformId = "nes",
            FileName = "Test Game.zip",
            Name = "测试游戏"
        };

        var result = new RomNameCnStore(temp.Path).ApplyLocalTables([game]);

        Assert.Equal(0, result.Applied);
        Assert.True(game.HasLocalizedName);
        Assert.Equal("测试游戏", game.Name);
    }

    [Fact]
    public void GetCsvFileNames_UsesAliasesAndOnlyArcadeTableForArcade()
    {
        Assert.Equal(RomNameCnStore.GetCsvFileNames("nes"), RomNameCnStore.GetCsvFileNames("famicom"));
        Assert.Equal(new[] { "arcade.csv" }, RomNameCnStore.GetCsvFileNames("arcade"));
        Assert.Empty(RomNameCnStore.GetCsvFileNames("unknown-platform"));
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
