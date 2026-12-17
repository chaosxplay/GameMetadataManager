# GMM Architecture

**Project:** Game Metadata Manager (GMM)  
**Current baseline:** v1.0.0  
**Source reconciliation date:** 2026-12-17

This document describes the implementation on the current main branch. It is an implementation reference, not a roadmap.

## 1. System overview

GMM is a Windows x64 desktop application for scanning ROM directories, retrieving game metadata and artwork from multiple providers, managing provider-specific data, and editing ES-DE-compatible gamelist.xml files.

The application consists of two separately built executables:

- **GMM.exe** — standalone launcher.
- **App/GameMetadataManager.exe** — .NET 8 Windows Forms application.

The launcher verifies the adjacent App executable, displays the embedded transparent PNG startup image, starts the main application, and writes startup diagnostics. The main application owns the UI, settings, ROM scanning, provider orchestration, matching, downloads, localization, translation, and gamelist editing.

GMM is independent of Skyscraper at runtime. It does not launch, require, or link against Skyscraper.exe. Skyscraper is a design and behavior reference only; GMM has its own C# implementation.

### 1.1 Runtime flow

    GMM.exe
      -> App/GameMetadataManager.exe
      -> Program.cs (settings, UI culture, WinForms startup, exception logging)
      -> MainForm.cs
           -> ROM scan and platform resolution
           -> provider selection and workspace switching
           -> ScreenScraper or external-provider scraping workflow
           -> provider client, shared matching helpers and media download
           -> metadata editing and Gemini translation
           -> GamelistXmlStore

**Implementation note:** MainForm is both the WinForms presentation layer and the main workflow orchestrator. Provider clients and supporting services are separate classes, but there is no universal provider-adapter interface, independent application-service layer, or dynamic provider plugin loader.

## 2. Source organization

Main application source root: src/GameMetadataManager/

| Area | Main files | Responsibility |
|---|---|---|
| Startup | Program.cs | Settings load, UI culture, WinForms initialization, fatal exception handling and startup logs |
| UI and orchestration | MainForm.cs | Main pages, ROM list, provider switching, scraping, editing, media presentation, translation and gamelist actions |
| Domain | Domain/GameMetadata.cs, Domain/PlatformDefinition.cs | In-memory game model, media references, platform definitions and ROM extensions |
| Provider catalogue | SourceProviderCatalog.cs | Provider availability, descriptions and supported metadata/media categories |
| Provider settings | SourceSettingsForm.cs | Provider selection and credential/settings controls |
| Matching | Services/GameNameMatcher.cs | Title normalization, candidate generation, fuzzy scoring and runner-up comparison |
| Platform mapping | Services/ProviderPlatformMappings.cs | Provider-specific platform IDs and aliases |
| ROM scan/hash | Services/RomScanner.cs, Services/HashService.cs | ROM enumeration, platform detection and CRC32/MD5/SHA-1 |
| Provider clients | Services provider client classes and ArtworkSourceClient.cs | Provider APIs, response parsing, search and media discovery/download |
| Paths | Services/AppPaths.cs | Package-root resolution and provider-specific storage paths |
| XML persistence | Services/GamelistXmlStore.cs | Gamelist import/export, localization updates, backups and ES-DE description adaptation |
| Settings | Services/SettingsStore.cs | JSON settings, serialized/atomic writes and credential migration |
| Network | Services/NetworkHttpClientFactory.cs | HTTP client construction and HTTP/HTTPS/SOCKS5 proxy support |
| Credentials | Services/CredentialProtection.cs | Windows DPAPI protection |
| Local titles | Services/RomNameCnStore.cs | Local CSV lookup and Chinese title application |
| MAME names | Services/MameMachineIndex.cs | Embedded compressed MAME index and arcade name resolution |
| Video | Services/WebView2VideoPlayer.cs | Shared WebView2 HTML5 video player |
| Translation | Services/GeminiTranslationClient.cs | Google Gemini description translation |
| Localization | Strings resource files, UiText.cs and Localization | Simplified Chinese, Traditional Chinese and English |

### 2.1 Provider clients

