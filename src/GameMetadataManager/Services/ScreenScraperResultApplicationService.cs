using System.Globalization;
using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>Applies ScreenScraper metadata and source identity to a scanned game.</summary>
public static class ScreenScraperResultApplicationService
{
    public static ScreenScraperResultApplicationOutcome Apply(
        GameMetadata game,
        ScreenScraperGame result,
        string systemId,
        AppSettings settings,
        bool overwriteExisting = false)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(settings);

        var namePreserved = false;
        var descriptionPreserved = false;
        var includeMetadata = ProviderMetadataPolicy.ShouldIncludeMetadata(
            "ScreenScraper", settings.SourceDataCategories);
        if (includeMetadata)
        {
            game.HasProviderMetadata |= ProviderMetadataPolicy.HasMetadataContent(
                result.Synopsis, result.Developer, result.Publisher);
            if ((overwriteExisting || !game.HasLocalizedName) &&
                !string.IsNullOrWhiteSpace(result.Name))
                game.Name = result.Name;
            else if (game.HasLocalizedName)
                namePreserved = true;

            if ((overwriteExisting || !game.HasLocalizedDescription) &&
                !string.IsNullOrWhiteSpace(result.Synopsis))
                game.Description = result.Synopsis;
            else if (game.HasLocalizedDescription)
                descriptionPreserved = true;
            if (!string.IsNullOrWhiteSpace(result.Developer)) game.Developer = result.Developer;
            if (!string.IsNullOrWhiteSpace(result.Publisher)) game.Publisher = result.Publisher;
            if (!string.IsNullOrWhiteSpace(result.ReleaseDate)) game.ReleaseDate = result.ReleaseDate;
            if (!string.IsNullOrWhiteSpace(result.Genre)) game.Genre = result.Genre;
            if (!string.IsNullOrWhiteSpace(result.Players)) game.Players = result.Players;
            if (!string.IsNullOrWhiteSpace(result.Rating))
                game.Rating = NormalizeRating(result.Rating);
        }

        game.ScreenScraperGameId = result.Id;
        game.ScreenScraperSystemId = systemId;
        game.ScreenScraperMediaAssets = result.MediaAssets.ToList();
        game.Source = "ScreenScraper";
        return new ScreenScraperResultApplicationOutcome(namePreserved, descriptionPreserved);
    }

    public static string NormalizeRating(string value)
    {
        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var score) ||
            score < 0 || score > 20)
            return "";

        // ScreenScraper's "note" is explicitly a score out of 20.
        // Convert 0–20 directly to ES-DE's 0.0–1.0 ratio, then quantize
        // to ES-DE's half-star steps (0.1 in the normalized rating field).
        var normalized = Math.Round(score / 20.0 * 10.0,
            MidpointRounding.AwayFromZero) / 10.0;
        return normalized.ToString("0.0", CultureInfo.InvariantCulture);
    }
}

public sealed record ScreenScraperResultApplicationOutcome(
    bool NamePreserved,
    bool DescriptionPreserved);
