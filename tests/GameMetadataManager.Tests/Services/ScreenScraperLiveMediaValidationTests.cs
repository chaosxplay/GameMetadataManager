using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using GameMetadataManager;
using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Xunit;
using Xunit.Abstractions;

namespace GameMetadataManager.Tests.Services;

/// <summary>
/// Optional live integration test. It is run only by the dedicated workflow,
/// using the repository's existing ScreenScraper developer credentials.
/// </summary>
public sealed class ScreenScraperLiveMediaValidationTests(ITestOutputHelper output)
{
    private const string DefaultGameTitle = "Advance Wars 2 - Black Hole Rising";
    private const string DefaultFileBaseName = "Advance Wars 2 - Black Hole Rising (USA, Australia)";

    [Fact]
    public async Task LiveCatalogueAndAdvanceWars2Assets_MatchTheApprovedGmmMediaLayout()
    {
        var developerId = Environment.GetEnvironmentVariable("GMM_SCREENSCRAPER_DEVELOPER_ID");
        var developerPassword = Environment.GetEnvironmentVariable("GMM_SCREENSCRAPER_DEVELOPER_PASSWORD");
        if (string.IsNullOrWhiteSpace(developerId) || string.IsNullOrWhiteSpace(developerPassword))
        {
            output.WriteLine("Live ScreenScraper validation was not run: developer credentials are not configured.");
            return;
        }

        var gameTitle = Environment.GetEnvironmentVariable("GMM_SCREENSCRAPER_LIVE_GAME_TITLE");
        if (string.IsNullOrWhiteSpace(gameTitle)) gameTitle = DefaultGameTitle;
        var platformId = Environment.GetEnvironmentVariable("GMM_SCREENSCRAPER_LIVE_PLATFORM_ID");
        if (string.IsNullOrWhiteSpace(platformId)) platformId = "gba";
        var fileBaseName = gameTitle.Equals(DefaultGameTitle, StringComparison.OrdinalIgnoreCase)
            ? DefaultFileBaseName
            : gameTitle;

        var credentials = new Dictionary<string, string>
        {
            ["ScreenScraper.DeveloperId"] = developerId,
            ["ScreenScraper.DeveloperPassword"] = developerPassword
        };
        var settings = new AppSettings();
        var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("GameMetadataManager/1.5.0");
        using var client = new ScreenScraperClient(http, settings);

        var outputRoot = Environment.GetEnvironmentVariable("GMM_SCREENSCRAPER_LIVE_OUTPUT");
        var preserveOutput = !string.IsNullOrWhiteSpace(outputRoot);
        if (!preserveOutput)
            outputRoot = Path.Combine(Path.GetTempPath(),
                "GMM-ScreenScraper-LiveValidation-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outputRoot!);

        var report = new StringBuilder();
        report.AppendLine("GMM ScreenScraper live media validation");
        report.AppendLine($"Platform: {platformId}");
        report.AppendLine($"Search title: {gameTitle}");
        report.AppendLine($"Filename base: {fileBaseName}");
        report.AppendLine();

        try
        {
            var catalogueTypes = await FetchGameMediaCatalogueAsync(http, credentials);
            Assert.NotEmpty(catalogueTypes);
            report.AppendLine($"Live mediasJeuListe catalogue: {catalogueTypes.Count} media types");
            report.AppendLine("Catalogue types: " + string.Join(", ",
                catalogueTypes.OrderBy(value => value, StringComparer.OrdinalIgnoreCase)));

            var systemId = await client.ResolveSystemIdAsync(platformId, credentials);
            report.AppendLine($"Resolved ScreenScraper system ID: {systemId}");

            var candidates = await client.SearchGamesAsync(credentials, gameTitle, systemId);
            if (candidates.Count == 0 &&
                !gameTitle.Equals(DefaultGameTitle, StringComparison.OrdinalIgnoreCase))
            {
                candidates = await client.SearchGamesAsync(credentials, DefaultGameTitle, systemId);
            }

            var normalizedTarget = NormalizeTitle(gameTitle);
            var matchingCandidates = candidates.Where(candidate =>
                    CandidateNames(candidate).Any(name =>
                        NormalizeTitle(name).Contains(normalizedTarget, StringComparison.Ordinal)))
                .ToArray();
            if (matchingCandidates.Length == 0 &&
                !gameTitle.Equals(DefaultGameTitle, StringComparison.OrdinalIgnoreCase))
            {
                var fallbackTarget = NormalizeTitle(DefaultGameTitle);
                matchingCandidates = candidates.Where(candidate =>
                    CandidateNames(candidate).Any(name =>
                        NormalizeTitle(name).Contains(fallbackTarget, StringComparison.Ordinal)))
                    .ToArray();
            }

            Assert.NotEmpty(matchingCandidates);
            var selected = matchingCandidates[0];
            report.AppendLine($"Selected ScreenScraper game ID: {selected.Id}");
            report.AppendLine($"Selected title: {selected.Name}");

            var detail = await client.GetGameByIdAsync(credentials, selected.Id, systemId);
            Assert.NotNull(detail);
            Assert.Equal(selected.Id, detail!.Id);

            var definitions = ScreenScraperMediaDefinition.All;
            var availableDefinitions = definitions.Where(definition =>
                detail.MediaAssets.Any(asset =>
                    asset.Type.Equals(definition.ApiName, StringComparison.OrdinalIgnoreCase)))
                .ToArray();
            Assert.Contains(availableDefinitions, definition => definition.Key == "image");
            Assert.Contains(availableDefinitions, definition => definition.Key == "video");

            report.AppendLine();
            report.AppendLine("Approved 14-type mapping versus live API catalogue and sample game:");
            foreach (var definition in definitions)
            {
                var inCatalogue = catalogueTypes.Contains(definition.ApiName);
                var inGame = detail.MediaAssets.Any(asset =>
                    asset.Type.Equals(definition.ApiName, StringComparison.OrdinalIgnoreCase));
                var category = SourceProviderCatalog.FindCategory("ScreenScraper", definition.Key);
                report.AppendLine(
                    $"{definition.Key} ({definition.ApiName}) -> {category?.DirectoryName}; " +
                    $"catalogue={(inCatalogue ? "yes" : "not listed")}; sample={(inGame ? "yes" : "no")}");
            }
            var additionalTypes = catalogueTypes.Except(
                definitions.Select(definition => definition.ApiName),
                StringComparer.OrdinalIgnoreCase).OrderBy(value => value, StringComparer.OrdinalIgnoreCase);
            report.AppendLine("Additional API types not adopted by GMM: " +
                string.Join(", ", additionalTypes));

            var platformRoot = Path.Combine(outputRoot!, "GameData", platformId, "ScreenScraper");
            var downloaded = new List<(string Key, string Path, long Size)>();
            var failures = new List<string>();
            foreach (var definition in availableDefinitions)
            {
                var category = SourceProviderCatalog.FindCategory("ScreenScraper", definition.Key);
                Assert.NotNull(category?.DirectoryName);
                var mediaFolder = Path.Combine(platformRoot,
                    category!.DirectoryName!.Split('/', StringSplitOptions.RemoveEmptyEntries));
                var result = await client.DownloadMediaAsync(
                    definition, mediaFolder, fileBaseName, detail.MediaAssets,
                    overwriteExisting: true);
                if (!result.Downloaded)
                {
                    failures.Add($"{definition.Key}: {result.Message}");
                    report.AppendLine($"DOWNLOAD FAILED: {definition.Key}: {result.Message}");
                    continue;
                }

                var fullPath = Path.GetFullPath(result.FilePath);
                var file = new FileInfo(fullPath);
                Assert.True(file.Exists && file.Length > 0, $"Downloaded {definition.Key} file is missing or empty.");
                Assert.True(string.Equals(Path.GetFullPath(mediaFolder), file.DirectoryName,
                    StringComparison.OrdinalIgnoreCase), $"Unexpected media directory for {definition.Key}.");
                Assert.Equal(fileBaseName, Path.GetFileNameWithoutExtension(fullPath));
                if (definition.Kind == ScreenScraperMediaKind.Video)
                    Assert.True(file.Extension.Equals(".mp4", StringComparison.OrdinalIgnoreCase));
                if (definition.Kind == ScreenScraperMediaKind.Manual)
                    Assert.True(file.Extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase));

                downloaded.Add((definition.Key, fullPath, file.Length));
                report.AppendLine(
                    $"DOWNLOADED: {definition.Key} | {Path.GetRelativePath(outputRoot!, fullPath)} | {file.Length} bytes");
            }

            Assert.Empty(failures);
            Assert.Contains(downloaded, item => item.Key == "image");
            Assert.Contains(downloaded, item => item.Key == "video");
            report.AppendLine();
            report.AppendLine($"Downloaded {downloaded.Count} of {availableDefinitions.Length} media types.");
        }
        finally
        {
            var reportPath = Path.Combine(outputRoot!, "media-validation-report.txt");
            await File.WriteAllTextAsync(reportPath, report.ToString(), Encoding.UTF8);
            output.WriteLine(report.ToString());
            if (!preserveOutput && Directory.Exists(outputRoot))
                Directory.Delete(outputRoot!, recursive: true);
        }
    }

