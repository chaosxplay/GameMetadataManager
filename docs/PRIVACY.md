# Privacy Policy

Last updated: 2026-12-24

Game Metadata Manager (GMM) is a portable Windows desktop application for scanning ROM directories, retrieving game metadata and media, editing provider-specific game lists, and optionally translating game descriptions. This policy describes the application's local data handling and network activity.

## No advertising, analytics, or telemetry

GMM does not include advertising, analytics, or telemetry features. It does not send usage statistics or diagnostic reports to a GMM-operated server. Runtime logs are stored locally in the application's data directory.

## Network connections and information sent

GMM connects to third-party services when the user invokes a feature that requires the connection. This includes online description translation through Google Gemini, Baidu General Text Translation, or Baidu LLM Text Translation. Depending on the selected provider and operation, requests may include a game title, ROM filename, platform identifier, ROM hash, provider-specific game ID, API credential, or requested media URL. The exact information varies by provider.

- **ScreenScraper:** Account tests, game searches, and media downloads communicate with the ScreenScraper API. Depending on the operation, requests can include the user's ScreenScraper account credentials, GMM application developer credentials, platform/system identifiers, ROM filename, file size, and ROM hashes (CRC32, MD5, and SHA-1). Media is downloaded from the URLs returned by the service. For ZIP ROMs, ScreenScraper retains its archive-level ZIP hash/size behavior. ScreenScraper's own privacy policy and terms apply.
- **TheGamesDB:** Game searches and media requests can send the search title, selected TheGamesDB platform identifier, and the user's TheGamesDB API key. The API key is stored locally using Windows DPAPI.
- **LaunchBox:** GMM retrieves LaunchBox's public metadata database archive and associated media. Requests are made to LaunchBox's metadata and image hosting services. The local ROM/game title is used to identify a matching entry; the ROM file itself is not uploaded.
- **ArcadeDB (Arcade Italia Arcade Database):** When scraping a supported arcade ROM, GMM sends its MAME ROM-set short name (the ROM filename without its extension) to the ArcadeDB scraper service. No user API key is required. This provider is intended for compatible MAME arcade ROM sets, not general home-console ROMs.
- **GitHub Raw / Libretro Thumbnails:** GMM may query the GitHub API to inspect public Libretro Thumbnails repository contents and candidate filenames, then retrieve artwork from GitHub's raw content hosting. Requests can disclose the requested platform/repository and ROM/game filename. No user API key is required for the public resources used by GMM.
- **SteamGridDB:** Searches and artwork requests send the game title or selected SteamGridDB game identifier and the user's SteamGridDB API key to SteamGridDB. The API key is stored locally using Windows DPAPI.
- **Steam:** GMM queries Steam's public store search and app-details endpoints. Requests can include the game search title or Steam application ID. No user Steam account login is required by GMM's lookup workflow.
- **GOG:** GMM queries GOG's public product search and product-details endpoints. Requests can include the game search title or GOG product identifier. No user GOG account login is required by GMM's lookup workflow.
- **GameTDB:** When retrieving artwork, GMM requests images from GameTDB using the relevant console/platform and game identifier. The request reveals the requested resource identifier to GameTDB.
- **Google Gemini API:** When the user starts description translation, GMM sends the selected game-description text, requested model/translation operation, and the user's Gemini API key to Google's Gemini API. Google's terms and privacy policy apply.
- **Configured network proxy:** If a proxy is configured, applicable requests are routed through it. The proxy operator may observe connection metadata and, depending on proxy configuration and TLS handling, other information.

Provider coverage, API behavior, request limits, and privacy terms are controlled by the respective third-party services and may change. Users should review each provider's current terms and privacy policy before using it.

## ROM files are not uploaded for normal lookup

GMM's normal metadata lookup workflow sends identifiers such as filenames, titles, platform IDs, and (where supported) ROM hashes. ZIP archives are inspected locally without extracting files into the ROM directory: the outer archive filename is the primary title, and a single contained ROM may be used as a fallback. For providers using the shared hash path, a single-ROM ZIP may be hashed as its decompressed payload; multi-file sets retain archive-level identity. ScreenScraper keeps its existing archive-level ZIP hash/size behavior. GMM does not upload ROM file contents as part of the documented title/hash lookup process. Media downloads retrieve files from the selected provider's hosting service.

## Local data and credentials

- Application settings, provider preferences, logs, game metadata, downloaded media, and XML backups are stored locally in the GMM data folders.
- User-provided service credentials and proxy passwords are protected with Windows Data Protection API (DPAPI) for the current Windows user profile. They are not designed to be portable between different Windows user accounts.
- ScreenScraper application developer credentials used by official builds are injected during the GitHub Actions build. Because those credentials are included in a distributed desktop application, a determined user may extract them. They must not be treated as confidential client-side secrets.
- The RomNameCN CSV datasets and MAME machine-name index are bundled with the application/package. RomNameCN matching is performed locally; GMM does not download or update RomNameCN data at runtime. Arcade title matching reads the bundled `arcade.csv` dataset locally.
- GMM does not automatically synchronize metadata or translations between different providers. Each provider's game list and media remain separate.

Users control local files and may remove them manually. Deleting the application folder also deletes data stored only in that folder, unless it has been backed up elsewhere.

## GitHub Actions release signing

Official release ZIP files may be signed using Sigstore keyless signing through GitHub Actions OIDC. This publishes artifact-signing metadata, including the workflow identity and artifact digest, to the public Sigstore transparency log (Rekor). The signing operation does not include GMM users' ROM paths, API credentials, game lists, or local application data. See [Code Signing Policy](CODE_SIGNING_POLICY.md).

## Contact

For questions about this policy or GMM's network behavior, open an issue in the public repository:

https://github.com/chaosxplay/GameMetadataManager/issues
