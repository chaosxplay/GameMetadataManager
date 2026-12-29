using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Enriches manually searched candidates with provider detail and artwork URLs.
/// UI state, progress presentation, selection dialogs, and temporary image caching
/// remain owned by MainForm and CandidateScreenshotCache.
/// </summary>
public sealed class SupplementalCandidatePreviewService
{
    private readonly Action<string> _log;

    public SupplementalCandidatePreviewService(Action<string> log) =>
        _log = log ?? throw new ArgumentNullException(nameof(log));

    public static SupplementalScrapeCandidate ToCandidate(ScreenScraperGame candidate) =>
        new(
            candidate.Id, candidate.Name, candidate.Developer, candidate.Publisher,
            candidate.Players, candidate.Rating, candidate.Synopsis, candidate.ReleaseDate,
            candidate.Genre, candidate.CountryVersion, candidate.LanguageVersion,
            candidate.AlternateNames,
            candidate.MediaAssets
                .Where(asset => IsHttpImageUrl(asset.Url))
                .GroupBy(asset => NormalizeReviewMediaKey(asset.Type), StringComparer.OrdinalIgnoreCase)
                .Where(group => !string.IsNullOrWhiteSpace(group.Key))
                .ToDictionary(group => group.Key, group => group.First().Url, StringComparer.OrdinalIgnoreCase),
            candidate.MatchScore, candidate.MatchedTitle,
            candidate.SourcePlatformId, candidate.SourcePlatformName);

    public async Task<SupplementalScrapeRequest> EnrichAsync(
        SupplementalScrapeRequest pending, AppSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pending);
        ArgumentNullException.ThrowIfNull(settings);
        var candidates = pending.Candidates.ToArray();