    private static async Task<IReadOnlySet<string>> FetchGameMediaCatalogueAsync(
        HttpClient http, IReadOnlyDictionary<string, string> credentials)
    {
        var query = new Dictionary<string, string>
        {
            ["devid"] = credentials["ScreenScraper.DeveloperId"],
            ["devpassword"] = credentials["ScreenScraper.DeveloperPassword"],
            ["softname"] = "GameMetadataManager",
            ["output"] = "json"
        };
        var queryString = string.Join("&", query.Select(pair =>
            Uri.EscapeDataString(pair.Key) + "=" + Uri.EscapeDataString(pair.Value)));
        var uri = new Uri("https://api.screenscraper.fr/api2/mediasJeuListe.php?" + queryString);
        using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(body);

        var responseElement = FindProperty(document.RootElement, "response");
        var medias = FindProperty(responseElement, "medias");
        var entries = medias.ValueKind switch
        {
            JsonValueKind.Array => medias.EnumerateArray().ToArray(),
            JsonValueKind.Object when !string.IsNullOrWhiteSpace(ReadText(medias, "nomcourt")) => [medias],
            JsonValueKind.Object => medias.EnumerateObject()
                .Where(property => property.Value.ValueKind == JsonValueKind.Object)
                .Select(property => property.Value).ToArray(),
            _ => Array.Empty<JsonElement>()
        };
        return entries.Select(entry => ReadText(entry, "nomcourt"))
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static IEnumerable<string> CandidateNames(ScreenScraperGame game) =>
        new[] { game.Name }.Concat(game.AlternateNames ?? []);

    private static string NormalizeTitle(string value) =>
        new(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static string ReadText(JsonElement element, string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object) return "";
        foreach (var property in element.EnumerateObject())
        {
            if (property.Name.Equals(propertyName, StringComparison.OrdinalIgnoreCase))
                return property.Value.ValueKind == JsonValueKind.String
                    ? property.Value.GetString() ?? ""
                    : property.Value.ToString();
        }
        return "";
    }

    private static JsonElement FindProperty(JsonElement element, string propertyName)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (property.Name.Equals(propertyName, StringComparison.OrdinalIgnoreCase))
                    return property.Value;
                var nested = FindProperty(property.Value, propertyName);
                if (nested.ValueKind != JsonValueKind.Undefined) return nested;
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                var nested = FindProperty(item, propertyName);
                if (nested.ValueKind != JsonValueKind.Undefined) return nested;
            }
        }
        return default;
    }
}
