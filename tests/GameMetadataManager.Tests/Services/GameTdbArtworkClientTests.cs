using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using System.Text;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class GameTdbArtworkClientTests
{
    [Fact]
    public async Task GetGameTdbCoverUrlAsync_UsesNdsGameCodeAndFirstAvailableRegion()
    {
        using var rom = new TemporaryRomFile(".nds", CreateNdsRom("ABCE"));
        const string expectedUrl = "https://art.gametdb.com/ds/cover/EN/ABCE.png";
        using var handler = new RecordingHandler((request, _) =>
            Task.FromResult(new HttpResponseMessage(
                request.RequestUri!.AbsoluteUri == expectedUrl
                    ? HttpStatusCode.OK
                    : HttpStatusCode.NotFound)));
        using var http = new HttpClient(handler);
        var diagnostics = new List<string>();

        var result = await ArtworkSourceClient.GetGameTdbCoverUrlAsync(
            NewGame("nds", rom.Path), http, diagnostic: diagnostics.Add);

        Assert.Equal(expectedUrl, result);
        Assert.Contains(diagnostics, message => message.Contains("ABCE", StringComparison.Ordinal));
        Assert.Equal(HttpMethod.Head, Assert.Single(handler.Requests).Method);
    }

    [Fact]
    public async Task GetGameTdbCoverUrlAsync_ReadsNdsGameCodeFromZipWithoutExtractingRom()
    {
        using var rom = new TemporaryRomFile(".zip", CreateNdsZip("NTRJ"));
        const string expectedUrl = "https://art.gametdb.com/ds/cover/EN/NTRJ.png";
        using var handler = new RecordingHandler((request, _) =>
            Task.FromResult(new HttpResponseMessage(
                request.RequestUri!.AbsoluteUri == expectedUrl
                    ? HttpStatusCode.OK
                    : HttpStatusCode.NotFound)));
        using var http = new HttpClient(handler);

        var result = await ArtworkSourceClient.GetGameTdbCoverUrlAsync(
            NewGame("nds", rom.Path), http);

        Assert.Equal(expectedUrl, result);
        Assert.DoesNotContain(Directory.GetFiles(rom.DirectoryPath),
            path => path.EndsWith(".nds", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task GetGameTdbCoverUrlAsync_UsesThreeDsHighQualityCoverBeforeStandardCover()
    {
        using var rom = new TemporaryRomFile(".3ds", CreateThreeDsRom("CTR-P-ABCD"));
        const string expectedUrl = "https://art.gametdb.com/3ds/coverHQ/EN/ABCD.png";
        using var handler = new RecordingHandler((request, _) =>
            Task.FromResult(new HttpResponseMessage(
                request.RequestUri!.AbsoluteUri == expectedUrl
                    ? HttpStatusCode.OK
                    : HttpStatusCode.NotFound)));
        using var http = new HttpClient(handler);

        var result = await ArtworkSourceClient.GetGameTdbCoverUrlAsync(
            NewGame("3ds", rom.Path), http);

        Assert.Equal(expectedUrl, result);
        Assert.Equal(expectedUrl, Assert.Single(handler.Requests).Url);
    }

    [Fact]
    public async Task GetGameTdbCoverUrlAsync_UsesWiiDiscIdForWbfs()
    {
        using var rom = new TemporaryRomFile(".wbfs", CreateWiiDisc("RABC01", wbfs: true));
        const string expectedUrl = "https://art.gametdb.com/wii/cover/EN/RABC01.png";
        using var handler = new RecordingHandler((request, _) =>
            Task.FromResult(new HttpResponseMessage(
                request.RequestUri!.AbsoluteUri == expectedUrl
                    ? HttpStatusCode.OK
                    : HttpStatusCode.NotFound)));
        using var http = new HttpClient(handler);

        var result = await ArtworkSourceClient.GetGameTdbCoverUrlAsync(
            NewGame("wii", rom.Path), http);

        Assert.Equal(expectedUrl, result);
    }

    [Fact]
    public async Task GetGameTdbCoverUrlAsync_UsesGameCubeDiscIdForIso()
    {
        using var rom = new TemporaryRomFile(".iso", CreateGameCubeDisc("GABC01"));
        const string expectedUrl = "https://art.gametdb.com/wii/cover/EN/GABC01.png";
        using var handler = new RecordingHandler((request, _) =>
            Task.FromResult(new HttpResponseMessage(
                request.RequestUri!.AbsoluteUri == expectedUrl
                    ? HttpStatusCode.OK
                    : HttpStatusCode.NotFound)));
        using var http = new HttpClient(handler);

        var result = await ArtworkSourceClient.GetGameTdbCoverUrlAsync(
            NewGame("gamecube", rom.Path), http);

        Assert.Equal(expectedUrl, result);
    }

    [Fact]
    public async Task GetGameTdbCoverUrlAsync_RejectsReservedCtApProductCodeBeforeNetworkRequest()
    {
        using var rom = new TemporaryRomFile(
            ".cia", CreateThreeDsCia(["CTAP"], bootIndex: 0));
        using var handler = new RecordingHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        using var http = new HttpClient(handler);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            ArtworkSourceClient.GetGameTdbCoverUrlAsync(NewGame("3ds", rom.Path), http));

        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task GetGameTdbCoverUrlAsync_RejectsGbaFileForThreeDsPlatformBeforeNetworkRequest()
    {
        using var handler = new RecordingHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        using var http = new HttpClient(handler);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            ArtworkSourceClient.GetGameTdbCoverUrlAsync(NewGame("3ds", "mismatched.gba"), http));

        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData(0u, 0x4000)]
    [InlineData(0x21u, 0x4200)]
    public async Task GetGameTdbCoverUrlAsync_UsesNcsdPartitionOffsetForCci(
        uint partitionOffsetUnits, int expectedPartitionOffset)
    {
        using var rom = new TemporaryRomFile(
            ".cci", CreateNcsdThreeDsRom(partitionOffsetUnits, expectedPartitionOffset, "ABCD"));
        const string expectedUrl = "https://art.gametdb.com/3ds/coverHQ/EN/ABCD.png";
        using var handler = new RecordingHandler((request, _) =>
            Task.FromResult(new HttpResponseMessage(
                request.RequestUri!.AbsoluteUri == expectedUrl
                    ? HttpStatusCode.OK
                    : HttpStatusCode.NotFound)));
        using var http = new HttpClient(handler);

        var result = await ArtworkSourceClient.GetGameTdbCoverUrlAsync(
            NewGame("3ds", rom.Path), http);

        Assert.Equal(expectedUrl, result);
        Assert.Equal(expectedUrl, Assert.Single(handler.Requests).Url);
    }

    [Fact]
    public async Task GetGameTdbCoverUrlAsync_UsesCiaBootIndexToFindExecutableNcchContent()
    {
        using var rom = new TemporaryRomFile(
            ".cia", CreateThreeDsCia(["AAAA", "ABCD"], bootIndex: 1));
        const string expectedUrl = "https://art.gametdb.com/3ds/coverHQ/EN/ABCD.png";
        using var handler = new RecordingHandler((request, _) =>
            Task.FromResult(new HttpResponseMessage(
                request.RequestUri!.AbsoluteUri == expectedUrl
                    ? HttpStatusCode.OK
                    : HttpStatusCode.NotFound)));
        using var http = new HttpClient(handler);

        var result = await ArtworkSourceClient.GetGameTdbCoverUrlAsync(
            NewGame("3ds", rom.Path), http);

        Assert.Equal(expectedUrl, result);
        Assert.Equal(expectedUrl, Assert.Single(handler.Requests).Url);
    }

    [Fact]
    public async Task GetGameTdbCoverUrlAsync_RejectsCiaWhenBootIndexDoesNotIdentifyContent()
    {
        using var rom = new TemporaryRomFile(
            ".cia", CreateThreeDsCia(["AAAA", "ABCD"], bootIndex: 2));
        using var handler = new RecordingHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        using var http = new HttpClient(handler);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            ArtworkSourceClient.GetGameTdbCoverUrlAsync(NewGame("3ds", rom.Path), http));

        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData(".wia", "WIA", "wii", 2u, "RABC01")]
    [InlineData(".rvz", "RVZ", "wii", 2u, "RABC01")]
    [InlineData(".wia", "WIA", "gamecube", 1u, "GABC01")]
    [InlineData(".rvz", "RVZ", "gamecube", 1u, "GABC01")]
    public async Task GetGameTdbCoverUrlAsync_ExtractsDiscIdFromWiaAndRvzHeaders(
        string extension, string magic, string platformId, uint discType, string gameId)
    {
        using var rom = new TemporaryRomFile(
            extension, CreateWiaOrRvzDisc(magic, gameId, discType));
        var expectedUrl = $"https://art.gametdb.com/wii/cover/EN/{gameId}.png";
        using var handler = new RecordingHandler((request, _) =>
            Task.FromResult(new HttpResponseMessage(
                request.RequestUri!.AbsoluteUri == expectedUrl
                    ? HttpStatusCode.OK
                    : HttpStatusCode.NotFound)));
        using var http = new HttpClient(handler);

        var result = await ArtworkSourceClient.GetGameTdbCoverUrlAsync(
            NewGame(platformId, rom.Path), http);

        Assert.Equal(expectedUrl, result);
        Assert.Equal(expectedUrl, Assert.Single(handler.Requests).Url);
    }

    [Fact]
    public async Task GetGameTdbCoverUrlAsync_RejectsWiaDiscTypeThatDoesNotMatchSelectedPlatform()
    {
        using var rom = new TemporaryRomFile(
            ".wia", CreateWiaOrRvzDisc("WIA", "GABC01", discType: 1));
        using var handler = new RecordingHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        using var http = new HttpClient(handler);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            ArtworkSourceClient.GetGameTdbCoverUrlAsync(NewGame("wii", rom.Path), http));

        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task GetGameTdbCoverUrlAsync_ReturnsNullWhenNoCoverExists()
    {
        using var rom = new TemporaryRomFile(".nds", CreateNdsRom("ABCE"));
        using var handler = new RecordingHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)));
        using var http = new HttpClient(handler);

        var result = await ArtworkSourceClient.GetGameTdbCoverUrlAsync(
            NewGame("nds", rom.Path), http);

        Assert.Null(result);
        Assert.Equal(12, handler.Requests.Count);
    }

    [Fact]
    public async Task GetGameTdbCoverUrlAsync_RejectsUnsupportedPlatformBeforeNetworkRequest()
    {
        using var handler = new RecordingHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        using var http = new HttpClient(handler);

        await Assert.ThrowsAsync<NotSupportedException>(() =>
            ArtworkSourceClient.GetGameTdbCoverUrlAsync(
                NewGame("psp", "unused.iso"), http));

        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task GetGameTdbCoverUrlAsync_StopsRegionLookupWhenCancellationOccursAfterFirstRequest()
    {
        using var rom = new TemporaryRomFile(".nds", CreateNdsRom("ABCE"));
        using var cancellation = new CancellationTokenSource();
        using var handler = new RecordingHandler((_, _) =>
        {
            cancellation.Cancel();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        });
        using var http = new HttpClient(handler);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ArtworkSourceClient.GetGameTdbCoverUrlAsync(
                NewGame("nds", rom.Path), http, cancellation.Token));

        Assert.Single(handler.Requests);
    }

    private static GameMetadata NewGame(string platformId, string romPath) => new()
    {
        PlatformId = platformId,
        FileName = Path.GetFileName(romPath),
        RomPath = romPath,
        Name = "Test Game"
    };

    private static byte[] CreateNcsdThreeDsRom(
        uint partitionOffsetUnits, int partitionOffset, string productCodeSuffix)
    {
        var bytes = new byte[partitionOffset + 0x160];
        Encoding.ASCII.GetBytes("NCSD").CopyTo(bytes, 0x100);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0x120, 4), partitionOffsetUnits);
        Encoding.ASCII.GetBytes("CTR-P-AAAA").CopyTo(bytes, 0x150);
        Encoding.ASCII.GetBytes("CTR-P-" + productCodeSuffix)
            .CopyTo(bytes, partitionOffset + 0x150);
        return bytes;
    }

    private static byte[] CreateThreeDsCia(string[] productCodeSuffixes, ushort bootIndex)
    {
        const int tmdOffset = 0x40;
        const int tmdSize = 0x240;
        const int bodyOffset = 4 + 0x100;
        const int contentCountOffset = bodyOffset + 0x9E;
        const int bootIndexOffset = bodyOffset + 0xA0;
        const int recordsOffset = bodyOffset + 0xA4;
        const ulong contentSize = 0x180;
        const ulong alignedContentSize = (contentSize + 0x3F) & ~0x3FUL;
        var contentBase = tmdOffset + tmdSize;
        var contentOffsets = Enumerable.Range(0, productCodeSuffixes.Length)
            .Select(index => (long)contentBase + (long)index * (long)alignedContentSize)
            .ToArray();
        var fileLength = contentBase +
            (long)productCodeSuffixes.Length * (long)alignedContentSize + 0x160;
        var bytes = new byte[fileLength];

        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0, 4), 0x20);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(12, 4), tmdSize);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(tmdOffset, 4), 0x00010001);
        BinaryPrimitives.WriteUInt16BigEndian(
            bytes.AsSpan(tmdOffset + contentCountOffset, 2), (ushort)productCodeSuffixes.Length);
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(tmdOffset + bootIndexOffset, 2), bootIndex);

        for (var index = 0; index < productCodeSuffixes.Length; index++)
        {
            var recordOffset = tmdOffset + recordsOffset + index * 0x30;
            BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(recordOffset + 4, 2), (ushort)index);
            BinaryPrimitives.WriteUInt64BigEndian(bytes.AsSpan(recordOffset + 8, 8), contentSize);
            Encoding.ASCII.GetBytes("CTR-P-" + productCodeSuffixes[index])
                .CopyTo(bytes, checked((int)contentOffsets[index] + 0x150));
        }

        return bytes;
    }

    private static byte[] CreateWiaOrRvzDisc(string magic, string gameId, uint discType)
    {
        var bytes = new byte[0xD8];
        Encoding.ASCII.GetBytes(magic).CopyTo(bytes, 0);
        bytes[3] = 1;
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(0x48, 4), discType);
        Encoding.ASCII.GetBytes(gameId).CopyTo(bytes, 0x58);
        return bytes;
    }

    private static byte[] CreateNdsRom(string gameCode)
    {
        var bytes = new byte[0x200];
        Encoding.ASCII.GetBytes(gameCode).CopyTo(bytes, 0x0C);
        return bytes;
    }

    private static byte[] CreateNdsZip(string gameCode)
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry("game.nds");
            using var stream = entry.Open();
            stream.Write(CreateNdsRom(gameCode));
        }
        return memory.ToArray();
    }

    private static byte[] CreateThreeDsRom(string productCode)
    {
        var bytes = new byte[0x200];
        Encoding.ASCII.GetBytes("NCCH").CopyTo(bytes, 0x100);
        Encoding.ASCII.GetBytes(productCode).CopyTo(bytes, 0x150);
        return bytes;
    }

    private static byte[] CreateWiiDisc(string gameId, bool wbfs)
    {
        var bytes = new byte[wbfs ? 0x220 : 0x20];
        if (wbfs)
        {
            Encoding.ASCII.GetBytes("WBFS").CopyTo(bytes, 0);
            Encoding.ASCII.GetBytes(gameId).CopyTo(bytes, 0x200);
            new byte[] { 0x5D, 0x1C, 0x9E, 0xA3 }.CopyTo(bytes, 0x218);
        }
        else
        {
            Encoding.ASCII.GetBytes(gameId).CopyTo(bytes, 0);
            new byte[] { 0x5D, 0x1C, 0x9E, 0xA3 }.CopyTo(bytes, 0x18);
        }
        return bytes;
    }

    private static byte[] CreateGameCubeDisc(string gameId)
    {
        var bytes = new byte[0x20];
        Encoding.ASCII.GetBytes(gameId).CopyTo(bytes, 0);
        new byte[] { 0xC2, 0x33, 0x9F, 0x3D }.CopyTo(bytes, 0x1C);
        return bytes;
    }

    private sealed class TemporaryRomFile : IDisposable
    {
        private readonly string _directory;

        public TemporaryRomFile(string extension, byte[] content)
        {
            _directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "GMM-GameTdbTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            Path = System.IO.Path.Combine(_directory, "TestGame" + extension);
            DirectoryPath = _directory;
            File.WriteAllBytes(Path, content);
        }

        public string Path { get; }
        public string DirectoryPath { get; }

        public void Dispose()
        {
            try { Directory.Delete(_directory, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private sealed class RecordingHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        : HttpMessageHandler
    {
        public List<RecordedRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(new RecordedRequest(request.Method, request.RequestUri!.AbsoluteUri));
            return await responder(request, cancellationToken);
        }
    }

    private sealed record RecordedRequest(HttpMethod Method, string Url);
}
