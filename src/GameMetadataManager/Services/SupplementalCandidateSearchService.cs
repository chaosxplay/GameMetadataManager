using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Retrieves and normalizes candidates for the supplemental/manual scraping workflow.
/// Provider-specific API access stays here; selection, preview enrichment, caching,
/// and UI interaction remain with their existing owners.
/// </summary>
public sealed class SupplementalCandidateSearchService
{
    public async Task<IReadOnlyList<ScreenScraperGame>> SearchAsync(
        SupplementalScrapeRequest pending,
        string searchTerm,
        AppSettings settings,
        CancellationToken cancellationToken)
    {
        // Match ES-DE's REFINE SEARCH behavior: submit one complete user query
        // after shared bracket cleanup. Do not fan it out into single-word searches.
        cancellationToken.ThrowIfCancellationRequested();
        if (SupplementalSearchPlatformPolicy.RequiresPlatform(pending.Provider) &&
            string.IsNullOrWhiteSpace(pending.PlatformId))
            throw new InvalidOperationException(UiText.Get("PendingReview_Search_PlatformRequired"));
        if (!SupplementalSearchPlatformPolicy.AllowsPlatformSelection(
                pending.Provider, pending.PlatformId))
            throw new InvalidOperationException(UiText.Get("PendingReview_Search_PlatformUnsupported"));

        // Manual fuzzy search follows the same bracket-removal rule as
        // automatic scraping. Never submit the original bracketed query.
        var normalizedSearchTerm = GameNameMatcher.CleanTitle(searchTerm);
        if (string.IsNullOrWhiteSpace(normalizedSearchTerm)) return [];

        // SteamGridDB indexes game titles, not MAME short names. When the user
        // searches an arcade ROM set name such as "aof2" or "altbeastj", resolve
        // it to the canonical title before sending the single autocomplete query.
        if (pending.Provider.Equals("SteamGridDB", StringComparison.OrdinalIgnoreCase) &&
            pending.PlatformId.Equals("arcade", StringComparison.OrdinalIgnoreCase) &&
            MameMachineIndex.TryGetSteamGridSearchTitle(normalizedSearchTerm, out var mameTitle))
        {
            normalizedSearchTerm = mameTitle;
        }

        var candidates = await SearchForTermAsync(
            pending, normalizedSearchTerm, settings, cancellationToken);

        // Rank only candidates actually returned by the provider, using the
        // exact same normalized query that was sent to the provider.
        return candidates
            .Select((candidate, index) => new
            {
                Candidate = candidate,
                Index = index,
                Score = GameNameMatcher.ScoreFuzzySearch(
                    normalizedSearchTerm, candidate.AlternateNames.Append(candidate.Name))
            })
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Index)
            .Select(item => item.Candidate)
            .ToArray();
    }

    public static IReadOnlyList<ScreenScraperMediaAsset> ToReviewMediaAssets(
        IReadOnlyDictionary<string, string> mediaUrls) => mediaUrls
        .Where(pair => IsHttpImageUrl(pair.Value))
        .Select(pair => new ScreenScraperMediaAsset(
            pair.Key.Equals("screenshot", StringComparison.OrdinalIgnoreCase) ? "ss" : pair.Key,
            pair.Value, "", "", ""))
        .ToArray();

    private static async Task<IReadOnlyList<ScreenScraperGame>> SearchForTermAsync(
        SupplementalScrapeRequest pending,
        string searchTerm,
        AppSettings settings,
        CancellationToken cancellationToken)
    {
        switch (pending.Provider)
        {
            case "ScreenScraper":
            {
                using var client = new ScreenScraperClient(settings);
                return string.IsNullOrWhiteSpace(pending.PlatformId)
                    ? await client.SearchGamesAsync(
                        settings.ApiCredentials, searchTerm, null, cancellationToken)
                    : await client.SearchGamesForPlatformAsync(
                        settings.ApiCredentials, searchTerm, pending.PlatformId, cancellationToken);
            }
            case "TheGamesDB":
            {
                using var client = new TheGamesDbClient(settings);
                var games = await client.SearchGamesAsync(searchTerm, pending.PlatformId, cancellationToken);
                return games.Select(game => new ScreenScraperGame(
                    game.Id, game.Title, "", "", game.Players, game.Rating, game.Overview,
                    game.ReleaseDate, "", game.AlternateTitles?.ToArray() ?? [],
                    [], game.CountryVersion, game.LanguageVersion,
                    SourcePlatformId: game.PlatformId)).ToArray();
            }
            case "IGDB":
            {
                using var client = new IgdbClient(settings);
                var games = await client.SearchGamesAsync(searchTerm, pending.PlatformId, cancellationToken);
                return games.Select(game => new ScreenScraperGame(
                    game.Id, game.Name, game.Developers, game.Publishers, "", game.Rating,
                    FirstNonEmpty(game.Summary, game.Storyline), game.ReleaseDate, game.Genres,
                    game.AlternateNames?.ToArray() ?? [], ToReviewMediaAssets(game.MediaUrls),
                    SourcePlatformName: game.Platforms.FirstOrDefault() ?? ""))
                    .ToArray();
            }
            case "MobyGames":
            {
                using var client = new MobyGamesClient(settings);
                var games = await client.SearchGamesAsync(searchTerm, pending.PlatformId, cancellationToken);
                return games.Select(game => new ScreenScraperGame(
                    game.Id, game.Title, game.Developer, game.Publisher, game.Players,
                    game.Rating, game.Description, game.ReleaseDate, game.Genre, [],
                    ToReviewMediaAssets(game.MediaUrls),
                    SourcePlatformId: game.Platforms.FirstOrDefault()?.Id ?? "",
                    SourcePlatformName: game.Platforms.FirstOrDefault()?.Name ?? "")).ToArray();
            }
            case "Steam":
            case "GOG":
            {
                using var client = new PcStoreClient(settings);
                var games = pending.Provider.Equals("Steam", StringComparison.OrdinalIgnoreCase)
                    ? await client.SearchSteamAsync(searchTerm, cancellationToken)
                    : await client.SearchGogAsync(searchTerm, cancellationToken);
                return games.Select(game => new ScreenScraperGame(
                    game.Id, game.Name, "", "", "", "", "", "", "", [], [])).ToArray();
            }
            case "SteamGridDB":
            {
                if (!settings.ApiCredentials.TryGetValue("SteamGridDB.ApiKey", out var apiKey) ||
                    string.IsNullOrWhiteSpace(apiKey))
                    throw new InvalidOperationException(UiText.Get("PcStore_SteamGridDB_ApiKeyRequired"));
                using var client = new PcStoreClient(settings);
                var games = await client.SearchSteamGridGamesAsync(searchTerm, apiKey, cancellationToken);
                return games.Select(game => new ScreenScraperGame(
                    game.Id, game.Name, "", "", "", "", "", "", "", [], [])).ToArray();
            }
            case "ArcadeDB":
            {
                using var client = new ArcadeDbClient(settings);
                var result = await client.LookupRomSetAsync(
                    pending.PlatformId, searchTerm, false, cancellationToken);
                if (result is null) return [];
                return
                [
                    new ScreenScraperGame(result.RomSet, result.Title, result.Manufacturer, "",
                        result.Players, result.Rating, result.Description, result.ReleaseYear,
                        result.Genre, [], ToReviewMediaAssets(result.MediaUrls))
                ];
            }
            case "LaunchBox":
            {
                using var mediaHttp = NetworkHttpClientFactory.Create(settings, TimeSpan.FromMinutes(3));
                using var client = new LaunchBoxClient(settings);
                await client.EnsureDatabaseAsync(mediaHttp, cancellationToken);
                var searchGame = pending.Game;
                if (!string.IsNullOrWhiteSpace(pending.PlatformId) &&
                    !pending.PlatformId.Equals(searchGame.PlatformId, StringComparison.OrdinalIgnoreCase))
                {
                    searchGame = new GameMetadata
                    {
                        Id = pending.Game.Id,
                        RomPath = pending.Game.RomPath,
                        FileName = pending.Game.FileName,
                        PlatformId = pending.PlatformId,
                        Name = pending.Game.Name
                    };
                }
                var game = await client.LookupAsync(searchGame, mediaHttp, cancellationToken, searchTerm);
                if (game is null) return [];
                return
                [
                    new ScreenScraperGame(game.Id, game.Name, game.Developer, game.Publisher,
                        game.Players, game.Rating, game.Description, game.ReleaseDate, game.Genre,
                        [], ToReviewMediaAssets(game.MediaUrls))
                ];
            }
            default:
                throw new NotSupportedException(
                    UiText.Format("SupplementalScrape_ProviderUnsupported", pending.Provider));
        }
    }

    private static string FirstNonEmpty(params string[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? "";

    private static bool IsHttpImageUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        uri.Scheme is "http" or "https";
}
