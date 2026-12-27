using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Reads provider-specific gamelists and discovers the basic-info card content
/// for one ROM. Rendering and provider ordering remain with MainForm.
/// </summary>
public sealed class GameInfoDiscoveryService
{
    private readonly Func<GameMetadata, string> _getPlatformId;
    private readonly Func<GameMetadata, string> _getGameDataFolderName;
    private readonly Action<string> _log;

    public GameInfoDiscoveryService(
        Func<GameMetadata, string> getPlatformId,
        Func<GameMetadata, string> getGameDataFolderName,
        Action<string> log)
    {
        _getPlatformId = getPlatformId ?? throw new ArgumentNullException(nameof(getPlatformId));
        _getGameDataFolderName = getGameDataFolderName ?? throw new ArgumentNullException(nameof(getGameDataFolderName));
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    public Dictionary<string, string> Discover(GameMetadata game, string romRootFolder)
    {
        ArgumentNullException.ThrowIfNull(game);
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var platformId = _getPlatformId(game);
        if (string.IsNullOrWhiteSpace(platformId)) return result;
        var gameDataFolderName = _getGameDataFolderName(game);

        string platformRoot;
        try { platformRoot = AppPaths.GetPlatformDirectory(gameDataFolderName); }
        catch { return result; }
        if (!Directory.Exists(platformRoot)) return result;

        var candidates = new List<(string Provider, string GamelistPath)>
        {
            ("ScreenScraper", AppPaths.GetGamelistPath(gameDataFolderName, "ScreenScraper"))
        };
        foreach (var provider in SourceProviderCatalog.All.Where(item =>
                     !item.Name.Equals("ScreenScraper", StringComparison.OrdinalIgnoreCase)))
        {
            var gamelistPath = AppPaths.GetGamelistPath(gameDataFolderName, provider.Name);
            if (File.Exists(gamelistPath))
                candidates.Add((provider.Name, gamelistPath));
        }

        var gameRomPath = string.IsNullOrWhiteSpace(game.RomPath) ? game.FileName : game.RomPath;
        var gameRelativeRomPath = GamelistWorkspaceService.GetGameRomPathForGamelistLookup(
            gameRomPath, romRootFolder,
            ex => _log(UiText.Format("MainForm_Message_127", "gamelist.xml", ex.Message)));
        if (string.IsNullOrWhiteSpace(gameRelativeRomPath)) return result;

        foreach (var candidate in candidates)
        {
            if (!File.Exists(candidate.GamelistPath)) continue;
            try
            {
                var settings = new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null
                };
                using var reader = XmlReader.Create(candidate.GamelistPath, settings);
                var document = XDocument.Load(reader);
                var matchingGame = document.Root?.Elements("game").FirstOrDefault(element =>
                {
                    var rom = element.Element("path")?.Value ?? "";
                    return GamelistWorkspaceService.PathsReferToSameRom(rom, gameRelativeRomPath);
                });
                if (matchingGame is not null &&
                    (string.Equals(matchingGame.Element("gmm_metadata")?.Value, "true", StringComparison.OrdinalIgnoreCase) ||
                     new[] { "desc", "developer", "publisher", "releasedate", "genre", "players", "rating" }
                         .Any(field => !string.IsNullOrWhiteSpace(matchingGame.Element(field)?.Value))))
                    result[candidate.Provider] = BuildGameInfoText(
                        matchingGame, Path.GetFileName(gameRomPath));
            }
            catch (Exception ex)
            {
                _log(UiText.Format("MainForm_Message_127", candidate.Provider, ex.Message));
            }
        }

        return result;
    }

    private static string BuildGameInfoText(XElement element, string fileName)
    {
        var ratingText = element.Element("rating")?.Value ?? "";
        var ratingStars = double.TryParse(ratingText,
            NumberStyles.Float, CultureInfo.InvariantCulture, out var rating)
            ? Math.Clamp(rating, 0, 1) * 5.0 : 0.0;
        string Value(string name) => element.Element(name)?.Value ?? "";
        var text = UiText.Format("MainForm_Message_128", Value("name"), Environment.NewLine, fileName, Environment.NewLine) +
                   UiText.Format("MainForm_Message_129", Value("releasedate"), Environment.NewLine, Value("developer"), Environment.NewLine) +
                   UiText.Format("MainForm_Message_130", Value("publisher"), Environment.NewLine, Value("genre"), Environment.NewLine) +
                   UiText.Format("MainForm_Message_131", ratingStars, Environment.NewLine, Environment.NewLine, Value("desc"));
        return UiText.Normalize(text);
    }
}
