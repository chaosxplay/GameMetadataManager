using System.ComponentModel;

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
    [Category("基本资料"), DisplayName("游戏名称")]
    public string Name { get; set; } = "";
    [Browsable(false)]
    public string PlatformId { get; set; } = "";
    [Browsable(false)]
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasLocalizedName { get; set; }
    [Browsable(false)]
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasLocalizedDescription { get; set; }
    [Category("基本资料"), DisplayName("游戏简介")]
    public string Description { get; set; } = "";
    [Category("基本资料"), DisplayName("开发商")]
    public string Developer { get; set; } = "";
    [Category("基本资料"), DisplayName("发行商")]
    public string Publisher { get; set; } = "";
    [Category("基本资料"), DisplayName("发行日期")]
    public string ReleaseDate { get; set; } = "";
    [Category("基本资料"), DisplayName("游戏类型")]
    public string Genre { get; set; } = "";
    [Category("基本资料"), DisplayName("玩家人数")]
    public string Players { get; set; } = "";
    [Browsable(false)]
    public string Rating { get; set; } = "";

    [Category("基本资料"), DisplayName("评分（星级，0–5）"), Description("按半颗星递增；保存时自动换算为 ES-DE 的 0.0–1.0 评分。")]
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
    [Category("资料来源"), DisplayName("资料来源")]
    public string Source { get; set; } = "";
    [Browsable(false)]
    [System.Xml.Serialization.XmlIgnore]
    public List<ScreenScraperMediaAsset> ScreenScraperMediaAssets { get; set; } = [];
    [Browsable(false)]
    public Dictionary<string, string> Media { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed record ScreenScraperMediaAsset(
    string Type, string Url, string Region, string Language, string Format);
