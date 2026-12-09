using Microsoft.Data.Sqlite;\nusing System.IO.Compression;
using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Reads the user's existing LaunchBox metadata database in read-only mode.
/// No LaunchBox installation or network API is required by GMM itself.
/// </summary>
public sealed class LaunchBoxClient : IDisposable
{
    private readonly string _configuredDatabasePath;\n    private string? _resolvedDatabasePath;

    public LaunchBoxClient(AppSettings settings)
    {
        _configuredDatabasePath = settings.ApiCredentials.TryGetValue("LaunchBox.DatabasePath", out var path)
            ? path.Trim() : "";
        if (!string.IsNullOrWhiteSpace(_configuredDatabasePath) && !File.Exists(_configuredDatabasePath))
            throw new FileNotFoundException("指定的 LaunchBox Metadata 数据库文件不存在：" + _configuredDatabasePath);
    }

    public async Task<string> EnsureDatabaseAsync(
        HttpClient http, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(_configuredDatabasePath))
            return _resolvedDatabasePath = Path.GetFullPath(_configuredDatabasePath);
        if (!string.IsNullOrWhiteSpace(_resolvedDatabasePath) && File.Exists(_resolvedDatabasePath))
            return _resolvedDatabasePath;

        var cacheDirectory = Path.Combine(AppPaths.ConfDirectory, "Cache", "LaunchBox");
        Directory.CreateDirectory(cacheDirectory);
        var databasePath = Path.Combine(cacheDirectory, "LaunchBox.Metadata.db");
        if (File.Exists(databasePath) && new FileInfo(databasePath).Length > 0)
            return _resolvedDatabasePath = databasePath;

        var archivePath = Path.Combine(cacheDirectory, "Metadata.download.zip");
        var temporaryDatabasePath = databasePath + ".tmp";
        try
        {
            using var response = await http.GetAsync(
                "https://gamesdb.launchbox-app.com/Metadata.zip",
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength is long length && length > 512L * 1024 * 1024)
                throw new InvalidDataException($"LaunchBox Metadata.zip 体积异常（{length} bytes），已取消下载。");

            await using (var output = new FileStream(archivePath, FileMode.Create, FileAccess.Write,
                FileShare.None, 128 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
            await using (var input = await response.Content.ReadAsStreamAsync(cancellationToken))
                await input.CopyToAsync(output, cancellationToken);

            using (var archive = ZipFile.OpenRead(archivePath))
            {
                var entry = archive.Entries.FirstOrDefault(item =>
                    item.FullName.Equals("Metadata.db", StringComparison.OrdinalIgnoreCase) ||
                    item.FullName.Equals("LaunchBox.Metadata.db", StringComparison.OrdinalIgnoreCase));
                if (entry is null)
                    throw new InvalidDataException("LaunchBox Metadata.zip 中没有 Metadata.db。旧版 Metadata.xml 暂不支持自动导入。");
                if (entry.Length <= 0 || entry.Length > 1024L * 1024 * 1024)
                    throw new InvalidDataException("LaunchBox Metadata.db 文件大小异常。");
                await using var source = entry.Open();
                await using var destination = new FileStream(temporaryDatabasePath, FileMode.Create,
                    FileAccess.Write, FileShare.None, 128 * 1024, FileOptions.Asynchronous);
                await source.CopyToAsync(destination, cancellationToken);
            }

            await using (var validation = new SqliteConnection(
                new SqliteConnectionStringBuilder
                {
                    DataSource = temporaryDatabasePath,
                    Mode = SqliteOpenMode.ReadOnly
                }.ToString()))
            {
                await validation.OpenAsync(cancellationToken);
                await using var command = validation.CreateCommand();
                command.CommandText = "SELECT COUNT(*) FROM Games";
                _ = await command.ExecuteScalarAsync(cancellationToken);
            }

            File.Move(temporaryDatabasePath, databasePath, true);
            return _resolvedDatabasePath = databasePath;
        }
        finally
        {
            if (File.Exists(archivePath)) File.Delete(archivePath);
            if (File.Exists(temporaryDatabasePath)) File.Delete(temporaryDatabasePath);
        }
    }

    public async Task<LaunchBoxGame?> LookupAsync(
        GameMetadata game, HttpClient http, CancellationToken cancellationToken = default)
    {
        var databasePath = await EnsureDatabaseAsync(http, cancellationToken);
        var platform = ResolvePlatformName(game.PlatformId);
        var title = Path.GetFileNameWithoutExtension(
            string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);
        if (string.IsNullOrWhiteSpace(title)) title = game.Name;
        var normalized = Normalize(title);

        await using var connection = new SqliteConnection(
            new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                Mode = SqliteOpenMode.ReadOnly,
                Cache = SqliteCacheMode.Shared
            }.ToString());
        await connection.OpenAsync(cancellationToken);

        LaunchBoxGame? match = null;
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT DatabaseID, Name, Platform, Developer, Publisher, Genres,
                       Overview, ReleaseDate, ReleaseYear, CommunityRating, MaxPlayers
                FROM Games
                WHERE Platform = $platform COLLATE NOCASE
                  AND (Name = $title COLLATE NOCASE OR CompareName = $normalized COLLATE NOCASE)
                LIMIT 1
                """;
            command.Parameters.AddWithValue("$platform", platform);
            command.Parameters.AddWithValue("$title", title);
            command.Parameters.AddWithValue("$normalized", normalized);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
                match = ReadGame(reader);
        }

        if (match is null)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT g.DatabaseID, g.Name, g.Platform, g.Developer, g.Publisher, g.Genres,
                       g.Overview, g.ReleaseDate, g.ReleaseYear, g.CommunityRating, g.MaxPlayers
                FROM Games g
                JOIN GameAlternateTitles a ON a.DatabaseID = g.DatabaseID
                WHERE g.Platform = $platform COLLATE NOCASE
                  AND a.AlternateName = $title COLLATE NOCASE
                LIMIT 1
                """;
            command.Parameters.AddWithValue("$platform", platform);
            command.Parameters.AddWithValue("$title", title);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
                match = ReadGame(reader);
        }

