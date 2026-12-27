using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

public sealed class GamelistXmlStore
{
    // Read legacy media tags on import for compatibility, but keep exported gamelists metadata-only.
    private static readonly string[] ImportMediaFields =
        ["image", "thumbnail", "marquee", "fanart", "screenshot", "titlescreen", "wheel", "manual", "mix", "box3d", "physicalmedia", "miximage"];

    public async Task<IReadOnlyList<GameMetadata>> LoadAsync(string xmlPath, CancellationToken token = default, string? romRootPath = null)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, Async = true };
        await using var stream = File.OpenRead(xmlPath);
        using var reader = XmlReader.Create(stream, settings);
        var document = await XDocument.LoadAsync(reader, LoadOptions.None, token);
        var root = document.Root;
        if (root is null || root.Name != "gameList")
            throw new InvalidDataException(GameMetadataManager.UiText.Get("Legacy_0846"));

        var xmlDirectory = Path.GetDirectoryName(Path.GetFullPath(xmlPath))!;
        var games = new List<GameMetadata>();
        foreach (var element in root.Elements("game"))
        {
            token.ThrowIfCancellationRequested();
            var rom = Value(element, "path") ?? "";
            var normalizedRom = rom.Replace('/', Path.DirectorySeparatorChar);
            var pathBaseDirectory = !string.IsNullOrWhiteSpace(romRootPath)
                ? Path.GetFullPath(romRootPath)
                : xmlDirectory;
            var romPath = string.IsNullOrWhiteSpace(rom) ? "" : Path.GetFullPath(
                Path.IsPathRooted(normalizedRom) ? normalizedRom : Path.Combine(pathBaseDirectory, normalizedRom));
            var game = new GameMetadata
            {
                RomPath = romPath,
                FileName = string.IsNullOrWhiteSpace(rom) ? "" : Path.GetFileName(rom),
                Name = Value(element, "name") ?? Path.GetFileNameWithoutExtension(rom),
                HasLocalizedName = Value(element, "name")?.Any(IsChineseCharacter) == true,
                Description = Value(element, "desc") ?? "",
                HasLocalizedDescription = Value(element, "desc")?.Any(IsChineseCharacter) == true,
                Developer = Value(element, "developer") ?? "",
                Publisher = Value(element, "publisher") ?? "",
                ReleaseDate = Value(element, "releasedate") ?? "",
                Genre = Value(element, "genre") ?? "",
                Players = Value(element, "players") ?? "",
                Rating = Value(element, "rating") ?? "",
                HasProviderMetadata = HasMetadataContent(element),
                PlatformId = ResolvePlatformId(xmlDirectory)
            };
            foreach (var field in ImportMediaFields)
            {
                var media = Value(element, field);
                if (!string.IsNullOrWhiteSpace(media))
                    game.Media[field] = ResolveMediaPath(media, xmlDirectory);
            }
            games.Add(game);
        }
        return games;
    }

    public async Task<int> ImportAsync(string xmlPath, IList<GameMetadata> games,
        CancellationToken token = default, string? romRootPath = null,
        ICollection<string>? unmatchedRomPaths = null)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, Async = true };
        await using var stream = File.OpenRead(xmlPath);
        using var reader = XmlReader.Create(stream, settings);
        var document = await XDocument.LoadAsync(reader, LoadOptions.None, token);
        var root = document.Root;
        if (root is null || root.Name != "gameList")
            throw new InvalidDataException(GameMetadataManager.UiText.Get("Legacy_0846"));

        // Prefer full-path matching: filename-only matching can attach metadata to the
        // wrong ROM when two games in different subfolders share the same filename.
        var byFullPath = games
            .Select(game => (Game: game, Key: NormalizeFullPath(game.RomPath)))
            .Where(item => item.Key.Length > 0)
            .GroupBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single().Game, StringComparer.OrdinalIgnoreCase);

        // ES-DE gamelists sometimes contain only a filename. Use that as a conservative
        // fallback, and only when the filename identifies exactly one scanned ROM.
        var byFileName = games
            .GroupBy(game => NormalizeFileName(game.FileName), StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single(), StringComparer.OrdinalIgnoreCase);

        var xmlDirectory = Path.GetDirectoryName(Path.GetFullPath(xmlPath))!;
        // GMM stores provider gamelists under GameData/<platform>/<provider>, while
        // their ROM paths are relative to the selected ROM root, not this XML folder.
        var pathBaseDirectory = string.IsNullOrWhiteSpace(romRootPath)
            ? xmlDirectory
            : Path.GetFullPath(romRootPath);
        var imported = 0;
        foreach (var element in root.Elements("game"))
        {
            token.ThrowIfCancellationRequested();
            var rom = Value(element, "path");
            if (string.IsNullOrWhiteSpace(rom))
            {
                unmatchedRomPaths?.Add("<empty ROM path>");
                continue;
            }

            GameMetadata? game = null;
            var resolvedPath = NormalizeFullPath(Path.IsPathRooted(rom)
                ? rom
                : Path.Combine(pathBaseDirectory, rom.Replace('/', Path.DirectorySeparatorChar)));

            if (resolvedPath.Length > 0)
                byFullPath.TryGetValue(resolvedPath, out game);

            if (game is null)
                byFileName.TryGetValue(NormalizeFileName(rom), out game);

            if (game is null)
            {
                unmatchedRomPaths?.Add(rom);
                continue;
            }

            var importedName = Value(element, "name");
            var importedDescription = Value(element, "desc");
            game.Name = OrCurrent(importedName, game.Name);
            game.Description = OrCurrent(importedDescription, game.Description);
            // Mark existing Chinese-localized fields so later scraper results
            // can enrich other metadata without replacing the user's translations.
            game.HasLocalizedName |= importedName?.Any(IsChineseCharacter) == true;
            game.HasLocalizedDescription |= importedDescription?.Any(IsChineseCharacter) == true;
            game.Developer = OrCurrent(Value(element, "developer"), game.Developer);
            game.Publisher = OrCurrent(Value(element, "publisher"), game.Publisher);
            game.ReleaseDate = OrCurrent(Value(element, "releasedate"), game.ReleaseDate);
            game.Genre = OrCurrent(Value(element, "genre"), game.Genre);
            game.Players = OrCurrent(Value(element, "players"), game.Players);
            game.Rating = OrCurrent(Value(element, "rating"), game.Rating);
            game.HasProviderMetadata |= HasMetadataContent(element);
            foreach (var field in ImportMediaFields)
            {
                var media = Value(element, field);
                if (!string.IsNullOrWhiteSpace(media))
                {
                    game.Media ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    game.Media[field] = ResolveMediaPath(media, xmlDirectory);
                }
            }
            imported++;
        }
        return imported;
    }

    public async Task ExportAsync(string xmlPath, IEnumerable<GameMetadata> games,
        CancellationToken token = default, string? romRootPath = null)
    {
        var root = new XElement("gameList");
        foreach (var game in games)
        {
            token.ThrowIfCancellationRequested();
            var romPath = string.IsNullOrWhiteSpace(game.RomPath) ? game.FileName : game.RomPath;
            var relativeRomPath = GetExportRomRelativePath(romPath, romRootPath);
            var element = new XElement("game",
                new XElement("path", "./" + relativeRomPath),
                new XElement("name", game.Name),
                new XElement("desc", game.Description),
                new XElement("developer", game.Developer),
                new XElement("publisher", game.Publisher),
                new XElement("releasedate", FormatEsdeReleaseDate(game.ReleaseDate)),
                new XElement("genre", NormalizeEnglishGenre(game.Genre)),
                new XElement("players", game.Players),
                new XElement("rating", NormalizeEsdeRating(game.Rating)));
            root.Add(element);
        }

        var document = new XDocument(new XDeclaration("1.0", "UTF-8", "yes"), root);
        var directory = Path.GetDirectoryName(Path.GetFullPath(xmlPath))!;
        Directory.CreateDirectory(directory);
        var temp = Path.Combine(directory, $".{Path.GetFileName(xmlPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            var writerSettings = new XmlWriterSettings { Async = true, Indent = true, Encoding = new System.Text.UTF8Encoding(false) };
            await using (var writer = XmlWriter.Create(temp, writerSettings))
                document.Save(writer);
            await BackupExistingGamelistAsync(xmlPath, token);
            File.Move(temp, xmlPath, true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    /// <summary>
    /// Updates only the supplied ROM records in an existing provider gamelist,
    /// preserving every other platform entry already stored in that file.
    /// </summary>
    public async Task<int> UpsertGamesAsync(
        string xmlPath,
        IEnumerable<GameMetadata> games,
        string? romRootPath = null,
        CancellationToken token = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(xmlPath);
        ArgumentNullException.ThrowIfNull(games);

        var updates = games.ToArray();
        if (updates.Length == 0) return 0;

        var updateKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var game in updates)
        {
            ArgumentNullException.ThrowIfNull(game);
            var key = NormalizeFullPath(game.RomPath);
            if (key.Length == 0)
                throw new InvalidDataException("A game being saved does not have a valid ROM path.");
            if (!updateKeys.Add(key))
                throw new InvalidDataException("The save batch contains the same ROM path more than once.");
        }

        token.ThrowIfCancellationRequested();
        var existing = File.Exists(xmlPath)
            ? (await LoadAsync(xmlPath, token, romRootPath)).ToList()
            : [];

        var existingByPath = new Dictionary<string, GameMetadata>(StringComparer.OrdinalIgnoreCase);
        foreach (var current in existing)
        {
            var key = NormalizeFullPath(current.RomPath);
            if (key.Length == 0) continue;
            if (!existingByPath.TryAdd(key, current))
                throw new InvalidDataException(
                    "The provider gamelist contains duplicate entries for the same ROM path.");
        }

        foreach (var update in updates)
        {
            token.ThrowIfCancellationRequested();
            var key = NormalizeFullPath(update.RomPath);
            if (existingByPath.TryGetValue(key, out var current))
            {
                current.Name = update.Name;
                current.Description = update.Description;
                current.Developer = update.Developer;
                current.Publisher = update.Publisher;
                current.ReleaseDate = update.ReleaseDate;
                current.Genre = update.Genre;
                current.Players = update.Players;
                current.Rating = update.Rating;
                current.Media = new Dictionary<string, string>(
                    update.Media, StringComparer.OrdinalIgnoreCase);
            }
            else
            {
                existing.Add(update);
                existingByPath[key] = update;
            }
        }

        await ExportAsync(xmlPath, existing, token, romRootPath);
        return updates.Length;
    }

    public async Task<bool> UpdateGameInfoFromProviderAsync(
        string mainXmlPath,
        string providerXmlPath,
        GameMetadata game,
        string? romRootPath = null,
        CancellationToken token = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mainXmlPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(providerXmlPath);
        ArgumentNullException.ThrowIfNull(game);
        token.ThrowIfCancellationRequested();

        if (!File.Exists(mainXmlPath))
            throw new FileNotFoundException(GameMetadataManager.UiText.Get("Legacy_0847"), mainXmlPath);
        if (!File.Exists(providerXmlPath))
            throw new FileNotFoundException("The provider gamelist does not exist.", providerXmlPath);

        var expectedRomPath = NormalizeFullPath(game.RomPath);
        if (expectedRomPath.Length == 0)
            throw new InvalidDataException("The selected game does not have a valid ROM path.");

        async Task<XDocument> LoadDocumentAsync(string path)
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                Async = true
            };
            await using var stream = File.OpenRead(path);
            using var reader = XmlReader.Create(stream, settings);
            return await XDocument.LoadAsync(reader, LoadOptions.None, token);
        }

        XElement FindGame(XDocument document, string path)
        {
            var root = document.Root;
            if (root is null || root.Name != "gameList")
                throw new InvalidDataException(GameMetadataManager.UiText.Get("Legacy_0846"));

            var xmlDirectory = Path.GetDirectoryName(Path.GetFullPath(path))!;
            var pathBaseDirectory = string.IsNullOrWhiteSpace(romRootPath)
                ? xmlDirectory
                : Path.GetFullPath(romRootPath);
            var matches = root.Elements("game").Where(element =>
            {
                var rom = element.Element("path")?.Value ?? "";
                if (string.IsNullOrWhiteSpace(rom)) return false;
                var normalizedRom = rom.Replace('/', Path.DirectorySeparatorChar);
                var resolvedPath = NormalizeFullPath(Path.IsPathRooted(normalizedRom)
                    ? normalizedRom
                    : Path.Combine(pathBaseDirectory, normalizedRom));
                return resolvedPath.Equals(expectedRomPath, StringComparison.OrdinalIgnoreCase);
            }).ToList();

            if (matches.Count == 0)
                throw new InvalidDataException("The selected game was not found in a gamelist.");
            if (matches.Count > 1)
                throw new InvalidDataException("The selected ROM path appears more than once in a gamelist.");
            return matches[0];
        }

        var providerDocument = await LoadDocumentAsync(providerXmlPath);
        var mainDocument = await LoadDocumentAsync(mainXmlPath);
        var providerGame = FindGame(providerDocument, providerXmlPath);
        var mainGame = FindGame(mainDocument, mainXmlPath);
        var changed = false;

        // Explicitly copy only basic game metadata. Provider media and source-specific
        // fields remain in their own workspace and are never copied into the main list.
        foreach (var field in new[]
                 {
                     "name", "desc", "developer", "publisher",
                     "releasedate", "genre", "players", "rating"
                 })
        {
            token.ThrowIfCancellationRequested();
            var value = providerGame.Element(field)?.Value;
            if (string.IsNullOrWhiteSpace(value) ||
                string.Equals(mainGame.Element(field)?.Value ?? "", value, StringComparison.Ordinal))
                continue;

            SetElementValue(mainGame, field, value);
            changed = true;
        }

        if (!changed) return false;

        var directory = Path.GetDirectoryName(Path.GetFullPath(mainXmlPath))!;
        var temporaryPath = Path.Combine(directory, $".{Path.GetFileName(mainXmlPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            var writerSettings = new XmlWriterSettings
            {
                Async = true,
                Indent = true,
                Encoding = new System.Text.UTF8Encoding(false)
            };
            await using (var writer = XmlWriter.Create(temporaryPath, writerSettings))
                mainDocument.Save(writer);

            await BackupExistingGamelistAsync(mainXmlPath, token);
            File.Move(temporaryPath, mainXmlPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }

        return true;
    }

    public async Task<bool> UpdateDescriptionAsync(
        string xmlPath, GameMetadata game, string? romRootPath = null, CancellationToken token = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(xmlPath);
        ArgumentNullException.ThrowIfNull(game);
        token.ThrowIfCancellationRequested();
        var description = game.Description ?? "";
        var expectedRomPath = NormalizeFullPath(game.RomPath);

        if (!File.Exists(xmlPath))
            throw new FileNotFoundException(GameMetadataManager.UiText.Get("Legacy_0847"), xmlPath);

        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, Async = true };
        XDocument document;
        await using (var stream = File.OpenRead(xmlPath))
        using (var reader = XmlReader.Create(stream, settings))
            document = await XDocument.LoadAsync(reader, LoadOptions.None, token);

        var root = document.Root;
        if (root is null || root.Name != "gameList")
            throw new InvalidDataException(GameMetadataManager.UiText.Get("Legacy_0846"));

        if (expectedRomPath.Length == 0)
            throw new InvalidDataException("The selected game does not have a valid ROM path.");

        var xmlDirectory = Path.GetDirectoryName(Path.GetFullPath(xmlPath))!;
        var pathBaseDirectory = string.IsNullOrWhiteSpace(romRootPath)
            ? xmlDirectory
            : Path.GetFullPath(romRootPath);
        var matches = new List<XElement>();
        foreach (var element in root.Elements("game"))
        {
            token.ThrowIfCancellationRequested();
            var rom = Value(element, "path");
            if (string.IsNullOrWhiteSpace(rom)) continue;

            var normalizedRom = rom.Replace('/', Path.DirectorySeparatorChar);
            var resolvedPath = NormalizeFullPath(Path.IsPathRooted(normalizedRom)
                ? normalizedRom
                : Path.Combine(pathBaseDirectory, normalizedRom));
            if (resolvedPath.Equals(expectedRomPath, StringComparison.OrdinalIgnoreCase))
                matches.Add(element);
        }

        if (matches.Count == 0)
            throw new InvalidDataException("The selected game was not found in the main gamelist.");
        if (matches.Count > 1)
            throw new InvalidDataException("The selected ROM path appears more than once in the main gamelist.");

        var descriptionElement = matches[0].Element("desc");
        if (string.Equals(descriptionElement?.Value ?? "", description, StringComparison.Ordinal))
            return false;

        SetElementValue(matches[0], "desc", description);
        var directory = Path.GetDirectoryName(Path.GetFullPath(xmlPath))!;
        var temp = Path.Combine(directory, $".{Path.GetFileName(xmlPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            var writerSettings = new XmlWriterSettings { Async = true, Indent = true, Encoding = new System.Text.UTF8Encoding(false) };
            await using (var writer = XmlWriter.Create(temp, writerSettings))
                document.Save(writer);
            await BackupExistingGamelistAsync(xmlPath, token);
            File.Move(temp, xmlPath, true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }

        return true;
    }

    public async Task<int> UpdateLocalizationAsync(string xmlPath, IEnumerable<GameMetadata> games,
        CancellationToken token = default, string? romRootPath = null,
        ICollection<string>? unmatchedRomPaths = null)
    {
        if (!File.Exists(xmlPath))
            throw new FileNotFoundException(GameMetadataManager.UiText.Get("Legacy_0847"), xmlPath);

        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, Async = true };
        XDocument document;
        await using (var stream = File.OpenRead(xmlPath))
        using (var reader = XmlReader.Create(stream, settings))
            document = await XDocument.LoadAsync(reader, LoadOptions.None, token);

        var root = document.Root;
        if (root is null || root.Name != "gameList")
            throw new InvalidDataException(GameMetadataManager.UiText.Get("Legacy_0846"));

        var xmlDirectory = Path.GetDirectoryName(Path.GetFullPath(xmlPath))!;
        var pathBaseDirectory = string.IsNullOrWhiteSpace(romRootPath)
            ? xmlDirectory
            : Path.GetFullPath(romRootPath);
        var gameList = games.ToList();
        var byFullPath = gameList
            .Select(game => (Game: game, Key: NormalizeFullPath(game.RomPath)))
            .Where(item => item.Key.Length > 0)
            .GroupBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single().Game, StringComparer.OrdinalIgnoreCase);
        var byFileName = gameList
            .GroupBy(game => NormalizeFileName(string.IsNullOrWhiteSpace(game.FileName)
                ? game.RomPath : game.FileName), StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Key.Length > 0 && group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single(), StringComparer.OrdinalIgnoreCase);

        var updated = 0;
        foreach (var element in root.Elements("game"))
        {
            token.ThrowIfCancellationRequested();
            var rom = Value(element, "path");
            if (string.IsNullOrWhiteSpace(rom))
            {
                unmatchedRomPaths?.Add("<empty ROM path>");
                continue;
            }

            var resolvedPath = NormalizeFullPath(Path.IsPathRooted(rom)
                ? rom
                : Path.Combine(pathBaseDirectory, rom.Replace('/', Path.DirectorySeparatorChar)));
            GameMetadata? game = null;
            if (resolvedPath.Length > 0)
                byFullPath.TryGetValue(resolvedPath, out game);
            if (game is null)
                byFileName.TryGetValue(NormalizeFileName(rom), out game);
            if (game is null)
            {
                unmatchedRomPaths?.Add(rom);
                continue;
            }

            if (!string.IsNullOrWhiteSpace(game.Name))
                SetElementValue(element, "name", game.Name);
            if (!string.IsNullOrWhiteSpace(game.Description))
                SetElementValue(element, "desc", game.Description);
            updated++;
        }

        if (updated == 0)
            throw new InvalidDataException(GameMetadataManager.UiText.Get("Legacy_0848"));

        var directory = Path.GetDirectoryName(Path.GetFullPath(xmlPath))!;
        var temp = Path.Combine(directory, $".{Path.GetFileName(xmlPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            var writerSettings = new XmlWriterSettings
            {
                Async = true,
                Indent = true,
                Encoding = new System.Text.UTF8Encoding(false)
            };
            using (var writer = XmlWriter.Create(temp, writerSettings))
                document.Save(writer);
            await BackupExistingGamelistAsync(xmlPath, token);
            File.Move(temp, xmlPath, true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }

        return updated;
    }

    /// <summary>
    /// Adds zero-width line-break opportunities between Chinese characters and
    /// protects opening/closing punctuation from being stranded at line edges.
    /// Existing ZWSP/ZWJ characters are removed first, making the operation idempotent.
    /// </summary>
    public async Task<(int Descriptions, int Changed)> AdaptDescriptionsForEsDeAsync(
        string xmlPath, CancellationToken token = default)
    {
        if (!File.Exists(xmlPath))
            throw new FileNotFoundException(GameMetadataManager.UiText.Get("Legacy_0849"), xmlPath);

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            Async = true
        };
        XDocument document;
        await using (var stream = File.OpenRead(xmlPath))
        using (var reader = XmlReader.Create(stream, settings))
            document = await XDocument.LoadAsync(reader, LoadOptions.None, token);

        var root = document.Root;
        if (root is null || root.Name != "gameList")
            throw new InvalidDataException(GameMetadataManager.UiText.Get("Legacy_0846"));

        var descriptions = root.Elements("game")
            .SelectMany(game => game.Elements("desc"))
            .ToList();
        var changed = 0;
        foreach (var element in descriptions)
        {
            token.ThrowIfCancellationRequested();
            var original = element.Value;
            var adapted = AdaptEsDeDescription(original);
            if (string.Equals(original, adapted, StringComparison.Ordinal)) continue;
            element.Value = adapted;
            changed++;
        }

        if (changed == 0)
            return (descriptions.Count, 0);

        var directory = Path.GetDirectoryName(Path.GetFullPath(xmlPath))!;
        var temp = Path.Combine(directory, $".{Path.GetFileName(xmlPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            var writerSettings = new XmlWriterSettings
            {
                Async = true,
                Indent = true,
                Encoding = new System.Text.UTF8Encoding(false)
            };
            using (var writer = XmlWriter.Create(temp, writerSettings))
                document.Save(writer);
            await BackupExistingGamelistAsync(xmlPath, token);
            File.Move(temp, xmlPath, true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }

        return (descriptions.Count, changed);
    }


    /// <summary>
    /// Removes the invisible layout characters inserted for ES-DE description wrapping.
    /// The visible description text remains unchanged.
    /// </summary>
    public async Task<(int Descriptions, int Changed)> RestoreDescriptionsForEsDeAsync(
        string xmlPath, CancellationToken token = default)
    {
        if (!File.Exists(xmlPath))
            throw new FileNotFoundException(GameMetadataManager.UiText.Get("Legacy_0850"), xmlPath);

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            Async = true
        };
        XDocument document;
        await using (var stream = File.OpenRead(xmlPath))
        using (var reader = XmlReader.Create(stream, settings))
            document = await XDocument.LoadAsync(reader, LoadOptions.None, token);

        var root = document.Root;
        if (root is null || root.Name != "gameList")
            throw new InvalidDataException(GameMetadataManager.UiText.Get("Legacy_0846"));

        var descriptions = root.Elements("game")
            .SelectMany(game => game.Elements("desc"))
            .ToList();
        var changed = 0;
        foreach (var element in descriptions)
        {
            token.ThrowIfCancellationRequested();
            var original = element.Value;
            var restored = original
                .Replace('\u200B'.ToString(), string.Empty)
                .Replace('\u200D'.ToString(), string.Empty)
                .Replace('\u2060'.ToString(), string.Empty);
            if (string.Equals(original, restored, StringComparison.Ordinal)) continue;
            element.Value = restored;
            changed++;
        }

        if (changed == 0)
            return (descriptions.Count, 0);

        var directory = Path.GetDirectoryName(Path.GetFullPath(xmlPath))!;
        var temp = Path.Combine(directory, $".{Path.GetFileName(xmlPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            var writerSettings = new XmlWriterSettings
            {
                Async = true,
                Indent = true,
                Encoding = new System.Text.UTF8Encoding(false)
            };
            using (var writer = XmlWriter.Create(temp, writerSettings))
                document.Save(writer);
            await BackupExistingGamelistAsync(xmlPath, token);
            File.Move(temp, xmlPath, true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }

        return (descriptions.Count, changed);
    }

    private static string AdaptEsDeDescription(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;

        const char zwsp = '\u200B'; // Optional line-break opportunity between Chinese characters.
        const char wordJoiner = '\u2060'; // Prohibit line breaks inside words and around punctuation.

        // Remove all characters produced by earlier versions before rebuilding the layout.
        var cleaned = value
            .Replace(zwsp.ToString(), "")
            .Replace('\u200D'.ToString(), "")
            .Replace(wordJoiner.ToString(), "");

        var chars = cleaned.ToCharArray();
        var result = new System.Text.StringBuilder(cleaned.Length + chars.Length);
        for (var i = 0; i < chars.Length; i++)
        {
            var current = chars[i];
            result.Append(current);

            if (i + 1 >= chars.Length) continue;
            var next = chars[i + 1];

            // Keep the Python script's Chinese-character wrapping behavior.
            if (IsChineseLayoutCharacter(current) && IsChineseLayoutCharacter(next))
                result.Append(zwsp);

            // SDL-based text rendering may wrap at arbitrary character boundaries.
            // Join adjacent ASCII letters/digits so English words are kept intact.
            if (IsAsciiWordCharacter(current) && IsAsciiWordCharacter(next))
                result.Append(wordJoiner);
        }

        var processed = result.ToString();

        // Opening punctuation must stay with the text that follows it.
        const string openingPunctuation = "《（【「“‘([{<";
        foreach (var punctuation in openingPunctuation)
        {
            // Remove a Chinese break opportunity immediately after an opening mark,
            // then bind the mark to the following character.
            processed = processed.Replace(
                string.Concat(punctuation, zwsp),
                punctuation.ToString(),
                StringComparison.Ordinal);
            processed = processed.Replace(
                punctuation.ToString(),
                string.Concat(punctuation, wordJoiner),
                StringComparison.Ordinal);
        }

        // These closing marks must never be stranded at the beginning of a line.
        // Word Joiner is used instead of ZWJ because its Unicode line-breaking
        // behavior explicitly prohibits a break at the position.
        const string closingPunctuation = "}])\";:,.>?!！，。》？；：’”】）］】、」』〕〉》」』";
        foreach (var punctuation in closingPunctuation.Distinct())
        {
            // Remove a Chinese break opportunity immediately before a closing mark,
            // then bind the mark to the preceding character.
            processed = processed.Replace(
                string.Concat(zwsp, punctuation),
                punctuation.ToString(),
                StringComparison.Ordinal);
            processed = processed.Replace(
                punctuation.ToString(),
                string.Concat(wordJoiner, punctuation),
                StringComparison.Ordinal);
        }

        return processed;
    }

    private static bool IsAsciiWordCharacter(char value) =>
        value is >= 'A' and <= 'Z' or
        >= 'a' and <= 'z' or
        >= '0' and <= '9';

    private static bool IsChineseLayoutCharacter(char value) =>
        value is >= '\u4E00' and <= '\u9FA5' or
        >= '\u3000' and <= '\u303F' or
        >= '\uFF00' and <= '\uFFEF' or
        '“' or '”' or '‘' or '’';

    private static async Task BackupExistingGamelistAsync(string xmlPath, CancellationToken token)
    {
        if (!File.Exists(xmlPath)) return;

        var directory = Path.GetDirectoryName(Path.GetFullPath(xmlPath))!;
        var timestamp = DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        var backupPath = Path.Combine(directory, $"gamelist-{timestamp}backup.xml");
        var suffix = 1;
        while (File.Exists(backupPath))
            backupPath = Path.Combine(directory, $"gamelist-{timestamp}-{suffix++}backup.xml");

        var temporaryBackupPath = backupPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var source = new FileStream(xmlPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            await using (var destination = new FileStream(temporaryBackupPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await source.CopyToAsync(destination, token);
                await destination.FlushAsync(token);
            }
            File.Move(temporaryBackupPath, backupPath);
        }
        finally
        {
            if (File.Exists(temporaryBackupPath)) File.Delete(temporaryBackupPath);
        }
    }

    private static void SetElementValue(XElement parent, string name, string value)
    {
        var element = parent.Element(name);
        if (element is null)
            parent.Add(new XElement(name, value));
        else
            element.Value = value;
    }

    private static string ResolvePlatformId(string directory)
    {
        var current = Path.GetFullPath(directory);
        while (!string.IsNullOrWhiteSpace(current))
        {
            var folderName = Path.GetFileName(Path.TrimEndingDirectorySeparator(current));
            var normalized = new string(folderName.Where(char.IsLetterOrDigit).ToArray());
            if (new[]
                {
                    "arcade", "atomiswave", "consolearcade", "cps", "cps1", "cps2", "cps3",
                    "fba", "fbneo", "fbalpha", "finalburnalpha", "finalburnneo",
                    "mame", "mameadvmame", "model2", "model3", "naomi", "naomi2",
                    "naomigd", "neogeo", "pcarcade", "stv", "triforce", "typex",
                    "hbmame", "raine"
                }.Contains(normalized, StringComparer.OrdinalIgnoreCase) ||
                normalized.StartsWith("mame", StringComparison.OrdinalIgnoreCase) ||
                normalized.StartsWith("fbneo", StringComparison.OrdinalIgnoreCase) ||
                normalized.StartsWith("fbalpha", StringComparison.OrdinalIgnoreCase))
                return "arcade";

            var direct = PlatformDefinition.All.FirstOrDefault(platform =>
                platform.Id.Equals(folderName, StringComparison.OrdinalIgnoreCase) ||
                new string(platform.DisplayName.Where(char.IsLetterOrDigit).ToArray())
                    .Equals(normalized, StringComparison.OrdinalIgnoreCase));
            if (direct is not null) return direct.Id;

            var parent = Directory.GetParent(current)?.FullName;
            if (string.IsNullOrWhiteSpace(parent) ||
                parent.Equals(current, StringComparison.OrdinalIgnoreCase))
                break;
            current = parent;
        }

        return "unknown";
    }

    // Keep XML loading/import aligned with the same provider metadata rule used by scraping.
    private static bool HasMetadataContent(XElement element) =>
        ProviderMetadataPolicy.HasMetadataContent(
            Value(element, "desc"), Value(element, "developer"), Value(element, "publisher"));

    private static bool IsChineseCharacter(char value) => value is >= '\u3400' and <= '\u9FFF';

    private static string? Value(XElement element, string name) => (string?)element.Element(name);
    private static string OrCurrent(string? value, string current) =>
        string.IsNullOrWhiteSpace(value) ? current : value.Trim();

    private static string GetExportRomRelativePath(string romPath, string? romRootPath)
    {
        var normalized = romPath.Replace('\\', '/');
        if (!string.IsNullOrWhiteSpace(romRootPath))
        {
            try
            {
                var root = Path.GetFullPath(romRootPath);
                var fullRomPath = Path.GetFullPath(romPath);
                var relative = Path.GetRelativePath(root, fullRomPath);
                if (!Path.IsPathRooted(relative) &&
                    !relative.Equals("..", StringComparison.Ordinal) &&
                    !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) &&
                    !relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal))
                    return relative.Replace('\\', '/');
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
            {
                // Fall through to the best available relative/file-name representation.
            }
        }

        if (!Path.IsPathRooted(normalized))
            return normalized.StartsWith("./", StringComparison.Ordinal) ? normalized[2..] : normalized;
        return Path.GetFileName(normalized);
    }

    private static string ResolveMediaPath(string value, string xmlDirectory)
    {
        try
        {
            var normalized = value.Replace('/', Path.DirectorySeparatorChar);
            return Path.GetFullPath(Path.IsPathRooted(normalized)
                ? normalized
                : Path.Combine(xmlDirectory, normalized));
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            return value;
        }
    }

    private static string MakeRelativeMediaPath(string value, string xmlDirectory)
    {
        try
        {
            var normalized = value.Replace('/', Path.DirectorySeparatorChar);
            var fullPath = Path.GetFullPath(Path.IsPathRooted(normalized)
                ? normalized
                : Path.Combine(xmlDirectory, normalized));
            return "./" + Path.GetRelativePath(xmlDirectory, fullPath).Replace('\\', '/');
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            return value;
        }
    }

    private static string NormalizeFileName(string value) =>
        Path.GetFileName(value.Replace('\\', '/')).Trim();

    private static string NormalizeFullPath(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        try
        {
            return Path.GetFullPath(value.Replace('/', Path.DirectorySeparatorChar))
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            return "";
        }
    }


    private static string FormatEsdeReleaseDate(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var input = value.Trim();
        var formats = new[]
        {
            "yyyyMMdd'T'HHmmss", "yyyyMMdd", "yyyy-MM-dd", "yyyy/MM/dd",
            "yyyy.M.d", "d/M/yyyy", "dd/MM/yyyy", "M/d/yyyy", "MM/dd/yyyy", "yyyy"
        };
        if (!DateTime.TryParseExact(input, formats, CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces, out var date) &&
            !DateTime.TryParse(input, CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces, out date))
            return input;
        return date.ToString("yyyyMMdd'T'000000", CultureInfo.InvariantCulture);
    }

    private static string NormalizeEnglishGenre(string value)
    {
        var genre = value?.Trim() ?? "";
        if (genre.StartsWith("en,", StringComparison.OrdinalIgnoreCase))
            genre = genre[3..].TrimStart();
        return genre;
    }

    private static string NormalizeEsdeRating(string value)
    {
        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var rating))
            return value;

        // GameMetadata.Rating is always stored in ES-DE's normalized 0.0–1.0 scale.
        // Source-specific scales must be converted when the source result is applied,
        // never guessed here (e.g. ScreenScraper uses 0–20, not 0–100).
        rating = Math.Round(Math.Clamp(rating, 0, 1) * 10.0,
            MidpointRounding.AwayFromZero) / 10.0;

        return rating.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
