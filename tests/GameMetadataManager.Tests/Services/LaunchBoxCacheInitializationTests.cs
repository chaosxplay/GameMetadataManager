using System.IO.Compression;
using System.Net;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class LaunchBoxCacheInitializationTests
{
    [Fact]
    public async Task EnsureDatabaseAsync_BuildsAndReusesValidatedCacheWithoutRedownloading()
    {
        var cacheDirectory = Path.Combine(AppPaths.ConfDirectory, "Cache", "LaunchBox");
        if (Directory.Exists(cacheDirectory))
            Directory.Delete(cacheDirectory, recursive: true);

        Directory.CreateDirectory(cacheDirectory);
        try
        {
            var archiveBytes = CreateMetadataArchive();
            using var firstHandler = new ArchiveResponseHandler(archiveBytes);
            using var firstHttp = new HttpClient(firstHandler);
            using var firstClient = new LaunchBoxClient(new AppSettings());

            var firstDatabasePath = await firstClient.EnsureDatabaseAsync(firstHttp);

            Assert.True(File.Exists(firstDatabasePath));
            Assert.Equal(1, firstHandler.RequestCount);
            Assert.Empty(Directory.GetFiles(cacheDirectory, "*.tmp"));

            using var secondHandler = new RejectingHttpMessageHandler();
            using var secondHttp = new HttpClient(secondHandler);
            using var secondClient = new LaunchBoxClient(new AppSettings());

            var reusedDatabasePath = await secondClient.EnsureDatabaseAsync(secondHttp);

            Assert.Equal(firstDatabasePath, reusedDatabasePath);
            Assert.Equal(0, secondHandler.RequestCount);
            Assert.Empty(Directory.GetFiles(cacheDirectory, "*.tmp"));
        }
        finally
        {
            if (Directory.Exists(cacheDirectory))
                Directory.Delete(cacheDirectory, recursive: true);
        }
    }

    private static byte[] CreateMetadataArchive()
    {
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry("Metadata.xml");
            using var writer = new StreamWriter(entry.Open());
            writer.Write(
                """
                <?xml version="1.0" encoding="utf-8"?>
                <LaunchBox>
                  <Game>
                    <DatabaseID>cache-test-1</DatabaseID>
                    <Name>Cache Test Game</Name>
                    <Platform>Nintendo Entertainment System</Platform>
                  </Game>
                </LaunchBox>
                """);
        }

        return output.ToArray();
    }

    private sealed class ArchiveResponseHandler(byte[] archiveBytes) : HttpMessageHandler
    {
        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            Assert.Equal("https://gamesdb.launchbox-app.com/Metadata.zip", request.RequestUri?.ToString());
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(archiveBytes)
            });
        }
    }

    private sealed class RejectingHttpMessageHandler : HttpMessageHandler
    {
        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            throw new InvalidOperationException("A fresh validated LaunchBox cache should not be downloaded again.");
        }
    }
}