Current provider-related classes include ScreenScraperClient, TheGamesDbClient, LaunchBoxClient, ArcadeDbClient, ArtworkSourceClient and PcStoreClient. ArtworkSourceClient handles Libretro/GitHub Raw and GameTDB artwork. PcStoreClient handles Steam, GOG and SteamGridDB operations.

IgdbClient and MobyGamesClient also exist, but those providers are disabled and unverified in the provider catalogue. HFSDB has a catalogue entry but no integrated client.

Provider selection and dispatch happen in MainForm. ScreenScraper has a dedicated workflow; other providers use the external-provider workflow. Shared matching is used only where explicitly integrated.

### 2.2 Launcher

Source: src/Launcher/Launcher.cs

The launcher is compiled separately by the Windows workflow using the Windows .NET Framework C# compiler. It is not the .NET 8 main application and is not published as a .NET single-file bundle.

It resolves the package root, checks for App/GameMetadataManager.exe, displays gmm-splash.png with per-pixel alpha transparency, starts and monitors the main application, writes startup diagnostics, and uses Windows Restart Manager diagnostics for file-lock troubleshooting. Launcher messages use a small LauncherText catalogue independent of the main application's resource manager.

## 3. Runtime paths and data layout

### 3.1 Package root

The package root is the directory containing GMM.exe. Although the main executable runs from App/, AppPaths resolves the parent directory when it contains GMM.exe. Persistent data therefore resolves relative to the package root, not the process working directory or selected ROM directory.

| Path | Purpose |
|---|---|
| GMM.exe | Launcher |
| App/GameMetadataManager.exe | .NET 8 WinForms main application |
| conf/gui-settings.json | Settings and encrypted credential payloads |
| conf/Logs/ | Launcher and main-application logs |
| GameData/ | Platform- and provider-specific gamelists and media |
| RomNameCN/ | Local platform ROM-name CSV datasets |

### 3.2 Provider-isolated workspace

**Every provider uses its own directory under the platform directory. This includes ScreenScraper.** The current implementation does not store ScreenScraper at the platform root.

Example:

    GameData/
    └── gba/
        ├── ScreenScraper/
        │   ├── gamelist.xml
        │   ├── covers/
        │   ├── screenshots/
        │   ├── titlescreens/
        │   ├── wheels/
        │   ├── marquees/
        │   ├── fanart/
        │   ├── bezels/
        │   ├── videos/
        │   └── manuals/
        ├── TheGamesDB/
        │   ├── gamelist.xml
        │   └── media folders
        ├── LaunchBox/
        │   ├── gamelist.xml
        │   └── media folders
        └── GitHub Raw/
            ├── gamelist.xml
            └── media folders

AppPaths provides these path helpers:

- GetPlatformDirectory(platformId): GameData plus platform ID.
- GetSourceDirectory(platformId, sourceName): platform directory plus provider name.
- GetGamelistPath(platformId, sourceName): provider directory plus gamelist.xml.
- GetMediaDirectory(platformId, sourceName, mediaKey): provider-local media category directory.

GetMediaSubdirectory normalizes category names. Examples: image/cover to covers, screenshot to screenshots, video to videos, manual to manuals, and bezel variants to bezels.

Provider isolation is enforced at runtime:

1. Switching provider prepares the target provider workspace.
2. In-memory game objects are reset to ROM-derived names and empty provider metadata/media fields.
3. The target provider's own gamelist is imported when present.
4. If no target gamelist exists, the workspace has no provider metadata and the current-file indicator is cleared.
5. Media reuse checks only the active provider's media directory. A path from another provider is not considered an existing file for this provider.
6. The workspace represents the full scanned platform ROM list, even when the current scrape selects only a subset.

Do not automatically copy or synchronize metadata, media, translations, or gamelists between providers.

## 4. Domain model and ROM scanning

### 4.1 GameMetadata

Domain/GameMetadata.cs is the central in-memory game record. It contains:

- Stable internal ID, absolute ROM path, ROM filename and byte size.
- Platform ID and provider identifiers, including ScreenScraper IDs and a provider-ID dictionary.
- Title, description, developer, publisher, release date, genre, players and rating.
- Localization flags used to avoid overwriting localized titles/descriptions with later provider results.
- Provider-metadata presence flag.
- Provider-specific media path dictionary.
- ScreenScraper media-asset descriptors used by its media selection/download flow.

