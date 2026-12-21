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
/// It exists only for the duration of the user's explicit manual matching operation.
/// </summary>
public sealed record SupplementalScrapeRequest(
    GameMetadata Game,
    string Provider,
    string SearchTerm,
    string PlatformId,
    IReadOnlyList<SupplementalScrapeCandidate> Candidates);