        static SupplementalScrapeCandidate AddArtwork(
            SupplementalScrapeCandidate candidate, IReadOnlyDictionary<string, string> media)
        {
            var updatedMedia = candidate.MediaUrls.ToDictionary(
                pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
            foreach (var pair in media)
            {
                var key = NormalizeReviewMediaKey(pair.Key);
                if (key.Length > 0 && IsHttpImageUrl(pair.Value) && !updatedMedia.ContainsKey(key))
                    updatedMedia[key] = pair.Value;
            }
            return candidate with { MediaUrls = updatedMedia };
        }

        try
        {
            if (pending.Provider.Equals("TheGamesDB", StringComparison.OrdinalIgnoreCase))
            {
                using var client = new TheGamesDbClient(settings);
                for (var index = 0; index < candidates.Length; index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        var detail = await client.GetGameAsync(candidates[index].Id, cancellationToken);
                        if (detail is not null)
                        {
                            candidates[index] = candidates[index] with
                            {
                                Developer = FirstNonEmpty(detail.DeveloperIds, candidates[index].Developer),
                                Publisher = FirstNonEmpty(detail.PublisherIds, candidates[index].Publisher),
                                ReleaseDate = FirstNonEmpty(detail.ReleaseDate, candidates[index].ReleaseDate)
                            };
                        }
                        var images = await client.GetImagesAsync(candidates[index].Id, cancellationToken);
                        var artwork = TheGamesDbResultMapper.MapImages(images);
                        candidates[index] = AddArtwork(candidates[index], artwork);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception)
                    {
                        _log(UiText.Format("PendingReview_Log_PreviewFailed",
                            pending.Provider, candidates[index].Name));
                    }
                }
            }
            else if (pending.Provider.Equals("Steam", StringComparison.OrdinalIgnoreCase) ||
                     pending.Provider.Equals("GOG", StringComparison.OrdinalIgnoreCase))
            {
                using var client = new PcStoreClient(settings);
                for (var index = 0; index < candidates.Length; index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        var detail = pending.Provider.Equals("Steam", StringComparison.OrdinalIgnoreCase)
                            ? await client.GetSteamGameAsync(candidates[index].Id, cancellationToken)
                            : await client.GetGogGameAsync(candidates[index].Id, cancellationToken);
                        if (detail is not null)
                        {
                            candidates[index] = candidates[index] with
                            {
                                Developer = FirstNonEmpty(detail.Developer, candidates[index].Developer),
                                Publisher = FirstNonEmpty(detail.Publisher, candidates[index].Publisher),
                                ReleaseDate = FirstNonEmpty(detail.ReleaseDate, candidates[index].ReleaseDate)
                            };
                            candidates[index] = AddArtwork(candidates[index], detail.MediaUrls);
                        }
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception)
                    {
                        _log(UiText.Format("PendingReview_Log_PreviewFailed",
                            pending.Provider, candidates[index].Name));
                    }
                }
            }
            else if (pending.Provider.Equals("SteamGridDB", StringComparison.OrdinalIgnoreCase))
            {
                if (!settings.ApiCredentials.TryGetValue("SteamGridDB.ApiKey", out var apiKey) ||
                    string.IsNullOrWhiteSpace(apiKey))
                    throw new InvalidOperationException(UiText.Get("PcStore_SteamGridDB_ApiKeyRequired"));

                using var client = new PcStoreClient(settings);
                var categories = new[] { "steamgrid" };
                for (var index = 0; index < candidates.Length; index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        var artwork = await client.GetSteamGridMediaByGameIdAsync(
                            candidates[index].Id, apiKey, categories, cancellationToken);
                        candidates[index] = AddArtwork(candidates[index], artwork);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception)
                    {
                        _log(UiText.Format("PendingReview_Log_PreviewFailed",
                            pending.Provider, candidates[index].Name));
                    }
                }
            }
            else if (pending.Provider.Equals("MobyGames", StringComparison.OrdinalIgnoreCase))
            {
                using var client = new MobyGamesClient(settings);
                // Respect the provider's request interval, but attempt every candidate
                // so each one gets the same artwork-selection opportunity.
                for (var index = 0; index < candidates.Length; index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        var matches = await client.SearchGamesAsync(
                            candidates[index].Name, pending.PlatformId, cancellationToken);
                        var match = matches.FirstOrDefault(game =>
                            game.Id.Equals(candidates[index].Id, StringComparison.OrdinalIgnoreCase));
                        var platform = match?.Platforms.FirstOrDefault();
                        if (platform is null) continue;

                        var detail = await client.GetGameAsync(match!.Id, platform.Id, platform.Name, cancellationToken);
                        if (detail is not null)
                        {
                            candidates[index] = candidates[index] with
                            {
                                Developer = FirstNonEmpty(detail.Developer, candidates[index].Developer),
                                Publisher = FirstNonEmpty(detail.Publisher, candidates[index].Publisher),
                                ReleaseDate = FirstNonEmpty(detail.ReleaseDate, candidates[index].ReleaseDate),
                                SourcePlatformId = platform.Id,
                                SourcePlatformName = platform.Name
                            };
                            candidates[index] = AddArtwork(candidates[index], detail.MediaUrls);
                        }
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception)
                    {
                        _log(UiText.Format("PendingReview_Log_PreviewFailed",
                            pending.Provider, candidates[index].Name));
                    }
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            _log(UiText.Format("PendingReview_Log_PreviewFailed",
                pending.Provider, pending.SearchTerm));
        }

        return pending with { Candidates = candidates };
    }

    private static string FirstNonEmpty(params string[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? "";

    private static bool IsHttpImageUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        uri.Scheme is "http" or "https";

    private static string NormalizeReviewMediaKey(string type) => type.Trim().ToLowerInvariant() switch
    {
        "sstitle" or "titlescreen" or "title screen" or "title-screen" or "title" => "titlescreen",
        "box-2d" or "box2d" or "boxart" or "image" or "cover" or "steamgrid" => "image",
        "ss" or "screenshot" or "snap" or "fanart" => "screenshot",
        "clearlogo" or "logo" or "wheel" => "logo",
        _ => ""
    };
}