The game object is shared by UI and workflow code while a provider workspace is active. Provider isolation is implemented by clearing and reloading provider-owned fields before changing the active workspace.

### 4.2 PlatformDefinition

Domain/PlatformDefinition.cs defines platform IDs, display names and accepted ROM extensions. RomScanner uses these definitions to identify platforms from file extensions and constrain directory scanning.

The current catalogue covers console, handheld, arcade, computer, engine/homebrew and other systems. Examples include NES/SNES/N64, Game Boy family, DS/3DS, GameCube/Wii/Wii U/Switch, PlayStation family, Sega systems, MAME arcade, Atari, Amiga, MSX, DOS/Windows, ScummVM, Arduboy, EasyRPG, PICO-8, OpenBOR, TIC-80 and N-Gage.

Platform aliases used for directory recognition and provider lookup are separate from provider-specific platform IDs. A GMM platform ID must not be sent to a provider unless that provider explicitly uses the same identifier.

### 4.3 ROM scan and hashes

- RomScanner enumerates files in the selected ROM directory and filters them using platform extension definitions.
- Directory aliases and extension detection help infer the platform; the user can confirm or change it in the UI.
- Each scanned item becomes a GameMetadata object with its full ROM path, filename, size and platform ID.
- HashService.ComputeAllAsync computes CRC32, MD5 and SHA-1 in one sequential file read and returns the exact byte size.
- Hashes are used where a provider supports hash-based identification; filename/title search remains a fallback.

Container readers are provider/platform-specific. For example, GameTDB artwork lookup can extract Wii/GameCube disc identifiers and NDS/3DS game identifiers from supported image formats. This does not mean every provider reads every ROM container.

## 5. Provider catalogue and scraping workflows

### 5.1 Provider availability

SourceProviderCatalog.All is the authoritative provider list; SourceProviderCatalog.Available filters to selectable providers.

| Provider | v1.0.0 status | Credentials / scope |
|---|---|---|
| ScreenScraper | Enabled | GMM application developer credentials in official builds; personal member account optional |
| TheGamesDB | Enabled | User API key |
| LaunchBox | Enabled | No user API key; local database index |
| ArcadeDB | Enabled | No user API key; compatible MAME arcade ROM-set names |
| GitHub Raw | Enabled | Public Libretro Thumbnails artwork |
| SteamGridDB | Enabled | User API key |
| Steam | Enabled | Public Steam store lookup |
| GOG | Enabled | Public GOG store lookup |
| GameTDB | Enabled | Public artwork lookup |
| IGDB | Disabled / unverified | Client code exists; unavailable in UI |
| MobyGames | Disabled / unverified | Client code exists; unavailable in UI |
| HFSDB | Not integrated | Catalogue entry only; no active client |

The provider dropdown is filtered by platform support:

- GameTDB: nds, 3ds, wii and gc.
- ArcadeDB: arcade.
- Steam and GOG: dos, scummvm and windows.
- Other enabled providers are not restricted by this particular platform filter.

A provider appearing in source code does not mean it is enabled or verified. The catalogue availability flag controls whether it can be selected.

### 5.2 Provider-specific and shared responsibilities

Provider clients own API authentication, provider platform mapping, query construction, response parsing, native IDs/hash lookup, candidate selection, media category mapping and provider-specific request pacing.

Shared infrastructure includes:

- GameNameMatcher for common title normalization, candidate generation, scoring and runner-up comparison.
- ProviderPlatformMappings for provider-specific IDs and aliases.
- RegionVersionPriority for provider-specific region/version preferences.
- NetworkHttpClientFactory for HTTP clients and configured proxies.
- AppPaths for provider-isolated output paths.

MainForm selects the client and invokes it. This is explicit provider dispatch, not a dynamically loaded plugin architecture.

### 5.3 ScreenScraper workflow

ScreenScraper has a dedicated lookup and batch workflow:

