using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>A provider-neutral candidate shown during an explicit supplemental scrape.</summary>
public sealed record SupplementalScrapeCandidate(
    string Id,
    string Name,
    string Developer,
    string Publisher,
    string Players,
    string Rating,
    string Description,
    string ReleaseDate,
    string Genre,
    string Region,
    string Language,
    IReadOnlyList<string> AlternateNames,
    IReadOnlyDictionary<string, string> MediaUrls,
    double MatchScore,
    string MatchedTitle);

/// <summary>
/// A short-lived request created only while the user is supplementally scraping one ROM.
/// It is never retained as a first-stage unmatched-game queue.
/// </summary>
public sealed record SupplementalScrapeRequest(
    string RequestId,
    GameMetadata Game,
    string Provider,
    string SearchTerm,
    string PlatformId,
    DateTimeOffset CreatedAt,
    IReadOnlyList<SupplementalScrapeCandidate> Candidates);