        if (match is null) return null;

        var media = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT FileName, Type FROM GameImages
                WHERE DatabaseId = $id
                ORDER BY CASE WHEN Region IN ('North America', 'World', 'United States') THEN 0 ELSE 1 END
                """;
            command.Parameters.AddWithValue("$id", match.Id);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var fileName = reader.IsDBNull(0) ? "" : reader.GetString(0);
                var type = reader.IsDBNull(1) ? "" : reader.GetString(1);
                if (string.IsNullOrWhiteSpace(fileName)) continue;
                var category = MapImageType(type);
                if (category is null || media.ContainsKey(category)) continue;
                media[category] = "https://images.launchbox-app.com/" + Uri.EscapeDataString(fileName);
            }
        }

        return match with { MediaUrls = media };
    }

    private static LaunchBoxGame ReadGame(SqliteDataReader reader)
    {
        string S(int index) => reader.IsDBNull(index) ? "" : Convert.ToString(reader.GetValue(index),
            System.Globalization.CultureInfo.InvariantCulture) ?? "";
        var year = S(8);
        var date = S(7);
        if (string.IsNullOrWhiteSpace(date) && !string.IsNullOrWhiteSpace(year))
            date = year;
        var rating = S(9);
        if (double.TryParse(rating, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var score))
            rating = (score / 5d).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        return new LaunchBoxGame(S(0), S(1), S(2), S(3), S(4), S(5), S(6), date, S(10),
            rating, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
    }

    private static string ResolvePlatformName(string platformId)
    {
        var platform = PlatformDefinition.All.FirstOrDefault(p =>
            p.Id.Equals(platformId, StringComparison.OrdinalIgnoreCase));
        return platformId.ToLowerInvariant() switch
        {
            "nes" => "Nintendo Entertainment System",
            "snes" => "Super Nintendo Entertainment System",
            "n64" => "Nintendo 64",
            "gc" => "Nintendo GameCube",
            "wii" => "Nintendo Wii",
            "wiiu" => "Nintendo Wii U",
            "switch" => "Nintendo Switch",
            "psx" => "Sony PlayStation",
            "ps2" => "Sony PlayStation 2",
            "ps3" => "Sony PlayStation 3",
            "ps4" => "Sony PlayStation 4",
            "megadrive" => "Sega Genesis",
            "mastersystem" => "Sega Master System",
            "pcengine" => "TurboGrafx-16",
            _ => platform?.DisplayName ?? platformId
        };
    }

    private static string Normalize(string value) =>
        new(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    public void Dispose() { }

    private static string? MapImageType(string type) => type.ToLowerInvariant() switch
    {
        "box - front" or "box front" or "box - 3d" => "image",
        "screenshot - gameplay" or "screenshot - game select" => "screenshot",
        "title screenshot" or "screenshot - title" => "titlescreen",
        "clear logo" => "wheel",
        "fanart - background" or "background" => "fanart",
        "banner" => "marquee",
        _ => null
    };
}

public sealed record LaunchBoxGame(
    string Id, string Name, string Platform, string Developer, string Publisher,
    string Genre, string Description, string ReleaseDate, string Players, string Rating,
    IReadOnlyDictionary<string, string> MediaUrls);