1. Load settings and construct ScreenScraperClient.
2. If a personal member account is configured, query account quota and configure request rate from returned limits.
3. Without member credentials, skip member quota lookup and use the conservative single-worker path.
4. Resolve the ScreenScraper system ID from the provider system catalogue; the client caches the system catalogue.
5. For each selected ROM, perform provider lookup using hash, filename or title paths as applicable.
6. Record match diagnostics, including match method, matched title, score and runner-up score.
7. Apply selected metadata fields unless the user has already localized the title or description.
8. Download selected media categories into the ScreenScraper provider directory.
9. Prompt to save the current provider's gamelist when metadata was successfully obtained.

Batch concurrency follows the member account's authorized thread count when available, clamped to 1–8. Without member credentials it is single-threaded. Quota/rate-limit failures cancel the linked worker batch.

ScreenScraper application developer credentials are read from assembly metadata populated by the official build workflow. They identify the GMM application; they are not server-side secrets and may be extracted from a distributed desktop application.

### 5.4 Other provider workflow

Other enabled providers use MainForm's external-provider workflow:

1. Prepare the selected provider workspace.
2. Load settings and create the provider-specific client.
3. Initialize provider-specific resources when needed, such as LaunchBox's local database.
4. Search or look up selected games using the provider's API and platform mapping.
5. Apply the selected candidate/result to the in-memory game record.
6. Download available provider media into that provider's own directory.
7. Apply provider-specific pacing and stop behavior for service errors.
8. Prompt to save the provider's gamelist if metadata was successfully obtained.

Current dispatch includes TheGamesDB, ArcadeDB, LaunchBox, SteamGridDB, Steam, GOG and artwork-only providers. IGDB/MobyGames branches remain in code but are not selectable while disabled in the catalogue.

The external workflow is primarily sequential. The retained IGDB candidate-search branch uses up to four parallel workers, but IGDB is currently disabled. Do not infer that all active providers run concurrently.

## 6. Shared game-name matching

GameNameMatcher provides reusable title-matching primitives:

1. Build search terms from the ROM/game title and platform context.
2. Generate title candidates, including normalized/original variants and safe release-tag handling.
3. Normalize Unicode, case, punctuation and spacing for comparison.
4. Generate bounded token-prefix search variants where useful.
5. Reject implausible candidates.
6. Score candidates using string/token similarity.
7. Select the best candidate while retaining the runner-up score for ambiguity decisions.

Provider-native exact paths remain first-class and should not be replaced by fuzzy search: ROM hashes, provider game IDs, exact filenames, exact normalized titles, provider autocomplete/search results, and provider-specific alternate-title databases.

### 6.1 Integration status

- ScreenScraper has provider-specific hash/title matching and emits match-method diagnostics.
- SteamGridDB uses normalized exact-title priority and shared GameNameMatcher scoring for fallback candidates. Ambiguous results are not automatically treated as correct.
- GitHub Raw uses exact filename probes first, then enumerates available repository filenames and ranks fallback candidates with the shared matcher.
- LaunchBox has its own local indexed database and canonical/alternate-title matching, with safeguards against short-prefix false positives.
- TheGamesDB, ArcadeDB, Steam, GOG and GameTDB retain provider-specific lookup paths; shared helpers are used only where the code explicitly calls them.

There is no single universal matching pipeline that every provider follows. Shared matching means common title-comparison primitives are used by integrated fallback paths while provider-native identification remains intact.

ProviderPlatformMappings contains provider-specific platform IDs and aliases. GMM platform IDs are stable internal identifiers. Different providers may use different IDs for the same system; mappings must remain provider-scoped.

## 7. Arcade MAME name index

MameMachineIndex loads the compressed embedded resource at Resources/MameMachineIndex.json.gz.

The index is generated by tools/build_mame_index.py from the MAME 0.289 full driver XML. The build process verifies the upstream archive checksum before generating the compressed JSON index. The Windows workflow stages the resource before compilation, and the application embeds it in the main assembly.

Runtime behavior:

- No MAME database download is required.
- Arcade ROM-set short names can be resolved to machine titles.
- Parent/clone and search-title candidates can be used by provider-specific arcade fallback paths.
- The index is a name-resolution aid, not a guarantee that every ROM set exists in a metadata provider.

