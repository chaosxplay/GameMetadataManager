# Architecture

## Core principles

1. The application is independent of Skyscraper; it does not launch or require `Skyscraper.exe`.
2. API clients, game matching, media downloads, and ES-DE export are owned by this project.
3. ScreenScraper is the primary metadata source. Its output is written directly into the platform data directory.
4. Other sources write to separate source-named subdirectories and must not overwrite ScreenScraper or one another.
5. Text metadata is refreshed on each source run. Media is checked incrementally by source, game, and selected media category.
6. Skyscraper is a design and behavior reference only. GMM keeps its own C# implementation and does not copy or link Skyscraper code.
7. GMM does not adopt Skyscraper's resource-cache database, cache-priority files, cache-first scraping pipeline, two-stage gamelist generation, or cache copy/purge workflow. Temporary download files are transaction-safety artifacts only and are removed after completion or failure.

## Runtime paths

The package root is the directory containing `GMM.exe`. The application executable lives in `App/GameMetadataManager.exe`, but persistent data is resolved relative to the package root:

- `conf/gui-settings.json` — persistent settings, mappings, and DPAPI-protected credentials.
- `conf/Logs/` — startup and runtime diagnostics.
- `GameData/` — platform-scoped metadata and media output. ScreenScraper writes directly to the platform root; each secondary source writes to its own source-named child directory.
- `RomNameCN/` — platform ROM-name Chinese translation CSV files.

No runtime data path depends on the process current working directory or the scanned ROM directory.

## Data layout

Example for GBA:

```text
GameData/
└── gba/
    ├── gamelist.xml              # ScreenScraper
    ├── covers/
    ├── screenshots/
    ├── titlescreens/
    ├── wheels/
    ├── marquees/
    ├── fanart/
    ├── videos/
    ├── manuals/
    ├── IGDB/
    │   ├── covers/
    │   ├── screenshots/
    │   └── gamelist.xml
    └── MobyGames/
        ├── covers/
        └── gamelist.xml
```

The platform-level `gamelist.xml` and media folders represent ScreenScraper. Media categories are stored in their own subfolders. Each secondary source owns its own subdirectory and `gamelist.xml`. ROM and media paths in each XML file are calculated relative to that XML file's directory, so moving the gamelist away from the ROM folder does not break ES-DE references.

## Source batch workflow

For each source:

1. Inspect that source's existing output directory.
2. Fetch text metadata again for the current batch.
3. For selected media categories, skip downloads already present for that source and game; request missing media.
4. Write media and generate that source's `gamelist.xml`.
5. Validate the generated XML and media paths, then finish the batch. No persistent resource cache or intermediate gamelist-generation stage is created.

ScreenScraper remains the primary source regardless of the order in which sources are selected for a run.

## Planned components

- **Application**: Windows Forms UI and user settings.
- **Domain**: game, platform, metadata, media, and source models.
- **Matching**: ROM identification, hash lookup, name normalization, and candidate scoring. CRC32, MD5, and SHA-1 are computed together in one sequential read; exact file size is retained for ScreenScraper requests.
- **Platform mapping**: GMM platform IDs are independent from ScreenScraper system IDs. The system catalogue is fetched from `systemesListe.php`, and explicit per-platform mappings are stored in local settings.
- **ScreenScraper lookup**: `jeuInfos.php` receives system ID, CRC32, MD5, SHA-1, ROM filename, ROM type, and byte size. API quotas must be respected; batch concurrency and retry policy are implemented separately from the initial selected-game lookup.
- **Media retrieval**: `mediaJeu.php`, `mediaVideoJeu.php`, and `mediaManuelJeu.php` retrieve image, MP4, and PDF assets for a matched ScreenScraper game. Downloads use temporary files and are moved into a platform-specific output directory only after the response is checked for `NOMEDIA` and unchanged-media markers. Local paths are stored in `GameMetadata.Media` and exported as ES-DE gamelist media fields.
- **Sources**: independent provider adapters (ScreenScraper, TheGamesDB, IGDB, MobyGames, and future sources) implementing a shared provider contract; each adapter owns its API authentication, platform mapping, matching rules, metadata parsing, and media-type mapping.
- **Media**: category-aware incremental download, provider-specific media discovery, region/type selection, safe temporary-file writes, content validation, and deterministic file naming. A provider's returned media manifest is authoritative; GMM must not guess unsupported media identifiers.
- **Storage**: the fixed package-relative output layout, settings, and short-lived download staging files only. No persistent scraping-resource cache is part of the design.
- **Network proxy**: a shared HTTP/HTTPS/SOCKS5 configuration with separately stored server host and port is applied to all ScreenScraper requests. Proxy usernames are stored as ordinary settings; passwords are DPAPI-protected separately and excluded from the plaintext JSON model. Credentials are assigned through `WebProxy.Credentials`, never embedded in the proxy URI.
- **Export**: ES-DE `gamelist.xml` generation and validation.

Implementation will be split into these components as the project grows.

## Metadata selection rules

- Game synopsis: retain the English-language entry only; do not silently substitute another language.
- Genre: retain the English-language entry only.
- Release date: select the earliest valid date returned by the provider; preserve the provider's original date text for output.
- Media region preference for ScreenScraper: CN → TW → JP → WOR → US → other available regions. The provider's actual media type and region identifiers must be read from its response and matched before download; do not infer a media type solely from the UI category name.
- These normalization rules belong to the provider adapter/common metadata normalization layer and must not alter the user's existing directory or gamelist layout.
