using System.ComponentModel;
using GameMetadataManager;

namespace GameMetadataManager.Domain;

public sealed class GameMetadata
{
    [Browsable(false)]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [Browsable(false)]
    public string RomPath { get; set; } = "";
    [Browsable(false)]
    public string FileName { get; set; } = "";
    [Browsable(false)]
    public long FileSizeBytes { get; set; }
    [Browsable(false)]
    public string ScreenScraperGameId { get; set; } = "";
    [Browsable(false)]
    public string ScreenScraperSystemId { get; set; } = "";
    [Browsable(false)]
    [System.Xml.Serialization.XmlIgnore]
    public Dictionary<string, string> SourceGameIds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    [LocalizedCategory("PropertyCategory_BasicInfo"), LocalizedDisplayName("Property_Name")]
    public string Name { get; set; } = "";
    [Browsable(false)]
    public string PlatformId { get; set; } = "";
    [Browsable(false)]
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasLocalizedName { get; set; }
    [Browsable(false)]
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasLocalizedDescription { get; set; }
    [LocalizedCategory("PropertyCategory_BasicInfo"), LocalizedDisplayName("Property_Description")]
    public string Description { get; set; } = "";
    [LocalizedCategory("PropertyCategory_BasicInfo"), LocalizedDisplayName("Property_Developer")]
    public string Developer { get; set; } = "";
    [LocalizedCategory("PropertyCategory_BasicInfo"), LocalizedDisplayName("Property_Publisher")]
    public string Publisher { get; set; } = "";
    [LocalizedCategory("PropertyCategory_BasicInfo"), LocalizedDisplayName("Property_ReleaseDate")]
    public string ReleaseDate { get; set; } = "";
    [LocalizedCategory("PropertyCategory_BasicInfo"), LocalizedDisplayName("Property_Genre")]
    public string Genre { get; set; } = "";
    [LocalizedCategory("PropertyCategory_BasicInfo"), LocalizedDisplayName("Property_Players")]
    public string Players { get; set; } = "";
    [Browsable(false)]
    [System.Xml.Serialization.XmlIgnore]
    public bool HasProviderMetadata { get; set; }
    [Browsable(false)]
    public string Rating { get; set; } = "";

    [LocalizedCategory("PropertyCategory_BasicInfo"), LocalizedDisplayName("Property_RatingStars"), LocalizedDescription("Property_RatingStars_Description")]
    public double RatingStars
    {
        get
        {
            if (!double.TryParse(Rating, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var normalized))
                return 0;
            return Math.Round(Math.Clamp(normalized, 0, 1) * 5.0, 1,
                MidpointRounding.AwayFromZero);
        }
        set
        {
            var stars = Math.Round(Math.Clamp(value, 0, 5) * 2.0,
                MidpointRounding.AwayFromZero) / 2.0;
            Rating = (stars / 5.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
    [LocalizedCategory("PropertyCategory_Source"), LocalizedDisplayName("Property_Source")]
    public string Source { get; set; } = "";
    [Browsable(false)]
    [System.Xml.Serialization.XmlIgnore]
    public List<ScreenScraperMediaAsset> ScreenScraperMediaAssets { get; set; } = [];
    [Browsable(false)]
    public Dictionary<string, string> Media { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed record ScreenScraperMediaAsset(
    string Type, string Url, string Region, string Language, string Format);
