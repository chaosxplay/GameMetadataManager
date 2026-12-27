using System.Net;
using System.IO.Compression;
using System.Text;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class ScreenScraperClientTests
{
    private static readonly IReadOnlyDictionary<string, string> Credentials =
        new Dictionary<string, string>
        {
            ["ScreenScraper.DeveloperId"] = "test-developer",
            ["ScreenScraper.DeveloperPassword"] = "test-developer-password",
            ["ScreenScraper.UserName"] = "member & name",
            ["ScreenScraper.UserPassword"] = "member password"
        };

    [Fact]
    public async Task SearchGamesAsync_MapsGameFieldsAndEncodesCredentials()
    {
        HttpRequestMessage? capturedRequest = null;
        using var client = CreateClient((request, _) =>
        {
            capturedRequest = request;
            return Task.FromResult(JsonResponse("""
                {
                  "header":{"success":"true"},
                  "response":{"jeux":[{
                    "id":1234,
                    "noms":[
                      {"langue":"en","text":"Metal Slug"},
                      {"langue":"zh-cn","text":"合金弹头"}
                    ],
                    "developpeur":"SNK",
                    "editeur":"SNK Playmore",
                    "joueurs":2,
                    "note":"18",
                    "synopsis":{"synopsis_en":"A run-and-gun action game."},
                    "dates":{"date_us":"1/2/1990","date_eu":"1991-05-06"},
                    "genres":{"genre_en":"Action"},
                    "region":"US",
                    "langue":"en",
                    "medias":[
                      {"type":"box-2D","url":"https://cdn.example/cover.png","region":"US","langue":"en","format":"png"},
                      {"type":"ss","url":"https://cdn.example/screenshot.jpg","region":"EU","langue":"en","format":"jpg"}
                    ]
                  }]}
                }
                """));
        });

        var games = await client.SearchGamesAsync(Credentials, "Metal Slug", "system 1");

        var game = Assert.Single(games);
        Assert.Equal("1234", game.Id);
        Assert.Equal("合金弹头", game.Name);
        Assert.Equal("SNK", game.Developer);
        Assert.Equal("SNK Playmore", game.Publisher);
        Assert.Equal("2", game.Players);
        Assert.Equal("18", game.Rating);
        Assert.Equal("A run-and-gun action game.", game.Synopsis);
        Assert.Equal("1/2/1990", game.ReleaseDate);
        Assert.Equal("Action", game.Genre);
        Assert.Contains("Metal Slug", game.AlternateNames);
        Assert.Equal("US", game.CountryVersion);
        Assert.Equal("en", game.LanguageVersion);
        Assert.Equal(2, game.MediaAssets.Count);
        Assert.Equal("https://cdn.example/cover.png", game.MediaAssets[0].Url);

        Assert.NotNull(capturedRequest);
        Assert.Equal("/api2/jeuRecherche.php", capturedRequest!.RequestUri!.AbsolutePath);
        Assert.Contains("recherche=Metal%20Slug", capturedRequest.RequestUri.Query);
        Assert.Contains("systemeid=system%201", capturedRequest.RequestUri.Query);
        Assert.Contains("ssid=member%20%26%20name", capturedRequest.RequestUri.Query);
        Assert.Contains("sspassword=member%20password", capturedRequest.RequestUri.Query);
        Assert.Contains("output=json", capturedRequest.RequestUri.Query);
    }

    [Fact]
    public async Task ResolveSystemIdAsync_MapsUnifiedGbaPlatformToScreenScraperNumericId()
    {
        HttpRequestMessage? capturedRequest = null;
        using var client = CreateClient((request, _) =>
        {
            capturedRequest = request;
            return Task.FromResult(JsonResponse("""
                {
                  "header":{"success":"true"},
                  "response":{"systemes":[
                    {"id":12,"noms":[{"langue":"en","text":"Game Boy Advance"}]}
                  ]}
                }
                """));
        });

        var systemId = await client.ResolveSystemIdAsync("gba", Credentials);

        Assert.Equal("12", systemId);
        Assert.NotNull(capturedRequest);
        Assert.Equal("/api2/systemesListe.php", capturedRequest!.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task SearchGamesAsync_WithoutPlatformOmitsSystemFilterAndKeepsCandidatePlatform()
    {
        HttpRequestMessage? searchRequest = null;
        using var client = CreateClient((request, _) =>
        {
            searchRequest = request;
            return Task.FromResult(JsonResponse(
                """
                {
                  "header":{"success":"true"},
                  "response":{"jeux":[{
                    "id":456,
                    "noms":[{"langue":"en","text":"Unfiltered Game"}],
                    "systeme":{"id":12,"nom":"Game Boy Advance"}
                  }]}
                }
                """));
        });

        var games = await client.SearchGamesAsync(Credentials, "Unfiltered Game");

        var game = Assert.Single(games);
        Assert.Equal("12", game.SourcePlatformId);
        Assert.Equal("Game Boy Advance", game.SourcePlatformName);
        Assert.NotNull(searchRequest);
        Assert.DoesNotContain("systemeid=", searchRequest!.RequestUri!.Query);
    }

    [Fact]
    public async Task SearchGamesForPlatformAsync_SendsResolvedNumericSystemId()
    {
        HttpRequestMessage? searchRequest = null;
        using var client = CreateClient((request, _) =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("systemesListe.php", StringComparison.Ordinal))
                return Task.FromResult(JsonResponse("""
                    {
                      "header":{"success":"true"},
                      "response":{"systemes":[
                        {"id":12,"noms":[{"langue":"en","text":"Game Boy Advance"}]}
                      ]}
                    }
                    """));

            searchRequest = request;
            return Task.FromResult(JsonResponse("""
                {
                  "header":{"success":"true"},
                  "response":{"jeux":[
                    {"id":456,"noms":[{"langue":"en","text":"Test Game"}]}
                  ]}
                }
                """));
        });

        var results = await client.SearchGamesForPlatformAsync(
            Credentials, "Test Game", "gba");

        Assert.Single(results);
        Assert.NotNull(searchRequest);
        var query = Uri.UnescapeDataString(searchRequest!.RequestUri!.Query);
        Assert.Contains("systemeid=12", query);
        Assert.DoesNotContain("systemeid=gba", query);
    }

    [Fact]
    public async Task GetGameByIdAsync_RequestsFullDetailsBySelectedGameId()
    {
        HttpRequestMessage? capturedRequest = null;
        using var client = CreateClient((request, _) =>
        {
            capturedRequest = request;
            return Task.FromResult(JsonResponse("""
                {
                  "header":{"success":"true"},
                  "response":{"jeu":{
                    "id":1234,
                    "noms":[{"langue":"en","text":"Metal Slug"}],
                    "developpeur":"SNK",
                    "editeur":"SNK Playmore",
                    "joueurs":2,
                    "note":"18",
                    "synopsis":{"synopsis_en":"A run-and-gun action game."},
                    "dates":{"date_us":"1990-01-02"},
                    "genres":{"genre_en":"Action"},
                    "medias":[
                      {"type":"box-2D","url":"https://cdn.example/cover.png","region":"US","langue":"en","format":"png"}
                    ]
                  }}
                }
                """));
        });

        var game = await client.GetGameByIdAsync(Credentials, "1234", "1");

        Assert.NotNull(game);
        Assert.Equal("1234", game.Id);
        Assert.Equal("Metal Slug", game.Name);
        Assert.Equal("SNK", game.Developer);
        Assert.Equal("SNK Playmore", game.Publisher);
        Assert.Equal("A run-and-gun action game.", game.Synopsis);
        Assert.Equal("Action", game.Genre);
        Assert.Single(game.MediaAssets);

        Assert.NotNull(capturedRequest);
        Assert.Equal("/api2/jeuInfos.php", capturedRequest!.RequestUri!.AbsolutePath);
        Assert.Contains("gameid=1234", capturedRequest.RequestUri.Query);
        Assert.Contains("systemeid=1", capturedRequest.RequestUri.Query);
        Assert.DoesNotContain("crc=", capturedRequest.RequestUri.Query);
        Assert.DoesNotContain("md5=", capturedRequest.RequestUri.Query);
        Assert.DoesNotContain("sha1=", capturedRequest.RequestUri.Query);
    }

    [Fact]
    public async Task GetGameByIdAsync_ReturnsNullWhenSelectedGameIsNotFound()
    {
        using var client = CreateClient((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)));

        var game = await client.GetGameByIdAsync(Credentials, "1234", "1");

        Assert.Null(game);
    }

    [Fact]
    public async Task SearchGamesAsync_ReturnsEmptyForNotFound()
    {
        using var client = CreateClient((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)));

        var games = await client.SearchGamesAsync(Credentials, "missing game");

        Assert.Empty(games);
    }

    [Fact]
    public async Task SearchGamesAsync_PropagatesRateLimitStatus()
    {
        using var client = CreateClient((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests)
            {
                Content = new StringContent("rate limited", Encoding.UTF8, "text/plain")
            }));

        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => client.SearchGamesAsync(Credentials, "rate limited game"));

        Assert.Equal(HttpStatusCode.TooManyRequests, exception.StatusCode);
    }

    [Fact]
    public async Task SearchGamesAsync_RejectsMalformedJson()
    {
        using var client = CreateClient((_, _) =>
            Task.FromResult(JsonResponse("""{"header":{"success":"true"},"jeux":[not-json]}""")));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => client.SearchGamesAsync(Credentials, "broken response"));

        Assert.IsAssignableFrom<System.Text.Json.JsonException>(exception.InnerException);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData((HttpStatusCode)426)]
    [InlineData((HttpStatusCode)430)]
    [InlineData((HttpStatusCode)431)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task SearchGamesAsync_PreservesAdditionalHttpErrorStatuses(HttpStatusCode statusCode)
    {
        using var client = CreateClient((_, _) =>
            Task.FromResult(new HttpResponseMessage(statusCode)
            {
                Content = new StringContent("provider error", Encoding.UTF8, "text/plain")
            }));

        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => client.SearchGamesAsync(Credentials, "http error game"));

        Assert.Equal(statusCode, exception.StatusCode);
    }

    [Fact]
    public async Task SearchGamesAsync_ClassifiesProviderQuotaErrors()
    {
        using var client = CreateClient((_, _) =>
            Task.FromResult(JsonResponse("""
                {
                  "header":{"success":"false","error":"Daily quota limit exceeded"}
                }
                """)));

        var exception = await Record.ExceptionAsync(
            () => client.SearchGamesAsync(Credentials, "quota limited game"));

        Assert.NotNull(exception);
        Assert.Equal("ScreenScraperQuotaException", exception.GetType().Name);
    }

    [Fact]
    public async Task SearchGamesAsync_RedactsCredentialsFromMalformedHtmlResponsePreview()
    {
        const string developerSecret = "developer-secret-value";
        const string memberSecret = "member-secret-value";
        const string passwordSecret = "password-secret-value";
        var responseBody = $"""
            <!DOCTYPE html><html><body>
            ssid={memberSecret} sspassword={passwordSecret} api_key={developerSecret}
            </body></html> trailing-invalid-json
            """;
        using var client = CreateClient((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(responseBody, Encoding.UTF8, "text/html")
            }));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => client.SearchGamesAsync(Credentials, "challenge response"));

        Assert.DoesNotContain(memberSecret, exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(passwordSecret, exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(developerSecret, exception.Message, StringComparison.Ordinal);
        Assert.Contains("[redacted]", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TestConnectionAsync_UsesDeveloperCredentialsWithoutMemberLogin()
    {
        HttpRequestMessage? capturedRequest = null;
        var developerCredentials = new Dictionary<string, string>
        {
            ["ScreenScraper.DeveloperId"] = "test-developer",
            ["ScreenScraper.DeveloperPassword"] = "test-developer-password"
        };
        using var client = CreateClient((request, _) =>
        {
            capturedRequest = request;
            return Task.FromResult(JsonResponse("""
                {
                  "header":{"success":"true"},
                  "response":{"systemes":[{"id":1,"noms":[{"langue":"en","text":"Arcade"}]}]}
                }
                """));
        });

        var message = await client.TestConnectionAsync(developerCredentials);

        Assert.False(string.IsNullOrWhiteSpace(message));
        Assert.NotNull(capturedRequest);
        Assert.Equal("/api2/systemesListe.php", capturedRequest!.RequestUri!.AbsolutePath);
        Assert.Contains("devid=test-developer", capturedRequest.RequestUri.Query);
        Assert.Contains("devpassword=test-developer-password", capturedRequest.RequestUri.Query);
        Assert.DoesNotContain("ssid=", capturedRequest.RequestUri.Query, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("sspassword=", capturedRequest.RequestUri.Query, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task TestConnectionAsync_UsesMemberAccountWhenCredentialsArePresent()
    {
        HttpRequestMessage? capturedRequest = null;
        using var client = CreateClient((request, _) =>
        {
            capturedRequest = request;
            return Task.FromResult(JsonResponse("""
                {
                  "header":{"success":"true"},
                  "response":{"ssuser":{"id":123}}
                }
                """));
        });

        var message = await client.TestConnectionAsync(Credentials);

        Assert.False(string.IsNullOrWhiteSpace(message));
        Assert.NotNull(capturedRequest);
        Assert.Equal("/api2/ssuserInfos.php", capturedRequest!.RequestUri!.AbsolutePath);
        Assert.Contains("ssid=member%20%26%20name", capturedRequest.RequestUri.Query);
        Assert.Contains("sspassword=member%20password", capturedRequest.RequestUri.Query);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TestConnectionAsync_RejectsPartialMemberCredentialsBeforeRequest(bool includeUserName)
    {
        var requestCount = 0;
        var credentials = new Dictionary<string, string>
        {
            ["ScreenScraper.DeveloperId"] = "test-developer",
            ["ScreenScraper.DeveloperPassword"] = "test-developer-password"
        };
        credentials[includeUserName ? "ScreenScraper.UserName" : "ScreenScraper.UserPassword"] = "partial-member-credential";
        using var client = CreateClient((_, _) =>
        {
            requestCount++;
            return Task.FromResult(JsonResponse("{}"));
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.TestConnectionAsync(credentials));

        Assert.Equal(0, requestCount);
    }

    [Fact]
    public async Task GetUserQuotaAsync_MapsQuotaCountersAndEncodesMemberCredentials()
    {
        HttpRequestMessage? capturedRequest = null;
        using var client = CreateClient((request, _) =>
        {
            capturedRequest = request;
            return Task.FromResult(JsonResponse("""
                {
                  "response":{"ssuser":{
                    "maxrequestsperdmin":"6",
                    "maxrequestsperday":20000,
                    "maxrequestskoperday":"invalid",
                    "requeststoday":123,
                    "requestskotoday":-5,
                    "maxthreads":"6"
                  }}
                }
                """));
        });

        var quota = await client.GetUserQuotaAsync(Credentials);

        Assert.Equal(6, quota.MaxRequestsPerMinute);
        Assert.Equal(20000, quota.MaxRequestsPerDay);
        Assert.Equal(0, quota.MaxFailedRequestsPerDay);
        Assert.Equal(123, quota.RequestsToday);
        Assert.Equal(0, quota.FailedRequestsToday);
        Assert.Equal(6, quota.MaxThreads);
        Assert.NotNull(capturedRequest);
        Assert.Equal("/api2/ssuserInfos.php", capturedRequest!.RequestUri!.AbsolutePath);
        Assert.Contains("ssid=member%20%26%20name", capturedRequest.RequestUri.Query);
        Assert.Contains("sspassword=member%20password", capturedRequest.RequestUri.Query);
    }

    [Fact]
    public async Task GetUserQuotaAsync_RequiresMemberCredentialsBeforeSendingRequest()
    {
        var requestCount = 0;
        var developerCredentials = new Dictionary<string, string>
        {
            ["ScreenScraper.DeveloperId"] = "test-developer",
            ["ScreenScraper.DeveloperPassword"] = "test-developer-password"
        };
        using var client = CreateClient((_, _) =>
        {
            requestCount++;
            return Task.FromResult(JsonResponse("{}"));
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.GetUserQuotaAsync(developerCredentials));

        Assert.Equal(0, requestCount);
    }

    [Fact]
    public async Task GetSystemsAsync_ParsesSystemEntriesAndAlternateNames()
    {
        using var client = CreateClient((_, _) =>
            Task.FromResult(JsonResponse("""
                {
                  "header":{"success":"true"},
                  "response":{"systemes":[
                    {"id":2,"noms":[{"langue":"en","text":"Nintendo Entertainment System"},{"langue":"fr","text":"NES"}],"parentid":0},
                    {"id":1,"noms":[{"langue":"en","text":"Arcade"}],"parentid":0}
                  ]}
                }
                """)));

        var systems = await client.GetSystemsAsync(Credentials);

        Assert.Equal(2, systems.Count);
        Assert.Equal("1", systems[0].Id);
        Assert.Equal("Arcade", systems[0].Name);
        Assert.Equal("2", systems[1].Id);
        Assert.Equal("Nintendo Entertainment System", systems[1].Name);
        Assert.Contains("NES", systems[1].AlternateNames!);
    }

    [Fact]
    public void MediaDefinitions_IncludeAllRetainedApiTypesAndExcludeUnsupportedTypes()
    {
        var expected = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["image"] = "box-2D",
            ["box3d"] = "box-3D",
            ["screenshot"] = "ss",
            ["titlescreen"] = "sstitle",
            ["fanart"] = "fanart",
            ["wheel"] = "wheel",
            ["wheel-carbon"] = "wheel-carbon",
            ["wheel-steel"] = "wheel-steel",
            ["steamgrid"] = "steamgrid",
            ["bezel-16-9"] = "bezel-16-9",
            ["video"] = "video",
            ["manual"] = "manuel",
            ["physicalmedia"] = "support-2D",
            ["support-texture"] = "support-texture"
        };

        Assert.Equal(expected.Count, ScreenScraperMediaDefinition.All.Count);
        Assert.DoesNotContain(ScreenScraperMediaDefinition.All, item => item.Key == "marquee");
        foreach (var (key, apiName) in expected)
            Assert.Contains(ScreenScraperMediaDefinition.All,
                item => item.Key == key && item.ApiName == apiName);

        var excluded = new[]
        {
            "box-2D-side", "box-2D-back", "box-texture", "sstable", "ssfronton1-1",
            "ssfronton4-3", "ssfronton16-9", "ssdmd", "sstopper", "maps", "figurine",
            "screenmarquee", "bezel-4-3", "bezel-4-3-v", "bezel-4-3-cocktail",
            "bezel-16-9-v", "bezel-16-9-cocktail", "video-normalized", "videotable",
            "videotable4k", "videofronton16-9", "videofronton4-3", "videodmd",
            "videotopper", "support-scan", "box-scan", "themehs", "themehb"
        };
        Assert.DoesNotContain(ScreenScraperMediaDefinition.All,
            item => excluded.Contains(item.ApiName, StringComparer.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("wheel-carbon", "wheel-carbon")]
    [InlineData("wheel-steel", "wheel-steel")]
    [InlineData("bezel-16-9", "bezel-16-9")]
    public async Task DownloadMediaAsync_UsesRomBasenameWithoutMediaTypeSuffix(string mediaKey, string apiType)
    {
        var directory = Path.Combine(Path.GetTempPath(), "GMM-ScreenScraper-" + Guid.NewGuid().ToString("N"));
        var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3 };
        using var client = CreateClient((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(png)
            }));

        try
        {
            var result = await client.DownloadMediaAsync(
                ScreenScraperMediaDefinition.All.Single(item => item.Key == mediaKey),
                directory,
                "Metal Slug",
                [new ScreenScraperMediaAsset(apiType, "https://cdn.example/media", "US", "en", "png")]);

            Assert.True(result.Downloaded);
            Assert.Equal("Metal Slug.png", Path.GetFileName(result.FilePath));
            Assert.Equal(png, await File.ReadAllBytesAsync(result.FilePath));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task DownloadMediaAsync_DetectsPngAndWritesFile()
    {
        var directory = Path.Combine(Path.GetTempPath(), "GMM-ScreenScraper-" + Guid.NewGuid().ToString("N"));
        var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3 };
        using var client = CreateClient((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(png)
            }));

        try
        {
            var result = await client.DownloadMediaAsync(
                ScreenScraperMediaDefinition.All.Single(item => item.Key == "image"),
                directory,
                "Metal Slug",
                [new ScreenScraperMediaAsset("box-2D", "https://cdn.example/cover", "US", "en", "png")]);

            Assert.True(result.Downloaded);
            Assert.Equal("image", result.Key);
            Assert.Equal("Metal Slug.png", Path.GetFileName(result.FilePath));
            Assert.Equal(png, await File.ReadAllBytesAsync(result.FilePath));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task DownloadMediaAsync_DoesNotUseUnconfiguredMediaTypeAsBoxArtFallback()
    {
        var directory = Path.Combine(Path.GetTempPath(), "GMM-ScreenScraper-" + Guid.NewGuid().ToString("N"));
        var requestCount = 0;
        using var client = CreateClient((_, _) =>
        {
            requestCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent([1, 2, 3])
            });
        });

        var result = await client.DownloadMediaAsync(
            ScreenScraperMediaDefinition.All.Single(item => item.Key == "image"),
            directory,
            "Metal Slug",
            [new ScreenScraperMediaAsset("unsupported-promo", "https://cdn.example/promo.jpg", "US", "en", "jpg")]);

        Assert.False(result.Downloaded);
        Assert.Equal(0, requestCount);
        Assert.False(Directory.Exists(directory));
    }

    [Fact]
    public async Task DownloadMediaAsync_OverwritesExistingMediaFileWhenRequested()
    {
        var directory = Path.Combine(Path.GetTempPath(), "GMM-ScreenScraper-" + Guid.NewGuid().ToString("N"));
        var oldBytes = new byte[] { 1, 2, 3 };
        var newBytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 4, 5, 6 };
        Directory.CreateDirectory(directory);
        var existingPath = Path.Combine(directory, "Metal Slug.png");
        await File.WriteAllBytesAsync(existingPath, oldBytes);
        using var client = CreateClient((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(newBytes)
            }));

        try
        {
            var result = await client.DownloadMediaAsync(
                ScreenScraperMediaDefinition.All.Single(item => item.Key == "image"),
                directory,
                "Metal Slug",
                [new ScreenScraperMediaAsset("box-2D", "https://cdn.example/new-cover", "US", "en", "png")],
                overwriteExisting: true);

            Assert.True(result.Downloaded);
            Assert.Equal(existingPath, result.FilePath);
            Assert.Equal(newBytes, await File.ReadAllBytesAsync(existingPath));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task DownloadMediaAsync_RejectsNoMediaResponse()
    {
        var directory = Path.Combine(Path.GetTempPath(), "GMM-ScreenScraper-" + Guid.NewGuid().ToString("N"));
        using var client = CreateClient((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("NOMEDIA", Encoding.UTF8, "text/plain")
            }));

        try
        {
            var result = await client.DownloadMediaAsync(
                ScreenScraperMediaDefinition.All.Single(item => item.Key == "image"),
                directory,
                "No Cover",
                [new ScreenScraperMediaAsset("box-2D", "https://cdn.example/no-media", "US", "en", "png")]);

            Assert.False(result.Downloaded);
            Assert.False(Directory.Exists(directory) && Directory.EnumerateFiles(directory).Any());
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task LookupGameAsync_UsesWholeArchiveHashesForExactHashMatch()
    {
        var romDirectory = Path.Combine(Path.GetTempPath(), "GMM-ScreenScraper-Lookup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(romDirectory);
        var romPath = Path.Combine(romDirectory, "Metal Slug.zip");
        try
        {
            await using (var file = File.Create(romPath))
            using (var archive = new ZipArchive(file, ZipArchiveMode.Create))
            await using (var entry = archive.CreateEntry("Metal Slug.nes").Open())
            {
                await entry.WriteAsync(new byte[] { 1, 3, 5, 7, 9, 11 });
            }

            var archiveHashes = await HashService.ComputeAllAsync(romPath, hashArchiveContainer: true);
            var entryHashes = await HashService.ComputeAllAsync(romPath);
            Assert.NotEqual(archiveHashes.Md5, entryHashes.Md5);
            HttpRequestMessage? capturedRequest = null;
            using var client = CreateClient((request, _) =>
            {
                capturedRequest = request;
                return Task.FromResult(JsonResponse("""
                    {
                      "header":{"success":"true"},
                      "response":{"jeu":{"id":1234,"noms":[{"langue":"en","text":"Metal Slug"}]}}
                    }
                    """));
            });
            var game = new GameMetadata
            {
                RomPath = romPath,
                FileName = Path.GetFileName(romPath),
                Name = "Metal Slug",
                PlatformId = "fc"
            };

            var result = await client.LookupGameAsync(Credentials, game, "1");

            Assert.NotNull(result);
            Assert.Equal(1d, result.MatchScore);
            Assert.Equal("Metal Slug", result.MatchedTitle);
            Assert.NotNull(capturedRequest);
            Assert.Equal("/api2/jeuInfos.php", capturedRequest!.RequestUri!.AbsolutePath);
            var query = capturedRequest.RequestUri.Query;
            Assert.Contains($"crc={archiveHashes.Crc32}", query);
            Assert.Contains($"md5={archiveHashes.Md5}", query);
            Assert.Contains($"sha1={archiveHashes.Sha1}", query);
            var decodedQuery = Uri.UnescapeDataString(query.Replace("+", " "));
            Assert.Contains("romnom=Metal Slug.zip", decodedQuery);
            Assert.Contains($"romtaille={archiveHashes.SizeBytes}", query);
        }
        finally
        {
            if (Directory.Exists(romDirectory)) Directory.Delete(romDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task LookupGameAsync_FallsBackToFilenameSearchWhenHashLookupReturns404()
    {
        var romPath = Path.Combine(Path.GetTempPath(), "GMM-ScreenScraper-Fallback-" + Guid.NewGuid().ToString("N") + ".zip");
        await File.WriteAllBytesAsync(romPath, new byte[] { 2, 4, 6, 8 });
        var requests = new List<HttpRequestMessage>();
        using var client = CreateClient((request, _) =>
        {
            requests.Add(request);
            if (request.RequestUri!.AbsolutePath.EndsWith("jeuInfos.php", StringComparison.OrdinalIgnoreCase))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));

            return Task.FromResult(JsonResponse("""
                {
                  "header":{"success":"true"},
                  "response":{"jeux":[{"id":1234,"noms":[{"langue":"en","text":"Metal Slug"}]}]}
                }
                """));
        });
        var game = new GameMetadata
        {
            RomPath = romPath,
            FileName = "Metal Slug.zip",
            Name = "Metal Slug",
            PlatformId = "fc"
        };

        try
        {
            var result = await client.LookupGameAsync(Credentials, game, "1");

            Assert.NotNull(result);
            Assert.Equal("Metal Slug", result.MatchedTitle);
            Assert.True(result.MatchScore >= 0.84);
            Assert.True(requests.Count >= 2);
            Assert.EndsWith("jeuInfos.php", requests[0].RequestUri!.AbsolutePath);
            Assert.All(requests.Skip(1), request =>
                Assert.EndsWith("jeuRecherche.php", request.RequestUri!.AbsolutePath));
            Assert.Contains("recherche=Metal%20Slug", requests[1].RequestUri!.Query);
        }
        finally
        {
            if (File.Exists(romPath)) File.Delete(romPath);
        }
    }

    [Fact]
    public async Task LookupGameAsync_DoesNotAutoSelectAmbiguousExactFilenameResults()
    {
        var romPath = Path.Combine(Path.GetTempPath(), "GMM-ScreenScraper-Ambiguous-" + Guid.NewGuid().ToString("N") + ".zip");
        await File.WriteAllBytesAsync(romPath, new byte[] { 2, 4, 6, 8 });
        using var client = CreateClient((request, _) =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("jeuInfos.php", StringComparison.OrdinalIgnoreCase))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));

            return Task.FromResult(JsonResponse("""
                {
                  "header":{"success":"true"},
                  "response":{"jeux":[
                    {"id":1234,"noms":[{"langue":"en","text":"Metal Slug"}],"region":"us"},
                    {"id":5678,"noms":[{"langue":"en","text":"Metal Slug"}],"region":"jp"}
                  ]}
                }
                """));
        });
        var game = new GameMetadata
        {
            RomPath = romPath,
            FileName = "Metal Slug.zip",
            Name = "Metal Slug",
            PlatformId = "fc"
        };

        try
        {
                        var result = await client.LookupGameDetailedAsync(Credentials, game, "1");
            Assert.Null(result.Game);
            Assert.True(result.RequiresManualReview);
            Assert.Equal(2, result.Candidates.Count);
            Assert.All(result.Candidates, candidate => Assert.Equal(1d, candidate.MatchScore));
        }
        finally
        {
            if (File.Exists(romPath)) File.Delete(romPath);
        }
    }

    [Fact]
    public async Task LookupGameAsync_DefersFuzzyOnlyFilenameCandidate()
    {
        var romPath = Path.Combine(Path.GetTempPath(), "GMM-ScreenScraper-Fuzzy-" + Guid.NewGuid().ToString("N") + ".zip");
        await File.WriteAllBytesAsync(romPath, new byte[] { 2, 4, 6, 8 });
        using var client = CreateClient((request, _) =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("jeuInfos.php", StringComparison.OrdinalIgnoreCase))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));

            return Task.FromResult(JsonResponse("""
                {
                  "header":{"success":"true"},
                  "response":{"jeux":[
                    {"id":1234,"noms":[{"langue":"en","text":"Metal Slug Advance"}]}
                  ]}
                }
                """));
        });
        var game = new GameMetadata
        {
            RomPath = romPath,
            FileName = "Metal Slug.zip",
            Name = "Metal Slug",
            PlatformId = "fc"
        };

        try
        {
                        var result = await client.LookupGameDetailedAsync(Credentials, game, "1");
            Assert.Null(result.Game);
            Assert.True(result.RequiresManualReview);
            Assert.Single(result.Candidates);
            Assert.Equal("Metal Slug Advance", result.Candidates[0].Name);
        }
        finally
        {
            if (File.Exists(romPath)) File.Delete(romPath);
        }
    }

    [Fact]
    public async Task SearchGamesAsync_HonorsCancellationBeforeSendingRequest()
    {
        var requestCount = 0;
        using var client = CreateClient((_, _) =>
        {
            requestCount++;
            return Task.FromResult(JsonResponse("""{"header":{"success":"true"},"jeux":[]}"""));
        });
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.SearchGamesAsync(Credentials, "cancel me", cancellationToken: cancellation.Token));

        Assert.Equal(0, requestCount);
    }

    private static ScreenScraperClient CreateClient(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responseFactory)
    {
        var handler = new StubHttpMessageHandler(responseFactory);
        return new ScreenScraperClient(new HttpClient(handler), new AppSettings());
    }

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responseFactory)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            responseFactory(request, cancellationToken);
    }
}