See MAME-DATA-NOTICE.md for attribution and data information.

## 8. Gamelist and media persistence

### 8.1 Durable workspace

The current user-facing durable workspace is the provider-specific gamelist.xml plus its media files. The active provider's data is loaded into the in-memory GameMetadata list when switching workspaces.

MetadataJsonStore exists as a JSON serialization utility, but it is not the main persistence path used by the current main-window scraping workflow. Do not document a separate persistent metadata JSON database as part of the normal v1.0.0 workflow.

### 8.2 GamelistXmlStore

GamelistXmlStore is responsible for:

- Secure XML loading with DTD processing prohibited and no external XML resolver.
- Importing existing ES-DE game entries into scanned ROM records.
- Matching imported entries by unique full path first, then by unique filename as a conservative fallback.
- Preserving localized title/description flags during import.
- Reading legacy media tags on import for compatibility.
- Exporting game metadata fields and the GMM provider-metadata marker.
- Updating localized name/description fields in an existing gamelist.
- Applying the ES-DE description line-break adaptation operation.
- Creating a timestamped backup before replacing an existing gamelist.
- Writing to a temporary file and replacing the destination after successful serialization.

The current export writes a relative path containing the ROM filename and exports name, description, developer, publisher, release date, genre, players, rating and gmm_metadata. It does **not** export media tags in the normal export method. Legacy media tags can still be read when importing existing XML.

The XML store normalizes ES-DE date, genre and rating values. ScreenScraper ratings are normalized from its 0–20 scale into the ES-DE 0.0–1.0 rating representation.

### 8.3 Safe writes and backups

Gamelist replacement uses a same-directory temporary file, creates a backup of the existing XML, then moves the temporary file into place. The backup naming convention is:

    gamelist-YYYYMMDD-HHMMSSbackup.xml

### 8.4 Media layout and naming

Media is stored under the active provider directory and a normalized category folder. The ROM basename is used as the media filename; ordinary media categories do not append category suffixes such as -image, -marquee, -video or -titlescreen.

Bezel assets preserve aspect-ratio distinction using -bezel-4-3 and -bezel-16-9 naming. A provider only exposes media categories that its catalogue and implementation support. ArcadeDB does not expose a Bezel category.

Media download logic checks for an existing file only inside the active provider's media directory. ScreenScraper downloads use selected media definitions and response markers; external provider downloads use URLs returned by that provider. Temporary download files are transaction-safety artifacts, not a persistent resource cache.

## 9. Network and provider-specific caches

### 9.1 HTTP clients and proxy

NetworkHttpClientFactory constructs configured HTTP clients and applies the user's proxy configuration. Supported proxy modes include HTTP/HTTPS and SOCKS5. Proxy server host and port are stored separately; credentials are assigned through proxy credential support rather than embedded in the proxy URI.

Not every client necessarily uses an identical request strategy or shares one long-lived HttpClient; the factory is common infrastructure used by provider and media operations.

### 9.2 LaunchBox local index

LaunchBoxClient downloads/imports the official LaunchBox metadata database into a local SQLite index.

Cache initialization includes a cache-directory lock to coordinate separate GMM processes, in-process synchronization, unique staging files, database validation, atomic publication of the completed database, and cleanup of temporary files on failure.

The local SQLite index is provider infrastructure/cache, not a cross-provider metadata workspace. It must not be confused with a GMM-wide resource cache.

### 9.3 ArcadeDB response cache

ArcadeDbClient contains a small local response cache and request pacing. It is intended for compatible MAME arcade ROM-set short names. Keep request volume conservative and do not treat the provider as a generic console metadata service.

## 10. Settings and credentials

### 10.1 Settings

SettingsStore reads and writes conf/gui-settings.json. The settings model includes UI language, translation target language, last ROM folder and platform, output-folder setting, provider enablement and last-selected provider, provider-specific media/data categories, provider-specific region/version priorities, API credentials, and proxy settings.

Settings writes are serialized through a process-wide SemaphoreSlim gate and written atomically. The general settings save path preserves the latest ROM-folder and platform values so an older settings-dialog snapshot does not overwrite a more recent scan selection.

