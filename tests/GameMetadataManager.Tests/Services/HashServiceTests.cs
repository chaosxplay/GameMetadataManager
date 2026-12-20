using System.IO.Compression;
using System.Security.Cryptography;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class HashServiceTests
{
    [Fact]
    public async Task ComputeAllAsync_ReturnsKnownHashesForPlainRom()
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, "game.nes");
        await File.WriteAllBytesAsync(path, "abc"u8.ToArray());

        var hashes = await HashService.ComputeAllAsync(path);

        Assert.Equal(3, hashes.SizeBytes);
        Assert.Equal("352441C2", hashes.Crc32);
        Assert.Equal("900150983CD24FB0D6963F7D28E17F72", hashes.Md5);
        Assert.Equal("A9993E364706816ABA3E25717850C26C9CD0D89D", hashes.Sha1);
    }

    [Fact]
    public async Task ComputeAllAsync_HashesSingleRomPayloadInsideZip()
    {
        using var temp = new TemporaryDirectory();
        var zipPath = Path.Combine(temp.Path, "game.zip");
        CreateZip(zipPath, ("nested/Game.nes", "abc"u8.ToArray()));

        var hashes = await HashService.ComputeAllAsync(zipPath);

        Assert.Equal(3, hashes.SizeBytes);
        Assert.Equal("352441C2", hashes.Crc32);
        Assert.Equal("900150983CD24FB0D6963F7D28E17F72", hashes.Md5);
        Assert.Equal("A9993E364706816ABA3E25717850C26C9CD0D89D", hashes.Sha1);
    }

    [Fact]
    public async Task ComputeAllAsync_HashesMultiRomArchiveAsContainer()
    {
        using var temp = new TemporaryDirectory();
        var zipPath = Path.Combine(temp.Path, "arcade-set.zip");
        CreateZip(zipPath,
            ("GameA.bin", [1, 2, 3]),
            ("GameB.bin", [4, 5, 6]));
        var containerBytes = await File.ReadAllBytesAsync(zipPath);
        var expectedMd5 = Convert.ToHexString(MD5.HashData(containerBytes));
        var expectedSha1 = Convert.ToHexString(SHA1.HashData(containerBytes));

        var hashes = await HashService.ComputeAllAsync(zipPath);

        Assert.Equal(containerBytes.LongLength, hashes.SizeBytes);
        Assert.Equal(expectedMd5, hashes.Md5);
        Assert.Equal(expectedSha1, hashes.Sha1);
    }

    [Fact]
    public async Task ComputeAllAsync_IgnoresMacMetadataAndNestedZipWhenSelectingSingleRomPayload()
    {
        using var temp = new TemporaryDirectory();
        var zipPath = Path.Combine(temp.Path, "game.zip");
        CreateZip(zipPath,
            ("__MACOSX/._Game.nes", [9, 9, 9]),
            ("nested/Game.nes", "abc"u8.ToArray()),
            ("nested/another.zip", [1, 2, 3]));

        var hashes = await HashService.ComputeAllAsync(zipPath);

        Assert.Equal(3, hashes.SizeBytes);
        Assert.Equal("352441C2", hashes.Crc32);
        Assert.Equal("900150983CD24FB0D6963F7D28E17F72", hashes.Md5);
        Assert.Equal("A9993E364706816ABA3E25717850C26C9CD0D89D", hashes.Sha1);
    }

    [Fact]
    public async Task ComputeAllAsync_HashesArchiveContainerWhenNoSupportedRomEntryExists()
    {
        using var temp = new TemporaryDirectory();
        var zipPath = Path.Combine(temp.Path, "data.zip");
        CreateZip(zipPath,
            ("readme.txt", "not a rom"u8.ToArray()),
            ("__MACOSX/._readme.txt", [1, 2, 3]));
        var containerBytes = await File.ReadAllBytesAsync(zipPath);

        var hashes = await HashService.ComputeAllAsync(zipPath);

        Assert.Equal(containerBytes.LongLength, hashes.SizeBytes);
        Assert.Equal(Convert.ToHexString(MD5.HashData(containerBytes)), hashes.Md5);
        Assert.Equal(Convert.ToHexString(SHA1.HashData(containerBytes)), hashes.Sha1);
    }

    [Fact]
    public async Task ComputeAllAsync_CanExplicitlyHashZipContainerWithSingleEntry()
    {
        using var temp = new TemporaryDirectory();
        var zipPath = Path.Combine(temp.Path, "game.zip");
        CreateZip(zipPath, ("Game.nes", "abc"u8.ToArray()));
        var containerBytes = await File.ReadAllBytesAsync(zipPath);

        var hashes = await HashService.ComputeAllAsync(zipPath, hashArchiveContainer: true);

        Assert.Equal(containerBytes.LongLength, hashes.SizeBytes);
        Assert.Equal(Convert.ToHexString(MD5.HashData(containerBytes)), hashes.Md5);
        Assert.Equal(Convert.ToHexString(SHA1.HashData(containerBytes)), hashes.Sha1);
    }

    [Fact]
    public async Task ComputeAllAsync_ObservesPreCancelledToken()
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, "game.nes");
        await File.WriteAllBytesAsync(path, new byte[1024]);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            HashService.ComputeAllAsync(path, cancellation.Token));
    }

    private static void CreateZip(
        string path, params (string EntryName, byte[] Data)[] entries)
    {
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var item in entries)
        {
            var entry = archive.CreateEntry(item.EntryName);
            using var stream = entry.Open();
            stream.Write(item.Data);
        }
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
