using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

public sealed record ExternalScrapeResult(
    string Id, string Name, string Description, string Developer, string Publisher,
    string ReleaseDate, string Genre, string Players, string Rating,
    IReadOnlyDictionary<string, string> MediaUrls);

public readonly record struct ProviderResultApplicationOutcome(
    bool NamePreserved,
    bool DescriptionPreserved);

/// <summary>
/// Applies provider metadata to a game while preserving localized user data.
/// Provider orchestration, logging, and manual-review UI state remain in MainForm.
/// </summary>
public static class ProviderResultApplicationService
{
    public static ProviderResultApplicationOutcome Apply(
        GameMetadata game,
        string provider,
        ExternalScrapeResult result,
        AppSettings settings,
        bool overwriteExisting = false)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(settings);

        var includeMetadata = ProviderMetadataPolicy.ShouldIncludeMetadata(
            provider, settings.SourceDataCategories);
        var namePreserved = false;
        var descriptionPreserved = false;

        if (includeMetadata)
        {
            game.HasProviderMetadata |= ProviderMetadataPolicy.HasMetadataContent(
                result.Description, result.Developer, result.Publisher);

            if ((overwriteExisting || (!game.HasLocalizedName && !ContainsCjkText(game.Name))) &&
                !string.IsNullOrWhiteSpace(result.Name))
            {
                game.Name = result.Name;
            }
            else if (game.HasLocalizedName || ContainsCjkText(game.Name))
            {
                namePreserved = true;
            }

            if ((overwriteExisting || (!game.HasLocalizedDescription && !ContainsCjkText(game.Description))) &&
                !string.IsNullOrWhiteSpace(result.Description))
            {
                game.Description = result.Description;
            }
            else if (game.HasLocalizedDescription || ContainsCjkText(game.Description))
            {
                descriptionPreserved = true;
            }

            if (!string.IsNullOrWhiteSpace(result.Developer)) game.Developer = result.Developer;
            if (!string.IsNullOrWhiteSpace(result.Publisher)) game.Publisher = result.Publisher;
            if (!string.IsNullOrWhiteSpace(result.ReleaseDate)) game.ReleaseDate = result.ReleaseDate;
            if (!string.IsNullOrWhiteSpace(result.Genre)) game.Genre = result.Genre;
            if (!string.IsNullOrWhiteSpace(result.Players)) game.Players = result.Players;
            if (!string.IsNullOrWhiteSpace(result.Rating))
                game.Rating = NormalizeRating(result.Rating);
        }

        game.SourceGameIds[provider] = result.Id;
        game.Source = provider;

        return new ProviderResultApplicationOutcome(namePreserved, descriptionPreserved);
    }

    private static bool ContainsCjkText(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Any(ch =>
            (ch >= '\\u3400' && ch <= '\\u4DBF') ||
            (ch >= '\\u4E00' && ch <= '\\u9FFF') ||
            (ch >= '\\uF900' && ch <= '\\uFAFF'));

    private static string NormalizeRating(string value)
    {
        if (!double.TryParse(value, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var score) ||
            score < 0 || score > 100)
            return "";
        var normalized = score > 1 ? score / 100d : score;
        var rounded = Math.Round(normalized * 10, MidpointRounding.AwayFromZero);
        return (rounded / 10d).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
    }
}
