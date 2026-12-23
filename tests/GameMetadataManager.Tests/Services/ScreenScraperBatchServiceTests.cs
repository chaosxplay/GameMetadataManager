using System.Net;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class ScreenScraperBatchServiceTests
{
    [Fact]
    public async Task LookupSelectedAsync_RespectsAuthorizedConcurrencyAndCachesSystemIdPerPlatform()
    {
        var games = await CreateGamesAsync(6);
        try
        {
            var settings = MemberSettings();
            var client = new FakeScreenScraperClient(settings)
            {
                Quota = new ScreenScraperQuota(0, 20000, 100, 0, 0, 2)
            };
            var service = CreateService(client);

            var result = await service.LookupSelectedAsync(
                games, settings, game => game.PlatformId,
                ApplyResult, (_, _, _) => { }, _ => { }, CancellationToken.None);

            Assert.Equal(6, result.Succeeded);
            Assert.Equal(6, result.Matched);
            Assert.Equal(0, result.NotFound);
            Assert.False(result.StoppedByQuota);
            Assert.Equal(1, client.ResolveSystemIdCalls);
            Assert.InRange(client.MaximumConcurrentLookups, 2, 2);
        }
        finally
        {
            DeleteGames(games);
        }
    }

    [Fact]
    public async Task LookupSelectedAsync_ContinuesAfterAnIndividualGameFails()
    {
        var games = await CreateGamesAsync(3);
        try
        {
            var settings = MemberSettings();
            var client = new FakeScreenScraperClient(settings)
            {
                Quota = new ScreenScraperQuota(0, 20000, 100, 0, 0, 1),
                Lookup = game => game.Name == "Game 2"
                    ? throw new InvalidOperationException("simulated lookup failure")
                    : Task.FromResult(CreateLookup(game))
            };

            var result = await CreateService(client).LookupSelectedAsync(
                games, settings, game => game.PlatformId,
                ApplyResult, (_, _, _) => { }, _ => { }, CancellationToken.None);

            Assert.Equal(2, result.Succeeded);
            Assert.Equal(2, result.Matched);
            Assert.Single(result.Failures);
            Assert.False(result.StoppedByQuota);
        }
        finally
        {
            DeleteGames(games);
        }
    }

    [Fact]
    public async Task LookupSelectedAsync_StopsPendingWorkWhenQuotaIsExhausted()
    {
        var games = await CreateGamesAsync(4);
        try
        {
            var settings = MemberSettings();
            var client = new FakeScreenScraperClient(settings)
            {
                Quota = new ScreenScraperQuota(0, 20000, 100, 0, 0, 1),
                Lookup = _ => throw new ScreenScraperQuotaException("daily quota exhausted")
            };

            var result = await CreateService(client).LookupSelectedAsync(
                games, settings, game => game.PlatformId,
                ApplyResult, (_, _, _) => { }, _ => { }, CancellationToken.None);

            Assert.True(result.StoppedByQuota);
            Assert.Equal(0, result.Succeeded);
            Assert.Equal(1, client.LookupCalls);
            Assert.Single(result.Failures);
        }
        finally
        {
            DeleteGames(games);
        }
    }

    [Fact]
    public async Task LookupSelectedAsync_RetainsCompletedGamesWhenUserCancels()
    {
        var games = await CreateGamesAsync(3);
        using var cancellation = new CancellationTokenSource();
        try
        {
            var settings = new AppSettings();
            settings.SourceMediaCategories["ScreenScraper"] = [];
            var client = new FakeScreenScraperClient(settings);
            var result = await CreateService(client).LookupSelectedAsync(
                games, settings, game => game.PlatformId,
                (game, match, systemId, appSettings) =>
                {
                    ApplyResult(game, match, systemId, appSettings);
                    if (game.Name == "Game 1") cancellation.Cancel();
                },
                (_, _, _) => { }, _ => { }, cancellation.Token);

            Assert.True(result.Cancelled);
            Assert.Equal(1, result.Succeeded);
            Assert.Equal(1, result.Matched);
        }
        finally
        {
            DeleteGames(games);
        }
    }

    [Fact]
    public async Task LookupSelectedAsync_DoesNotStartLookupsWhenDailyQuotaIsAlreadyExhausted()
    {
        var games = await CreateGamesAsync(2);
        try
        {
            var settings = MemberSettings();
            var client = new FakeScreenScraperClient(settings)
            {
                Quota = new ScreenScraperQuota(0, 10, 100, 10, 0, 1)
            };

            var result = await CreateService(client).LookupSelectedAsync(
                games, settings, game => game.PlatformId,
                ApplyResult, (_, _, _) => { }, _ => { }, CancellationToken.None);

            Assert.Equal(0, result.Succeeded);
            Assert.Equal(0, client.ResolveSystemIdCalls);
            Assert.Equal(0, client.LookupCalls);
            Assert.Single(result.Failures);
        }
        finally
        {
            DeleteGames(games);
        }
    }

    [Fact]
    public async Task LookupSelectedAsync_StopsPendingWorkOnHttpRateLimit()
    {
        var games = await CreateGamesAsync(4);
        try
        {
            var settings = MemberSettings();
            var client = new FakeScreenScraperClient(settings)
            {
                Quota = new ScreenScraperQuota(0, 20000, 100, 0, 0, 1),
                Lookup = _ => Task.FromException<ScreenScraperLookupResult>(
                    new HttpRequestException("rate limited", null, HttpStatusCode.TooManyRequests))
            };

            var result = await CreateService(client).LookupSelectedAsync(
                games, settings, game => game.PlatformId,
                ApplyResult, (_, _, _) => { }, _ => { }, CancellationToken.None);

            Assert.True(result.StoppedByQuota);
            Assert.False(result.Cancelled);
            Assert.Equal(1, client.LookupCalls);
            Assert.Equal(0, result.Succeeded);
        }
        finally
        {
            DeleteGames(games);
        }
    }

    [Fact]
    public async Task LookupSelectedAsync_DoesNotStartLookupsWhenFailedRequestQuotaIsExhausted()
    {
        var games = await CreateGamesAsync(2);
        try
        {
            var settings = MemberSettings();
            var client = new FakeScreenScraperClient(settings)
            {
                Quota = new ScreenScraperQuota(0, 20000, 10, 0, 10, 1)
            };

            var result = await CreateService(client).LookupSelectedAsync(
                games, settings, game => game.PlatformId,
                ApplyResult, (_, _, _) => { }, _ => { }, CancellationToken.None);

            Assert.Equal(0, result.Succeeded);
            Assert.Equal(0, client.ResolveSystemIdCalls);
            Assert.Equal(0, client.LookupCalls);
            Assert.Single(result.Failures);
        }
        finally
        {
            DeleteGames(games);
        }
    }

    [Fact]
    public async Task LookupSelectedAsync_UsesSingleWorkerWithoutMemberAccount()
    {
        var games = await CreateGamesAsync(6);
        try
        {
            var settings = new AppSettings();
            settings.SourceMediaCategories["ScreenScraper"] = [];
            var client = new FakeScreenScraperClient(settings);

            var result = await CreateService(client).LookupSelectedAsync(
                games, settings, game => game.PlatformId,
                ApplyResult, (_, _, _) => { }, _ => { }, CancellationToken.None);

            Assert.Equal(6, result.Succeeded);
            Assert.Equal(0, client.GetUserQuotaCalls);
            Assert.Equal(1, client.MaximumConcurrentLookups);
        }
        finally
        {
            DeleteGames(games);
        }
    }

    [Fact]
    public async Task LookupSelectedAsync_CountsNotFoundGamesAndContinuesProcessing()
    {
        var games = await CreateGamesAsync(3);
        try
        {
            var settings = MemberSettings();
            var client = new FakeScreenScraperClient(settings)
            {
                Quota = new ScreenScraperQuota(0, 20000, 100, 0, 0, 1),
                Lookup = game => game.Name == "Game 2"
                    ? Task.FromResult(new ScreenScraperLookupResult(null, [], false))
                    : Task.FromResult(CreateLookup(game))
            };

            var result = await CreateService(client).LookupSelectedAsync(
                games, settings, game => game.PlatformId,
                ApplyResult, (_, _, _) => { }, _ => { }, CancellationToken.None);

            Assert.Equal(2, result.Succeeded);
            Assert.Equal(2, result.Matched);
            Assert.Equal(1, result.NotFound);
            Assert.Equal(3, client.LookupCalls);
            Assert.Single(result.Failures);
        }
        finally
        {
            DeleteGames(games);
        }
    }

    private static ScreenScraperBatchService CreateService(FakeScreenScraperClient client)
    {
        var media = new MediaDownloadService(
            _ => "batch-test-platform",
            _ => "",
            _ => { });
        return new ScreenScraperBatchService(media, _ => client);
    }

    private static AppSettings MemberSettings()
    {
        var settings = new AppSettings();
        settings.ApiCredentials["ScreenScraper.UserName"] = "test-member";
        settings.ApiCredentials["ScreenScraper.UserPassword"] = "test-password";
        settings.SourceMediaCategories["ScreenScraper"] = [];
        return settings;
    }

    private static void ApplyResult(
        GameMetadata game, ScreenScraperGame match, string systemId, AppSettings settings)
    {
        game.ScreenScraperGameId = match.Id;
        game.ScreenScraperSystemId = systemId;
    }

    private static ScreenScraperLookupResult CreateLookup(GameMetadata game) =>
        new(new ScreenScraperGame(
            game.Id, game.Name, "", "", "", "", "", "", "", [], [],
            MatchMethod: "test", MatchedTitle: game.Name, MatchScore: 1d), [], false);

    private static async Task<List<GameMetadata>> CreateGamesAsync(int count)
    {
        var games = new List<GameMetadata>();
        for (var index = 1; index <= count; index++)
        {
            var path = Path.Combine(Path.GetTempPath(),
                $"GMM-ScreenScraperBatch-{Guid.NewGuid():N}.rom");
            await File.WriteAllBytesAsync(path, [1, 2, 3, (byte)index]);
            games.Add(new GameMetadata
            {
                RomPath = path,
                FileName = Path.GetFileName(path),
                Name = $"Game {index}",
                PlatformId = "gba"
            });
        }
        return games;
    }

    private static void DeleteGames(IEnumerable<GameMetadata> games)
    {
        foreach (var game in games)
            if (File.Exists(game.RomPath)) File.Delete(game.RomPath);
    }

    private sealed class FakeScreenScraperClient : ScreenScraperClient
    {
        private int _activeLookups;
        private int _maximumConcurrentLookups;
        private int _resolveSystemIdCalls;
        private int _lookupCalls;\n        private int _getUserQuotaCalls;

        public FakeScreenScraperClient(AppSettings settings)
            : base(new HttpClient(new NoNetworkHandler()), settings) { }

        public ScreenScraperQuota Quota { get; init; } = new(0, 20000, 100, 0, 0, 1);
        public Func<GameMetadata, Task<ScreenScraperLookupResult>>? Lookup { get; init; }
        public int ResolveSystemIdCalls => Volatile.Read(ref _resolveSystemIdCalls);
        public int LookupCalls => Volatile.Read(ref _lookupCalls);\n        public int GetUserQuotaCalls => Volatile.Read(ref _getUserQuotaCalls);
        public int MaximumConcurrentLookups => Volatile.Read(ref _maximumConcurrentLookups);

        public override void ConfigureRequestRate(int maxRequestsPerMinute) { }

        public override Task<ScreenScraperQuota> GetUserQuotaAsync(
            IReadOnlyDictionary<string, string> credentials,
            CancellationToken cancellationToken = default) =>
        {\n            Interlocked.Increment(ref _getUserQuotaCalls);\n            return Task.FromResult(Quota);\n        }

        public override Task<string> ResolveSystemIdAsync(
            string platformId,
            IReadOnlyDictionary<string, string> credentials,
            CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _resolveSystemIdCalls);
            return Task.FromResult("12");
        }

        public override async Task<ScreenScraperLookupResult> LookupGameDetailedAsync(
            IReadOnlyDictionary<string, string> credentials,
            GameMetadata game,
            string systemId,
            CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _lookupCalls);
            var active = Interlocked.Increment(ref _activeLookups);
            UpdateMaximum(active);
            try
            {
                if (Lookup is not null) return await Lookup(game);
                await Task.Delay(40, cancellationToken);
                return CreateLookup(game);
            }
            finally
            {
                Interlocked.Decrement(ref _activeLookups);
            }
        }

        public override void Dispose() { }

        private void UpdateMaximum(int active)
        {
            while (true)
            {
                var current = Volatile.Read(ref _maximumConcurrentLookups);
                if (active <= current) return;
                if (Interlocked.CompareExchange(ref _maximumConcurrentLookups, active, current) == current)
                    return;
            }
        }
    }

    private sealed class NoNetworkHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromException<HttpResponseMessage>(
                new InvalidOperationException("The batch service test must not access the network."));
    }
}
