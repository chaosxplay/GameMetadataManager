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
    [Category("基本资料"), DisplayName("游戏名称")]
    public string Name { get; set; } = "";
    [Category("基本资料"), DisplayName("平台 ID")]
    public string PlatformId { get; set; } = "";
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
    [Category("基本资料"), DisplayName("评分")]
    public string Rating { get; set; } = "";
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
}