### 10.2 Credential protection

User-supplied API credentials and proxy passwords are protected with Windows DPAPI through CredentialProtection. The plaintext credential dictionary and proxy password are excluded from normal JSON serialization; encrypted payloads are stored in the settings file.

DPAPI protection is scoped to the Windows user context. Credentials are not designed to be portable across Windows user profiles. Older plaintext credential settings are migrated into protected storage when loaded.

ScreenScraper application developer credentials are a separate build-time mechanism: the official workflow reads repository Actions Secrets and embeds the values as assembly metadata. This keeps them out of source control but does not make them secret from users of the distributed application.

## 11. Localization

The main application uses .NET resource files:

- Strings.resx — Simplified Chinese source.
- Strings.zh-TW.resx — Traditional Chinese.
- Strings.en.resx — English.

UiText is the runtime access layer. Semantic resource keys are preferred for new UI text. Legacy phrase-based call sites remain supported through Localization/legacy-map.json and Legacy_#### compatibility keys while migration continues.

The standalone launcher is compiled separately and uses the small LauncherText catalogue in src/Launcher/Launcher.cs. Its language handling is independent of the main application's .NET resource manager.

scripts/Validate-Localization.ps1 runs in the Windows build before compilation. It validates resource XML, key parity, missing/unknown keys, legacy-map consistency, literal resource-key references, format placeholders and source-code Chinese string coverage. Localization validation does not call online translation services.

See LOCALIZATION.md.

## 12. Video playback

WebView2VideoPlayer is a shared WinForms control hosted by MainForm.

- It initializes a single WebView2 instance.
- It loads a small HTML document containing an HTML5 video element.
- Local video files are exposed through a WebView2 virtual-host-to-folder mapping using a virtual HTTPS hostname.
- Changing the mapped media folder reloads the player document so its resource loader uses the current mapping.
- Clicking the video stage toggles play/pause; there is no separate pause/resume/stop toolbar.
- Switching games stops and clears the current source.
- The player logs response status, content type, playback capability and media errors.
- The WebView2 instance is disposed with the player control.

The application does not use VLC/LibVLCSharp, MFPlay or FFmpeg as alternate playback backends. Playback targets H.264/AVC1-compatible media supported by the installed WebView2 runtime and underlying Windows media stack. This does not guarantee that every MP4 encoding/audio profile will play on every Windows installation.

## 13. Local RomNameCN and Gemini translation

### 13.1 RomNameCN

RomNameCnStore loads platform-specific CSV files from the package-root RomNameCN directory and applies local title matching. It normalizes ROM filenames and common region/colon/hyphen variations.

- Matching is local; no network request is made.
- Data is bundled into the release package by the Windows build workflow.
- Arcade title tables include arcade.csv, cps1.csv, cps2.csv and cps3.csv.
- There is no in-app online dataset download/update feature.

### 13.2 Gemini translation

GeminiTranslationClient sends selected game-description text to the Google Gemini API using the user's configured API key/model. The selected target language is independent of the UI language. The translation target setting is stored separately from UiLanguage.

Translation is not the same operation as local RomNameCN title matching. It is a network operation and sends the selected description text to Google.

## 14. Build and release architecture

The official workflow is .github/workflows/windows-build.yml.

### 14.1 Build sequence

1. Check out the repository.
2. Check out the bundled MAME index and RomNameCN datasets from main into a staging directory.
3. Copy the compressed MAME index into the main project's embedded-resource location.
4. Validate localization resources and source strings.
5. Install the .NET 8 SDK.
6. Restore and build GameMetadataManager.sln.
7. Publish the main application for win-x64, self-contained, with PublishSingleFile=false.
8. Inject ScreenScraper application developer credentials into assembly metadata from GitHub Actions Secrets.
9. Remove PDB files and unused satellite language folders.
10. Compile the separate launcher with the Windows .NET Framework C# compiler, embedding splash and localization resources.
11. Optionally Authenticode-sign GMM-owned binaries only if a trusted certificate is configured. No such certificate was configured for v1.0.0.
12. Create the package layout and copy RomNameCN CSV datasets.
13. Generate the per-file SHA-256 manifest, create the ZIP, and validate manifest entries, ZIP entries, required files and CSV presence.
14. For tag releases or a manual dispatch with a release tag, install Cosign, sign and verify the ZIP using Sigstore keyless signing.
15. Upload the unpacked build artifact and publish/update Release assets.

