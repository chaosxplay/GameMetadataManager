using System.Net.Http;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class ExternalProviderLookupServiceTests
{
    private static ExternalProviderLookupService CreateService()
    {
        var matching = new ProviderCandidateMatchingService(_ => { }, (_, _) => null);
        return new ExternalProviderLookupService(
            new LaunchBoxLookupService(),
            new TheGamesDbLookupService(new TheGamesDbCandidateSearchService(_ => { })),
            new ArtworkSourceLookupService(),
            new PcStoreLookupService(matching),
            new CatalogProviderLookupService(matching));
    }

    [Theory]
    [InlineData("LaunchBox")]
    [InlineData("TheGamesDB")]
    [InlineData("Steam")]
    [InlineData("GOG")]
    [InlineData("SteamGridDB")]
    [InlineData("ArcadeDB")]
    [InlineData("IGDB")]
    [InlineData("MobyGames")]
    public async Task LookupAsync_ReturnsNullWhenRoutedProviderClientIsUnavailable(string provider)
    {
        using var mediaHttp = new HttpClient();
        var service = CreateService();

        var result = await service.LookupAsync(
            provider,
            "fc",
            "Example Game",
            new GameMetadata { Name = "Example Game", FileName = "Example Game.nes", RomPath = "Example Game.nes" },
            new AppSettings(),
            theGamesDbClient: null,
            arcadeDbClient: null,
            igdbClient: null,
            mobyGamesClient: null,
            pcStoreClient: null,
            launchBoxClient: null,
            mediaHttp,
            hasManualSearchTerm: false,
            manualSearchTerm: null,
            hasManualSelection: false,
            selectCandidate: (_, _, _, _, _) => null,
            log: _ => { },
            CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task LookupAsync_ThrowsForUnsupportedProvider()
    {
        using var mediaHttp = new HttpClient();
        var service = CreateService();

        await Assert.ThrowsAsync<NotSupportedException>(() => service.LookupAsync(
            "Unknown Provider",
            "fc",
            "Example Game",
            new GameMetadata { Name = "Example Game" },
            new AppSettings(),
            null, null, null, null, null, null,
            mediaHttp,
            false, null, false,
            (_, _, _, _, _) => null,
            _ => { },
            CancellationToken.None));
    }

    [Fact]
    public async Task LookupAsync_RejectsMissingRequiredArguments()
    {
        using var mediaHttp = new HttpClient();
        var service = CreateService();

        await Assert.ThrowsAsync<ArgumentException>(() => service.LookupAsync(
            "Steam", "fc", "Game", new GameMetadata(), new AppSettings(),
            null, null, null, null, null, null, mediaHttp,
            true, null, false, (_, _, _, _, _) => null, _ => { }, CancellationToken.None));
    }
}
