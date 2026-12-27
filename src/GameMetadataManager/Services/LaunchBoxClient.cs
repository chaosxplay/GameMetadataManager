using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using System.Xml;
using System.Xml.Linq;
using System.IO.Compression;
using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Reads the user's existing LaunchBox metadata database in read-only mode.
/// No LaunchBox installation or network API is required by GMM itself.
/// </summary>
public sealed class LaunchBoxClient : IDisposable
{
    private readonly AppSettings _settings;
    private readonly string _configuredDatabasePath;
    private string? _resolvedDatabasePath;
    private static readonly SemaphoreSlim DatabaseInitializationGate = new(1, 1);

    public LaunchBoxClient(AppSettings settings)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _configuredDatabasePath = settings.ApiCredentials.TryGetValue("LaunchBox.DatabasePath", out var path)
            ? path.Trim() : "";
        if (!string.IsNullOrWhiteSpace(_configuredDatabasePath) && !File.Exists(_configuredDatabasePath))
            throw new FileNotFoundException(GameMetadataManager.UiText.Get("LaunchBoxClient_Message_001") + _configuredDatabasePath);
    }

    public async Task<string> EnsureDatabaseAsync(
        HttpClient http, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(_configuredDatabasePath))
            return _resolvedDatabasePath = Path.GetFullPath(_configuredDatabasePath);

        await DatabaseInitializationGate.WaitAsync(cancellationToken);
        try
        {
            var cacheDirectory = Path.Combine(AppPaths.ConfDirectory, "Cache", "LaunchBox");
            Directory.CreateDirectory(cacheDirectory);
            // A file-system lock also protects the shared cache when two GMM
            // processes are started at the same time.
            using var processLock = await AcquireCacheLockAsync(
                Path.Combine(cacheDirectory, "LaunchBox.Metadata.lock"), cancellationToken);
            return await EnsureCachedDatabaseAsync(http, cancellationToken);
        }
        finally
        {
            DatabaseInitializationGate.Release();
        }
    }

    private async Task<string> EnsureCachedDatabaseAsync(
        HttpClient http, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(_resolvedDatabasePath) && File.Exists(_resolvedDatabasePath))
            return _resolvedDatabasePath;

        var cacheDirectory = Path.Combine(AppPaths.ConfDirectory, "Cache", "LaunchBox");
        Directory.CreateDirectory(cacheDirectory);
        var archivePath = Path.Combine(cacheDirectory, "Metadata.zip");

        // Refresh the source archive weekly so community database updates are
        // not hidden indefinitely behind a valid but stale local SQLite index.
        var archiveIsStale = !File.Exists(archivePath) ||
            new FileInfo(archivePath).Length == 0 ||
            File.GetLastWriteTimeUtc(archivePath) < DateTime.UtcNow.AddDays(-7);
        if (archiveIsStale)
        {
            using var response = await http.GetAsync(
                "https://gamesdb.launchbox-app.com/Metadata.zip",
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength is long length && length > 512L * 1024 * 1024)
                throw new InvalidDataException(GameMetadataManager.UiText.Format("LaunchBoxClient_Message_002", length));

            var partialArchive = archivePath + ".download";
            try
            {
                await using (var output = new FileStream(partialArchive, FileMode.Create, FileAccess.Write,
                    FileShare.None, 128 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
                await using (var input = await response.Content.ReadAsStreamAsync(cancellationToken))
                    await input.CopyToAsync(output, cancellationToken);
                File.Move(partialArchive, archivePath, true);
            }
            finally
            {
                if (File.Exists(partialArchive)) File.Delete(partialArchive);
            }
        }

        // Reuse only an index built from the current archive. Published databases
        // remain immutable because SQLite readers and Windows scanners may hold them.
        var archiveTimestamp = File.GetLastWriteTimeUtc(archivePath);
        var cachedDatabases = Directory.GetFiles(cacheDirectory, "LaunchBox.Metadata.v2.*.db")
            .Where(path => File.GetLastWriteTimeUtc(path) >= archiveTimestamp)
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .ToList();
        foreach (var candidate in cachedDatabases)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await ValidateDatabaseAsync(candidate, cancellationToken);
                return _resolvedDatabasePath = candidate;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                // Leave invalid/locked candidates untouched. A new immutable
                // database can be published alongside them without deleting them.
                System.Diagnostics.Debug.WriteLine(
                    $"Ignoring invalid LaunchBox cache '{candidate}': {ex}");
            }
        }

        // Each build uses a unique staging file and a unique final filename.
        // File.Move is therefore a same-directory move to a destination that
        // does not already exist; no overwrite/delete race is required.
        var cacheId = Guid.NewGuid().ToString("N");
        var temporaryDatabasePath = Path.Combine(cacheDirectory,
            $"LaunchBox.Metadata.v2.{cacheId}.tmp");
        var publishedDatabasePath = Path.Combine(cacheDirectory,
            $"LaunchBox.Metadata.v2.{cacheId}.db");

        try
        {
            using var archive = ZipFile.OpenRead(archivePath);
            var metadataEntry = archive.Entries.FirstOrDefault(item =>
                Path.GetFileName(item.FullName).Equals("Metadata.xml", StringComparison.OrdinalIgnoreCase));
            if (metadataEntry is null)
                throw new InvalidDataException(GameMetadataManager.UiText.Get("LaunchBoxClient_Message_003"));
            if (metadataEntry.Length <= 0 || metadataEntry.Length > 2L * 1024 * 1024 * 1024)
                throw new InvalidDataException(GameMetadataManager.UiText.Get("Legacy_0827"));

            await CreateDatabaseFromXmlAsync(metadataEntry, temporaryDatabasePath, cancellationToken);
            await ValidateDatabaseAsync(temporaryDatabasePath, cancellationToken);

            // Destination is deliberately new and unique: do not overwrite a
            // potentially open LaunchBox.Metadata.db file.
            File.Move(temporaryDatabasePath, publishedDatabasePath);
            return _resolvedDatabasePath = publishedDatabasePath;
        }
        finally
        {
            TryDeleteTemporaryFile(temporaryDatabasePath);
        }
    }

    private static void TryDeleteTemporaryFile(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static async Task<FileStream> AcquireCacheLockAsync(
        string lockPath, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                return new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite,
                    FileShare.None, 1, FileOptions.Asynchronous);
            }
            catch (IOException) when (DateTime.UtcNow < deadline)
            {
                await Task.Delay(250, cancellationToken);
            }
        }
    }

    private static async Task CreateDatabaseFromXmlAsync(
        ZipArchiveEntry metadataEntry, string databasePath, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(
            new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                // SQLite pooling can keep the database file handle alive after
                // Dispose(). The staging database must be fully released before
                // Windows can rename it to its published cache filename.
                Pooling = false
            }.ToString());
        await connection.OpenAsync(cancellationToken);
        await using (var schema = connection.CreateCommand())
        {
            schema.CommandText = """
                PRAGMA journal_mode=OFF;
                PRAGMA synchronous=OFF;
                CREATE TABLE Games (
                    DatabaseID TEXT PRIMARY KEY, Name TEXT, Platform TEXT, Developer TEXT,
                    Publisher TEXT, Genres TEXT, Overview TEXT, ReleaseDate TEXT,
                    ReleaseYear TEXT, CommunityRating TEXT, MaxPlayers TEXT, CompareName TEXT
                );
                CREATE TABLE GameAlternateTitles (DatabaseID TEXT, AlternateName TEXT, Region TEXT, CompareName TEXT);
                CREATE TABLE GameImages (DatabaseID TEXT, FileName TEXT, Type TEXT, Region TEXT);
                CREATE INDEX IX_Games_Platform_Name ON Games(Platform, Name);
                CREATE INDEX IX_Games_CompareName ON Games(Platform, CompareName);
                CREATE INDEX IX_AlternateTitles_Name ON GameAlternateTitles(AlternateName COLLATE NOCASE);
                CREATE INDEX IX_AlternateTitles_CompareName ON GameAlternateTitles(CompareName);
                CREATE INDEX IX_GameImages_Id ON GameImages(DatabaseID);
                """;
            await schema.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var gameCommand = connection.CreateCommand();
        gameCommand.Transaction = (SqliteTransaction)transaction;
        gameCommand.CommandText = """
            INSERT OR REPLACE INTO Games
            (DatabaseID, Name, Platform, Developer, Publisher, Genres, Overview,
             ReleaseDate, ReleaseYear, CommunityRating, MaxPlayers, CompareName)
            VALUES ($id,$name,$platform,$developer,$publisher,$genres,$overview,
                    $releaseDate,$releaseYear,$rating,$players,$compareName)
            """;
        foreach (var parameter in new[] { "$id", "$name", "$platform", "$developer", "$publisher",
                     "$genres", "$overview", "$releaseDate", "$releaseYear", "$rating", "$players", "$compareName" })
            gameCommand.Parameters.Add(new SqliteParameter(parameter, ""));
        await using var alternateCommand = connection.CreateCommand();
        alternateCommand.Transaction = (SqliteTransaction)transaction;
        alternateCommand.CommandText = "INSERT INTO GameAlternateTitles(DatabaseID, AlternateName, Region, CompareName) VALUES ($id,$name,$region,$compareName)";
        alternateCommand.Parameters.AddWithValue("$id", "");
        alternateCommand.Parameters.AddWithValue("$name", "");
        alternateCommand.Parameters.AddWithValue("$region", "");
        alternateCommand.Parameters.AddWithValue("$compareName", "");
        await using var imageCommand = connection.CreateCommand();
        imageCommand.Transaction = (SqliteTransaction)transaction;
        imageCommand.CommandText = "INSERT INTO GameImages(DatabaseID, FileName, Type, Region) VALUES ($id,$file,$type,$region)";
        imageCommand.Parameters.AddWithValue("$id", "");
        imageCommand.Parameters.AddWithValue("$file", "");
        imageCommand.Parameters.AddWithValue("$type", "");
        imageCommand.Parameters.AddWithValue("$region", "");

        await using var xmlStream = metadataEntry.Open();
        using var reader = XmlReader.Create(xmlStream, new XmlReaderSettings
        {
            Async = true, DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
            IgnoreComments = true, IgnoreWhitespace = true, MaxCharactersInDocument = 4L * 1024 * 1024 * 1024
        });
        long games = 0;
        while (await reader.ReadAsync())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (reader.NodeType != XmlNodeType.Element) continue;
            var elementName = reader.LocalName;
            if (elementName is not ("Game" or "GameAlternateName" or "GameImage")) continue;
            using var subtree = reader.ReadSubtree();
            var element = XElement.Load(subtree, LoadOptions.None);
            string Value(string name) => element.DescendantsAndSelf()
                .FirstOrDefault(node => node.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase))?.Value.Trim() ?? "";
            if (elementName == "Game")
            {
                var id = Value("DatabaseID");
                var name = Value("Name");
                if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name)) continue;
                var values = new[]
                {
                    id, name, FirstNonEmpty(Value("Platform"), Value("DatabaseName")),
                    Value("Developer"), Value("Publisher"), Value("Genres"), FirstNonEmpty(Value("Overview"), Value("Notes")),
                    Value("ReleaseDate"), Value("ReleaseYear"), FirstNonEmpty(Value("CommunityStarRating"), Value("CommunityRating")),
                    Value("MaxPlayers"), GameNameMatcher.NormalizeTitle(name)
                };
                for (var i = 0; i < values.Length; i++) gameCommand.Parameters[i].Value = values[i];
                await gameCommand.ExecuteNonQueryAsync(cancellationToken);
                games++;
            }
            else if (elementName == "GameAlternateName")
            {
                var id = Value("DatabaseID");
                var name = FirstNonEmpty(Value("AlternateName"), Value("Name"));
                if (id.Length == 0 || name.Length == 0) continue;
                alternateCommand.Parameters["$id"].Value = id;
                alternateCommand.Parameters["$name"].Value = name;
                alternateCommand.Parameters["$region"].Value = Value("Region");
                alternateCommand.Parameters["$compareName"].Value = GameNameMatcher.NormalizeTitle(name);
                await alternateCommand.ExecuteNonQueryAsync(cancellationToken);
            }
            else
            {
                var id = Value("DatabaseID");
                var file = Value("FileName");
                if (id.Length == 0 || file.Length == 0) continue;
                imageCommand.Parameters["$id"].Value = id;
                imageCommand.Parameters["$file"].Value = file;
                imageCommand.Parameters["$type"].Value = Value("Type");
                imageCommand.Parameters["$region"].Value = Value("Region");
                await imageCommand.ExecuteNonQueryAsync(cancellationToken);
            }
            // ReadSubtree leaves the outer reader on this element's end tag;
            // the next ReadAsync advances to the next sibling without skipping it.
        }
        if (games == 0)
            throw new InvalidDataException(GameMetadataManager.UiText.Get("Legacy_0828"));
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task ValidateDatabaseAsync(string path, CancellationToken cancellationToken)
    {
        await using var validation = new SqliteConnection(
            new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Mode = SqliteOpenMode.ReadOnly,
                // Do not return a handle to the SQLite pool: this file is moved
                // immediately after validation, and Windows may reject a move
                // while a pooled connection still holds it open.
                Pooling = false
            }.ToString());
        await validation.OpenAsync(cancellationToken);
        await using var command = validation.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM Games";
        var count = Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken),
            System.Globalization.CultureInfo.InvariantCulture);
        if (count <= 0) throw new InvalidDataException(GameMetadataManager.UiText.Get("LaunchBoxClient_Message_004"));
    }

    private static string FirstNonEmpty(params string[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? "";

    public async Task<LaunchBoxGame?> LookupAsync(
        GameMetadata game, HttpClient http, CancellationToken cancellationToken = default,
        string? searchTitleOverride = null)
    {
        if (!string.IsNullOrWhiteSpace(searchTitleOverride))
            return await LookupByTitleAsync(game, http, cancellationToken, searchTitleOverride);

        // The archive filename is the authoritative game title. Only if that
        // lookup fails do we try the single contained ROM filename as fallback.
        var outerTitle = Path.GetFileNameWithoutExtension(
            string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);
        if (string.IsNullOrWhiteSpace(outerTitle)) outerTitle = game.Name;
        var match = await LookupByTitleAsync(game, http, cancellationToken, outerTitle);
        if (match is not null) return match;

        var innerFileName = RomArchiveSupport.GetSingleRomEntryFileName(game.RomPath);
        if (string.IsNullOrWhiteSpace(innerFileName)) return null;
        var innerTitle = Path.GetFileNameWithoutExtension(innerFileName);
        if (string.IsNullOrWhiteSpace(innerTitle) ||
            GameNameMatcher.NormalizeTitle(innerTitle).Equals(
                GameNameMatcher.NormalizeTitle(outerTitle), StringComparison.Ordinal))
            return null;
        return await LookupByTitleAsync(game, http, cancellationToken, innerTitle);
    }

    /// <summary>Loads a previously selected LaunchBox record by its stable DatabaseID.</summary>
    public async Task<LaunchBoxGame?> LookupByIdAsync(
        GameMetadata game, string databaseId, HttpClient http,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
        ArgumentNullException.ThrowIfNull(http);

        var databasePath = await EnsureDatabaseAsync(http, cancellationToken);
        await using var connection = new SqliteConnection(
            new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                Mode = SqliteOpenMode.ReadOnly,
                Cache = SqliteCacheMode.Shared
            }.ToString());
        await connection.OpenAsync(cancellationToken);

        LaunchBoxGame? selected;
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT DatabaseID, Name, Platform, Developer, Publisher, Genres,
                       Overview, ReleaseDate, ReleaseYear, CommunityRating, MaxPlayers
                FROM Games
                WHERE DatabaseID = $id
                """;
            command.Parameters.AddWithValue("$id", databaseId.Trim());
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            selected = await reader.ReadAsync(cancellationToken) ? ReadGame(reader) : null;
        }
        if (selected is null) return null;

        var rankedMedia = new Dictionary<string, (int Rank, string Url)>(StringComparer.OrdinalIgnoreCase);
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT FileName, Type, Region FROM GameImages
                WHERE DatabaseId = $id
                """;
            command.Parameters.AddWithValue("$id", selected.Id);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var fileName = reader.IsDBNull(0) ? "" : reader.GetString(0);
                var type = reader.IsDBNull(1) ? "" : reader.GetString(1);
                var region = reader.IsDBNull(2) ? "" : reader.GetString(2);
                if (string.IsNullOrWhiteSpace(fileName)) continue;
                var category = MapImageType(type);
                if (category is null) continue;
                var rank = RegionVersionPriority.GetRank(_settings, "LaunchBox", region);
                if (rankedMedia.TryGetValue(category, out var current) && current.Rank <= rank) continue;
                rankedMedia[category] = (rank,
                    "https://images.launchbox-app.com/" + Uri.EscapeDataString(fileName));
            }
        }

        var media = rankedMedia.ToDictionary(item => item.Key, item => item.Value.Url,
            StringComparer.OrdinalIgnoreCase);
        return selected with
        {
            MediaUrls = media,
            MatchMethod = GameMetadataManager.UiText.Get("Legacy_0829"),
            MatchedTitle = selected.Name,
            MatchScore = 1d,
            RunnerUpScore = 0d
        };
    }

    private async Task<LaunchBoxGame?> LookupByTitleAsync(
        GameMetadata game, HttpClient http, CancellationToken cancellationToken,
        string? searchTitleOverride)
    {
        var databasePath = await EnsureDatabaseAsync(http, cancellationToken);
        var platformDefinition = PlatformDefinition.All.FirstOrDefault(item =>
            item.Id.Equals(game.PlatformId, StringComparison.OrdinalIgnoreCase));
        var platform = ProviderPlatformMappings.GetLaunchBoxName(
            game.PlatformId, platformDefinition?.DisplayName ?? game.PlatformId);
        var title = !string.IsNullOrWhiteSpace(searchTitleOverride)
            ? searchTitleOverride.Trim()
            : Path.GetFileNameWithoutExtension(
                string.IsNullOrWhiteSpace(game.FileName) ? game.RomPath : game.FileName);
        if (string.IsNullOrWhiteSpace(title)) title = game.Name;

        var titleCandidates = GameNameMatcher.BuildTitleCandidates(title);
        // Japanese romanizations may use macrons (taiyō) while ROM sets
        // often spell the same long vowel as "you". Try short leading title
        // phrases as well, for filenames that append a descriptive subtitle.
        var aliasCandidates = titleCandidates.SelectMany(candidate =>
        {
            var words = Regex.Split(GameNameMatcher.CleanTitle(candidate), @"\s+")
                .Where(word => word.Length > 0).ToArray();
            var max = Math.Min(4, words.Length);
            return Enumerable.Range(2, Math.Max(0, max - 1))
                .Select(count => string.Join(" ", words.Take(count)));
        });
        // Only complete ROM-title variants may match a canonical game name.
        // Short leading phrases are useful for alternate-title lookup, but must
        // never turn "CT Special Forces 3: Bioterror" into the first game
        // "CT Special Forces" through a false exact main-title match.
        var normalizedCandidates = titleCandidates
            .Select(GameNameMatcher.NormalizeTitle)
            .Where(value => value.Length >= 2)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var alternateNormalizedCandidates = titleCandidates.Concat(aliasCandidates)
            .Select(GameNameMatcher.NormalizeTitle)
            .Where(value => value.Length >= 2)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var searchPrefixes = GameNameMatcher.BuildTokenPrefixes(titleCandidates);
        var aliasPrefixes = searchPrefixes;

        await using var connection = new SqliteConnection(
            new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                Mode = SqliteOpenMode.ReadOnly,
                Cache = SqliteCacheMode.Shared
            }.ToString());
        await connection.OpenAsync(cancellationToken);

        // Resolve the canonical GMM platform against the actual LaunchBox
        // database catalogue. ES-DE directory names and full names are
        // aliases only; ambiguous aliases are never used to pick a platform.
        var platformAliases = ProviderPlatformMappings.GetAliases(
                "LaunchBox", game.PlatformId, platformDefinition?.DisplayName ?? game.PlatformId)
            .Append(platform)
            .Select(ProviderPlatformMappings.NormalizeName)
            .Where(value => value.Length > 0)
            .ToHashSet(StringComparer.Ordinal);
        var availablePlatformNames = new List<string>();
        await using (var platformCommand = connection.CreateCommand())
        {
            platformCommand.CommandText = "SELECT DISTINCT Platform FROM Games WHERE Platform IS NOT NULL AND Platform <> ''";
            await using var platformReader = await platformCommand.ExecuteReaderAsync(cancellationToken);
            while (await platformReader.ReadAsync(cancellationToken))
            {
                if (!platformReader.IsDBNull(0))
                    availablePlatformNames.Add(platformReader.GetString(0));
            }
        }
        var matchingPlatformNames = availablePlatformNames
            .Where(name => platformAliases.Contains(ProviderPlatformMappings.NormalizeName(name)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (matchingPlatformNames.Length == 1)
        {
            platform = matchingPlatformNames[0];
        }
        else if (matchingPlatformNames.Length > 1)
        {
            var preferredName = matchingPlatformNames.FirstOrDefault(name =>
                name.Equals(ProviderPlatformMappings.GetLaunchBoxName(
                    game.PlatformId, platformDefinition?.DisplayName ?? game.PlatformId),
                    StringComparison.OrdinalIgnoreCase));
            if (preferredName is not null) platform = preferredName;
        }

        LaunchBoxGame? match = null;
        var matchMethod = "";
        var matchedTitle = "";
        var matchScore = 0d;
        var runnerUpScore = 0d;
        // 1. Exact canonical title lookup, including every safe normalized
        // candidate generated from the ROM name.
        if (normalizedCandidates.Length > 0)
        {
            await using var command = connection.CreateCommand();
            var placeholders = BuildParameterList("$name", normalizedCandidates.Length);
            command.CommandText = $"""
                SELECT DatabaseID, Name, Platform, Developer, Publisher, Genres,
                       Overview, ReleaseDate, ReleaseYear, CommunityRating, MaxPlayers
                FROM Games
                WHERE Platform = $platform COLLATE NOCASE
                  AND (Name = $title COLLATE NOCASE OR CompareName IN ({placeholders}))
                
                """;
            command.Parameters.AddWithValue("$platform", platform);
            command.Parameters.AddWithValue("$title", title);
            AddParameters(command, "$name", normalizedCandidates);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var candidate = ReadGame(reader);
                if (!GameNameMatcher.HasCompatibleSequelMarkers(title, candidate.Name))
                    continue;
                match = candidate;
                matchMethod = GameMetadataManager.UiText.Get("Legacy_0829");
                matchedTitle = match.Name;
                matchScore = 1d;
                break;
            }
        }

        // 2. Exact alternate-title lookup. Region and language suffixes are
        // retained as the first candidate and then progressively removed.
        if (match is null && titleCandidates.Count > 0)
        {
            await using var command = connection.CreateCommand();
            var placeholders = BuildParameterList("$alias", alternateNormalizedCandidates.Length);
            command.CommandText = $"""
                SELECT g.DatabaseID, g.Name, g.Platform, g.Developer, g.Publisher, g.Genres,
                       g.Overview, g.ReleaseDate, g.ReleaseYear, g.CommunityRating, g.MaxPlayers,
                       a.AlternateName
                FROM Games g
                JOIN GameAlternateTitles a ON a.DatabaseID = g.DatabaseID
                WHERE g.Platform = $platform COLLATE NOCASE
                  AND a.CompareName IN ({placeholders})
                ORDER BY CASE WHEN a.Region IN ('North America', 'World', 'United States') THEN 0 ELSE 1 END
                
                """;
            command.Parameters.AddWithValue("$platform", platform);
            AddParameters(command, "$alias", alternateNormalizedCandidates);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var candidate = ReadGame(reader);
                if (!GameNameMatcher.HasCompatibleSequelMarkers(title, candidate.Name))
                    continue;
                match = candidate;
                matchMethod = GameMetadataManager.UiText.Get("Legacy_0830");
                matchedTitle = reader.IsDBNull(11) ? "" : reader.GetString(11);
                matchScore = 1d;
                break;
            }
        }

        // 3. Retry canonical names across platforms only after the strict
        // platform lookup failed; requested-platform records retain priority.
        if (match is null && normalizedCandidates.Length > 0)
        {
            await using var command = connection.CreateCommand();
            var placeholders = BuildParameterList("$name", normalizedCandidates.Length);
            command.CommandText = $"""
                SELECT DatabaseID, Name, Platform, Developer, Publisher, Genres,
                       Overview, ReleaseDate, ReleaseYear, CommunityRating, MaxPlayers
                FROM Games
                WHERE Name = $title COLLATE NOCASE OR CompareName IN ({placeholders})
                ORDER BY CASE WHEN Platform = $platform COLLATE NOCASE THEN 0 ELSE 1 END
                
                """;
            command.Parameters.AddWithValue("$title", title);
            command.Parameters.AddWithValue("$platform", platform);
            AddParameters(command, "$name", normalizedCandidates);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var candidate = ReadGame(reader);
                if (!GameNameMatcher.HasCompatibleSequelMarkers(title, candidate.Name))
                    continue;
                match = candidate;
                matchMethod = GameMetadataManager.UiText.Get("Legacy_0831");
                matchedTitle = match.Name;
                matchScore = 1d;
                break;
            }
        }

        // 4. Retry alternate titles across platforms, preferring the requested
        // platform if the same alias exists on more than one system.
        if (match is null && titleCandidates.Count > 0)
        {
            await using var command = connection.CreateCommand();
            var placeholders = BuildParameterList("$alias", alternateNormalizedCandidates.Length);
            command.CommandText = $"""
                SELECT g.DatabaseID, g.Name, g.Platform, g.Developer, g.Publisher, g.Genres,
                       g.Overview, g.ReleaseDate, g.ReleaseYear, g.CommunityRating, g.MaxPlayers,
                       a.AlternateName
                FROM Games g
                JOIN GameAlternateTitles a ON a.DatabaseID = g.DatabaseID
                WHERE a.CompareName IN ({placeholders})
                ORDER BY CASE WHEN g.Platform = $platform COLLATE NOCASE THEN 0 ELSE 1 END,
                         CASE WHEN a.Region IN ('North America', 'World', 'United States') THEN 0 ELSE 1 END
                
                """;
            command.Parameters.AddWithValue("$platform", platform);
            AddParameters(command, "$alias", alternateNormalizedCandidates);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var candidate = ReadGame(reader);
                if (!GameNameMatcher.HasCompatibleSequelMarkers(title, candidate.Name))
                    continue;
                match = candidate;
                matchMethod = GameMetadataManager.UiText.Get("Legacy_0832");
                matchedTitle = reader.IsDBNull(11) ? "" : reader.GetString(11);
                matchScore = 1d;
                break;
            }
        }
        // 5. Last-resort fuzzy matching searches both canonical names and
        // alternate titles. Results are grouped by DatabaseID so multiple
        // aliases for one game cannot make the runner-up margin misleading.
        if (match is null && (searchPrefixes.Count > 0 || aliasPrefixes.Count > 0))
        {
            var fuzzyMatches = new Dictionary<string, (LaunchBoxGame Game, HashSet<string> Titles)>(
                StringComparer.OrdinalIgnoreCase);

            if (searchPrefixes.Count > 0)
            {
                await using var command = connection.CreateCommand();
                command.CommandText = $"""
                    SELECT DatabaseID, Name, Platform, Developer, Publisher, Genres,
                           Overview, ReleaseDate, ReleaseYear, CommunityRating, MaxPlayers
                    FROM Games
                    WHERE Platform = $platform COLLATE NOCASE
                      AND ({string.Join(" OR ", searchPrefixes.Select((_, i) => $"CompareName LIKE $pattern{i}"))})
                    LIMIT 1000
                    """;
                command.Parameters.AddWithValue("$platform", platform);
                for (var i = 0; i < searchPrefixes.Count; i++)
                    command.Parameters.AddWithValue($"$pattern{i}", "%" + searchPrefixes[i] + "%");
                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    var candidate = ReadGame(reader);
                    if (!fuzzyMatches.TryGetValue(candidate.Id, out var entry))
                        entry = (candidate, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                    entry.Titles.Add(candidate.Name);
                    fuzzyMatches[candidate.Id] = entry;
                }
            }

            if (aliasPrefixes.Count > 0)
            {
                await using var command = connection.CreateCommand();
                command.CommandText = $"""
                    SELECT g.DatabaseID, g.Name, g.Platform, g.Developer, g.Publisher, g.Genres,
                           g.Overview, g.ReleaseDate, g.ReleaseYear, g.CommunityRating, g.MaxPlayers,
                           a.AlternateName
                    FROM Games g
                    JOIN GameAlternateTitles a ON a.DatabaseID = g.DatabaseID
                    WHERE g.Platform = $platform COLLATE NOCASE
                      AND ({string.Join(" OR ", aliasPrefixes.Select((_, i) => $"a.AlternateName LIKE $aliasPattern{i} COLLATE NOCASE"))})
                    LIMIT 2000
                    """;
                command.Parameters.AddWithValue("$platform", platform);
                for (var i = 0; i < aliasPrefixes.Count; i++)
                    command.Parameters.AddWithValue($"$aliasPattern{i}", "%" + aliasPrefixes[i] + "%");
                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    var candidate = ReadGame(reader);
                    if (!fuzzyMatches.TryGetValue(candidate.Id, out var entry))
                        entry = (candidate, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                    entry.Titles.Add(candidate.Name);
                    if (!reader.IsDBNull(11))
                    {
                        var alias = reader.GetString(11);
                        if (!string.IsNullOrWhiteSpace(alias)) entry.Titles.Add(alias);
                    }
                    fuzzyMatches[candidate.Id] = entry;
                }
            }

            var ranked = fuzzyMatches.Values
                .Select(item =>
                {
                    var bestTitle = item.Titles
                        .Select(candidateTitle => (Title: candidateTitle,
                            Score: GameNameMatcher.ScoreBest(titleCandidates, [candidateTitle])))
                        .OrderByDescending(candidate => candidate.Score)
                        .FirstOrDefault();
                    return (item.Game, bestTitle.Title, bestTitle.Score);
                })
                .OrderByDescending(item => item.Score)
                .ToArray();
            if (ranked.Length > 0 && ranked[0].Score >= 0.82 &&
                (ranked.Length == 1 || ranked[0].Score - ranked[1].Score >= 0.08))
            {
                match = ranked[0].Game;
                matchMethod = GameMetadataManager.UiText.Get("Legacy_0833");
                matchedTitle = ranked[0].Title ?? "";
                matchScore = ranked[0].Score;
                runnerUpScore = ranked.Length > 1 ? ranked[1].Score : 0d;
            }
        }

        if (match is null) return null;

        var rankedMedia = new Dictionary<string, (int Rank, string Url)>(StringComparer.OrdinalIgnoreCase);
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT FileName, Type, Region FROM GameImages
                WHERE DatabaseId = $id
                """;
            command.Parameters.AddWithValue("$id", match.Id);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var fileName = reader.IsDBNull(0) ? "" : reader.GetString(0);
                var type = reader.IsDBNull(1) ? "" : reader.GetString(1);
                var region = reader.IsDBNull(2) ? "" : reader.GetString(2);
                if (string.IsNullOrWhiteSpace(fileName)) continue;
                var category = MapImageType(type);
                if (category is null) continue;
                var rank = RegionVersionPriority.GetRank(_settings, "LaunchBox", region);
                if (rankedMedia.TryGetValue(category, out var current) && current.Rank <= rank) continue;
                rankedMedia[category] = (rank,
                    "https://images.launchbox-app.com/" + Uri.EscapeDataString(fileName));
            }
        }
        var media = rankedMedia.ToDictionary(item => item.Key, item => item.Value.Url,
            StringComparer.OrdinalIgnoreCase);

        return match with { MediaUrls = media, MatchMethod = matchMethod, MatchedTitle = matchedTitle, MatchScore = matchScore, RunnerUpScore = runnerUpScore };
    }

    private static string BuildParameterList(string prefix, int count) =>
        string.Join(", ", Enumerable.Range(0, count).Select(index => $"{prefix}{index}"));

    private static void AddParameters(
        SqliteCommand command, string prefix, IReadOnlyList<string> values)
    {
        for (var i = 0; i < values.Count; i++)
            command.Parameters.AddWithValue($"{prefix}{i}", values[i]);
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

    private static string RemoveTrailingParenthetical(string value)
    {
        var trimmed = value.Trim();
        var opening = trimmed.LastIndexOf('(');
        if (opening > 0 && trimmed.EndsWith(')'))
            return trimmed[..opening].TrimEnd();
        return trimmed;
    }

    public void Dispose() { }

    private static string? MapImageType(string type) => type.ToLowerInvariant() switch
    {
        "box - front" or "box front" => "image",
        "box - 3d" or "box 3d" => "box3d",
        "cart - front" or "cart - 3d" or "cart front" or "cart 3d" or "disc" => "physicalmedia",
        "screenshot - gameplay" or "screenshot - game select" => "screenshot",
        "title screenshot" or "screenshot - title" => "titlescreen",
        "clear logo" => "wheel",
        "arcade - marquee" => "marquee",
        "banner" => "banner",
        "fanart - background" or "background" => "fanart",
        _ => null
    };
}

public sealed record LaunchBoxGame(
    string Id, string Name, string Platform, string Developer, string Publisher,
    string Genre, string Description, string ReleaseDate, string Players, string Rating,
    IReadOnlyDictionary<string, string> MediaUrls,
    string MatchMethod = "", string MatchedTitle = "", double MatchScore = 0d, double RunnerUpScore = 0d);