### 14.2 Release assets and trust model

Official v1.0.0 release assets:

- GameMetadataManager-win-x64.zip
- GameMetadataManager-win-x64.zip.sha256
- GameMetadataManager-win-x64.zip.sigstore.json

Sigstore keyless signing uses GitHub Actions OIDC, Fulcio and Rekor. It verifies artifact integrity and workflow identity. It is not Windows Authenticode signing and does not establish Windows SmartScreen reputation.

The workflow can upload/replace assets when the target GitHub Release already exists; it creates a Release only when one is not present.

See CODE_SIGNING_POLICY.md.

## 15. Privacy and security boundaries

- GMM has no advertising, analytics or telemetry feature.
- Normal metadata lookup sends identifiers such as game titles, ROM filenames, platform IDs and provider-supported hashes; it does not upload ROM file contents as part of the normal lookup workflow.
- Media downloads retrieve assets from provider-returned URLs.
- Gemini translation sends selected description text to Google.
- User API credentials and proxy passwords are protected locally with Windows DPAPI.
- ScreenScraper application developer credentials embedded in a desktop build may be extracted by a determined user; they are not server-side secrets.
- Provider quotas, API behavior and privacy terms are controlled by third parties and can change.

See PRIVACY.md.

## 16. Implementation boundaries

1. **Provider dispatch is explicit, not plugin-based.** Adding a provider requires its client plus integration with settings, availability, platform support, matching, media mapping and UI orchestration.
2. **Provider isolation is per platform and provider.** Do not introduce shared media or gamelist paths between providers.
3. **Matching is shared selectively.** Keep provider-native hash/ID/exact-name paths; integrate shared fuzzy scoring only where candidate retrieval requires it.
4. **The gamelist is the primary durable game workspace.** Do not assume a persistent metadata JSON database is used by the current scraping UI.
5. **Media tags are import compatibility, not current normal export.** The current XML export emits metadata fields and gmm_metadata, not media paths.
6. **WebView2 is the only video backend.** Do not reintroduce VLC, MFPlay or FFmpeg as hidden fallbacks.
7. **RomNameCN is offline/local.** Gemini description translation is a separate online feature.
8. **Disabled provider clients are not verified features.** IGDB and MobyGames remain disabled; HFSDB is not integrated.
9. **Build success is not a substitute for user-environment testing.** Provider APIs, codecs, quotas, proxies and ROM formats still need representative regression tests.

## 17. Key source references

- [MainForm.cs](../src/GameMetadataManager/MainForm.cs)
- [Program.cs](../src/GameMetadataManager/Program.cs)
- [GameMetadata.cs](../src/GameMetadataManager/Domain/GameMetadata.cs)
- [PlatformDefinition.cs](../src/GameMetadataManager/Domain/PlatformDefinition.cs)
- [SourceProviderCatalog.cs](../src/GameMetadataManager/SourceProviderCatalog.cs)
- [AppPaths.cs](../src/GameMetadataManager/Services/AppPaths.cs)
- [GameNameMatcher.cs](../src/GameMetadataManager/Services/GameNameMatcher.cs)
- [ProviderPlatformMappings.cs](../src/GameMetadataManager/Services/ProviderPlatformMappings.cs)
- [GamelistXmlStore.cs](../src/GameMetadataManager/Services/GamelistXmlStore.cs)
- [SettingsStore.cs](../src/GameMetadataManager/Services/SettingsStore.cs)
- [NetworkHttpClientFactory.cs](../src/GameMetadataManager/Services/NetworkHttpClientFactory.cs)
- [WebView2VideoPlayer.cs](../src/GameMetadataManager/Services/WebView2VideoPlayer.cs)
- [Windows build workflow](../.github/workflows/windows-build.yml)
