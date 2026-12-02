namespace GameMetadataManager.Domain;

public sealed class GameMetadata
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string RomPath { get; set; } = "";
    public string FileName { get; set; } = "";
    public string PlatformId { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Developer { get; set; } = "";
    public string Publisher { get; set; } = "";
    public string ReleaseDate { get; set; } = "";
    public string Genre { get; set; } = "";
    public string Players { get; set; } = "";
    public string Rating { get; set; } = "";
    public string Source { get; set; } = "";
    public Dictionary<string, string> Media { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
