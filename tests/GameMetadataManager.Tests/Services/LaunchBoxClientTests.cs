using GameMetadataManager.Domain;
using GameMetadataManager.Services;
using Microsoft.Data.Sqlite;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class LaunchBoxClientTests
{
    [Fact]
    public async Task LookupAsync_MapsCanonicalGameFieldsAndMediaFromConfiguredDatabase()
    {
        using var database = await TestDatabase.CreateAsync(
            games:
            [
                new GameRow("100", "Super Mario Bros.", "Nintendo Entertainment System",
                    "Nintendo", "Nintendo", "Platform", "Save the Mushroom Kingdom.",
                    "", "1985", "4.5", "2")
            ],
            images:
            [
                new ImageRow("100", "front cover.png", "Box - Front", "North America"),
                new ImageRow("100", "box3d-eu.png", "Box - 3D", "Europe"),
                new ImageRow("100", "cart-eu.png", "Cart - Front", "Europe"),
                new ImageRow("100", "disc-us.png", "Disc", "North America"),
                new ImageRow("100", "gameplay.png", "Screenshot - Gameplay", "North America"),
                new ImageRow("100", "title.png", "Title Screenshot", "North America"),
                new ImageRow("100", "logo.png", "Clear Logo", "North America"),
                new ImageRow("100", "background.png", "Fanart - Background", "North America"),
                new ImageRow("100", "marquee.png", "Arcade - Marquee", "North America"),
                new ImageRow("100", "banner.png", "Banner", "North America"),
                new ImageRow("100", "ignored.png", "Advertisement", "North America")
            ]);

        using var client = new LaunchBoxClient(SettingsFor(database.Path));
        using var http = new HttpClient();

        var game = await client.LookupAsync(NewGame("Super Mario Bros.zip"), http);

        Assert.NotNull(game);
        Assert.Equal("100", game.Id);
        Assert.Equal("Super Mario Bros.", game.Name);
        Assert.Equal("Nintendo Entertainment System", game.Platform);
        Assert.Equal("Nintendo", game.Developer);
        Assert.Equal("Nintendo", game.Publisher);
        Assert.Equal("Platform", game.Genre);
        Assert.Equal("Save the Mushroom Kingdom.", game.Description);
        Assert.Equal("1985", game.ReleaseDate);
        Assert.Equal("2", game.Players);
        Assert.Equal("0.9", game.Rating);
        Assert.Equal("https://images.launchbox-app.com/front%20cover.png", game.MediaUrls["image"]);
        Assert.Equal("https://images.launchbox-app.com/box3d-eu.png", game.MediaUrls["box3d"]);
        Assert.Equal("https://images.launchbox-app.com/disc-us.png", game.MediaUrls["physicalmedia"]);
        Assert.Equal("https://images.launchbox-app.com/gameplay.png", game.MediaUrls["screenshot"]);
        Assert.Equal("https://images.launchbox-app.com/title.png", game.MediaUrls["titlescreen"]);
        Assert.Equal("https://images.launchbox-app.com/logo.png", game.MediaUrls["wheel"]);
        Assert.Equal("https://images.launchbox-app.com/background.png", game.MediaUrls["fanart"]);
        Assert.Equal("https://images.launchbox-app.com/marquee.png", game.MediaUrls["marquee"]);
        Assert.Equal("https://images.launchbox-app.com/banner.png", game.MediaUrls["banner"]);
        Assert.Equal(9, game.MediaUrls.Count);
        Assert.Equal("Super Mario Bros.", game.MatchedTitle);
        Assert.Equal(1d, game.MatchScore);
    }

    [Fact]
    public async Task LookupByIdAsync_ReturnsTheSelectedRecordWithoutRepeatingTitleMatching()
    {
        using var database = await TestDatabase.CreateAsync(
            games:
            [
                new GameRow("610", "Metal Slug", "Arcade", "SNK", "SNK", "Action",
                    "Selected record.", "1996", "1996", "4.5", "2"),
                new GameRow("611", "Metal Slug 2", "Arcade", "SNK", "SNK", "Action",
                    "Different record.", "1998", "1998", "4.0", "2")
            ],
            images:
            [
                new ImageRow("610", "metal-slug-cover.png", "Box - Front", "North America"),
                new ImageRow("611", "metal-slug-2-cover.png", "Box - Front", "North America")
            ]);

        using var client = new LaunchBoxClient(SettingsFor(database.Path));
        using var http = new HttpClient();

        var game = await client.LookupByIdAsync(NewGame("Unrelated Search Term.zip"), "610", http);

        Assert.NotNull(game);
        Assert.Equal("610", game.Id);
        Assert.Equal("Metal Slug", game.Name);
        Assert.Equal("Selected record.", game.Description);
        Assert.Equal("https://images.launchbox-app.com/metal-slug-cover.png", game.MediaUrls["image"]);
        Assert.Equal(1d, game.MatchScore);
    }

    [Fact]
    public async Task LookupAsync_UsesAlternateTitleAndReturnsMatchedAlias()
    {
        using var database = await TestDatabase.CreateAsync(
            games:
            [
                new GameRow("200", "Akumajou Dracula", "Nintendo Entertainment System",
                    "Konami", "Konami", "Action", "A vampire-hunting adventure.",
                    "1986-09-26", "1986", "4.0", "1")
            ],
            alternateTitles:
            [
                new AlternateTitleRow("200", "Castlevania", "North America")
            ]);

        using var client = new LaunchBoxClient(SettingsFor(database.Path));
        using var http = new HttpClient();

        var game = await client.LookupAsync(NewGame("Castlevania.zip"), http);

        Assert.NotNull(game);
        Assert.Equal("200", game.Id);
        Assert.Equal("Akumajou Dracula", game.Name);
        Assert.Equal("Castlevania", game.MatchedTitle);
        Assert.False(string.IsNullOrWhiteSpace(game.MatchMethod));
        Assert.Equal("1986-09-26", game.ReleaseDate);
        Assert.Equal("0.8", game.Rating);
    }

    [Fact]
    public async Task LookupAsync_RejectsUnrelatedSequelAndReturnsNull()
    {
        using var database = await TestDatabase.CreateAsync(
            games:
            [
                new GameRow("301", "Super Mario Bros.", "Nintendo Entertainment System",
                    "Nintendo", "Nintendo", "Platform", "First game.", "1985", "1985", "4.0", "2"),
                new GameRow("302", "Super Mario Bros. 2", "Nintendo Entertainment System",
                    "Nintendo", "Nintendo", "Platform", "Second game.", "1988", "1988", "4.0", "2")
            ]);

        using var client = new LaunchBoxClient(SettingsFor(database.Path));
        using var http = new HttpClient();

        var game = await client.LookupAsync(NewGame("Super Mario Bros. 3.zip"), http);

        Assert.Null(game);
    }

    [Fact]
    public async Task LookupAsync_ReturnsNullWhenNoTitleMatches()
    {
        using var database = await TestDatabase.CreateAsync(
            games:
            [
                new GameRow("400", "Metroid", "Nintendo Entertainment System",
                    "Nintendo", "Nintendo", "Action", "Explore a mysterious planet.",
                    "1986", "1986", "4.0", "1")
            ]);

        using var client = new LaunchBoxClient(SettingsFor(database.Path));
        using var http = new HttpClient();

        var game = await client.LookupAsync(NewGame("Unlisted Game.zip"), http);

        Assert.Null(game);
    }

    [Fact]
    public async Task EnsureDatabaseAsync_UsesConfiguredDatabaseWithoutNetworkRequest()
    {
        using var database = await TestDatabase.CreateAsync(
            games:
            [
                new GameRow("500", "Test Game", "Nintendo Entertainment System",
                    "", "", "", "", "", "", "", "")
            ]);

        using var client = new LaunchBoxClient(SettingsFor(database.Path));
        using var handler = new RejectingHttpMessageHandler();
        using var http = new HttpClient(handler);

        var resolvedPath = await client.EnsureDatabaseAsync(http);

        Assert.Equal(Path.GetFullPath(database.Path), resolvedPath);
        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public void Constructor_ThrowsWhenConfiguredDatabaseDoesNotExist()
    {
        var missingPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "Metadata.db");

        Assert.Throws<FileNotFoundException>(() =>
            new LaunchBoxClient(SettingsFor(missingPath)));
    }

    private static AppSettings SettingsFor(string databasePath) => new()
    {
        ApiCredentials = new Dictionary<string, string>
        {
            ["LaunchBox.DatabasePath"] = databasePath
        }
    };

    private static GameMetadata NewGame(string fileName) => new()
    {
        FileName = fileName,
        RomPath = fileName,
        Name = Path.GetFileNameWithoutExtension(fileName),
        PlatformId = "fc"
    };

    private sealed class RejectingHttpMessageHandler : HttpMessageHandler
    {
        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            throw new InvalidOperationException("The configured local database should not make HTTP requests.");
        }
    }

    private sealed record GameRow(
        string Id, string Name, string Platform, string Developer, string Publisher,
        string Genres, string Overview, string ReleaseDate, string ReleaseYear,
        string Rating, string Players);

    private sealed record AlternateTitleRow(string Id, string Name, string Region);

    private sealed record ImageRow(string Id, string FileName, string Type, string Region);

    private sealed class TestDatabase : IDisposable
    {
        private readonly string _directory;

        private TestDatabase(string directory, string path)
        {
            _directory = directory;
            Path = path;
        }

        public string Path { get; }

        public static async Task<TestDatabase> CreateAsync(
            IReadOnlyList<GameRow> games,
            IReadOnlyList<AlternateTitleRow>? alternateTitles = null,
            IReadOnlyList<ImageRow>? images = null)
        {
            var directory = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(), "GMM-LaunchBox-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var path = System.IO.Path.Combine(directory, "Metadata.db");

            try
            {
                await using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
                await connection.OpenAsync();
                await using (var schema = connection.CreateCommand())
                {
                    schema.CommandText = """
                        CREATE TABLE Games (
                            DatabaseID TEXT PRIMARY KEY, Name TEXT, Platform TEXT, Developer TEXT,
                            Publisher TEXT, Genres TEXT, Overview TEXT, ReleaseDate TEXT,
                            ReleaseYear TEXT, CommunityRating TEXT, MaxPlayers TEXT, CompareName TEXT
                        );
                        CREATE TABLE GameAlternateTitles (
                            DatabaseID TEXT, AlternateName TEXT, Region TEXT, CompareName TEXT
                        );
                        CREATE TABLE GameImages (
                            DatabaseID TEXT, FileName TEXT, Type TEXT, Region TEXT
                        );
                        """;
                    await schema.ExecuteNonQueryAsync();
                }

                foreach (var game in games)
                {
                    await using var command = connection.CreateCommand();
                    command.CommandText = """
                        INSERT INTO Games
                        (DatabaseID, Name, Platform, Developer, Publisher, Genres, Overview,
                         ReleaseDate, ReleaseYear, CommunityRating, MaxPlayers, CompareName)
                        VALUES ($id, $name, $platform, $developer, $publisher, $genres, $overview,
                                $date, $year, $rating, $players, $compareName)
                        """;
                    command.Parameters.AddWithValue("$id", game.Id);
                    command.Parameters.AddWithValue("$name", game.Name);
                    command.Parameters.AddWithValue("$platform", game.Platform);
                    command.Parameters.AddWithValue("$developer", game.Developer);
                    command.Parameters.AddWithValue("$publisher", game.Publisher);
                    command.Parameters.AddWithValue("$genres", game.Genres);
                    command.Parameters.AddWithValue("$overview", game.Overview);
                    command.Parameters.AddWithValue("$date", game.ReleaseDate);
                    command.Parameters.AddWithValue("$year", game.ReleaseYear);
                    command.Parameters.AddWithValue("$rating", game.Rating);
                    command.Parameters.AddWithValue("$players", game.Players);
                    command.Parameters.AddWithValue("$compareName", GameNameMatcher.NormalizeTitle(game.Name));
                    await command.ExecuteNonQueryAsync();
                }

                foreach (var alternate in alternateTitles ?? [])
                {
                    await using var command = connection.CreateCommand();
                    command.CommandText = """
                        INSERT INTO GameAlternateTitles(DatabaseID, AlternateName, Region, CompareName)
                        VALUES ($id, $name, $region, $compareName)
                        """;
                    command.Parameters.AddWithValue("$id", alternate.Id);
                    command.Parameters.AddWithValue("$name", alternate.Name);
                    command.Parameters.AddWithValue("$region", alternate.Region);
                    command.Parameters.AddWithValue("$compareName", GameNameMatcher.NormalizeTitle(alternate.Name));
                    await command.ExecuteNonQueryAsync();
                }

                foreach (var image in images ?? [])
                {
                    await using var command = connection.CreateCommand();
                    command.CommandText = """
                        INSERT INTO GameImages(DatabaseID, FileName, Type, Region)
                        VALUES ($id, $file, $type, $region)
                        """;
                    command.Parameters.AddWithValue("$id", image.Id);
                    command.Parameters.AddWithValue("$file", image.FileName);
                    command.Parameters.AddWithValue("$type", image.Type);
                    command.Parameters.AddWithValue("$region", image.Region);
                    await command.ExecuteNonQueryAsync();
                }

                return new TestDatabase(directory, path);
            }
            catch
            {
                if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
                throw;
            }
        }

        public void Dispose()
        {
            // LaunchBoxClient uses SQLite pooling for read-only lookups. Clear
            // only this temporary database's pool before deleting its files.
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = Path,
                Mode = SqliteOpenMode.ReadOnly,
                Cache = SqliteCacheMode.Shared
            }.ToString();
            using (var pooledConnection = new SqliteConnection(connectionString))
                SqliteConnection.ClearPool(pooledConnection);

            if (Directory.Exists(_directory))
                Directory.Delete(_directory, recursive: true);
        }
    }
}
