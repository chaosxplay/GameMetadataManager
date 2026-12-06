# Privacy policy

Last updated: 2026-12-06

Game Metadata Manager (GMM) is a Windows desktop application for managing video-game metadata and media. This policy describes the network activity of the application.

## No telemetry

GMM does not intentionally run advertising, analytics, or telemetry services. It does not send usage statistics or diagnostic reports to a GMM-operated server.

## Network requests initiated by the user

GMM connects to third-party services only when the user invokes a feature that requires them or enables the corresponding data update:

- **ScreenScraper:** When the user tests an account, searches for games, or downloads media, GMM sends the API request data required by ScreenScraper. Depending on the operation, this can include the configured ScreenScraper account credentials, GMM developer credentials, platform/system identifiers, ROM filenames, file sizes, and ROM hashes (CRC32, MD5, and SHA-1). ScreenScraper's own privacy policy and terms apply to its service.
- **TheGamesDB:** When the user searches for a game or downloads its media, GMM sends the search title, the selected TheGamesDB platform identifier, and the user's TheGamesDB API key to TheGamesDB. The API key is stored locally using Windows DPAPI.
- **Arcade Italia Arcade Database (ArcadeDB):** When the user scrapes an Arcade ROM, GMM sends the MAME ROM-set short name (the ROM filename without its extension) to the ArcadeDB scraper service. No API key is required. This provider is intended for compatible MAME arcade ROM sets, not general home-console ROMs.
- **IGDB:** When the user searches for a game, GMM sends the search title and the configured Twitch application Client ID. It obtains an OAuth access token using the user's Client Secret and sends the token with the IGDB API request. Client credentials are stored locally using Windows DPAPI.
- **MobyGames:** When the user searches for a game or retrieves its details, GMM sends the search title, the selected platform context, and the user's MobyGames API key to MobyGames. The API key is stored locally using Windows DPAPI. MobyGames API access requires an active subscription.
- **Google Gemini API:** When the user starts game-description translation, GMM sends the selected game-description text and the API request (including the API key configured by the user) to Google's Gemini API. Google's terms and privacy policy apply.
- **RomNameCN data:** When the user first uses the local ROM-name matching feature or requests a data refresh, GMM downloads the relevant public CSV data from the upstream RomNameCN GitHub repository. The request is made to GitHub.
- **Configured network proxy:** If the user configures a proxy, applicable requests are routed through that proxy. The proxy operator may be able to observe connection metadata and, depending on proxy configuration and TLS handling, other information.

GMM does not send ROM files themselves to these services as part of the documented hash/name lookup workflow. Users should review each provider's own privacy terms before using its services.

## Local data and credentials

- GMM stores settings and user-provided service credentials locally.
- Account credentials and the Gemini API key are protected using Windows DPAPI for the current Windows user profile.
- The application may store game metadata, downloaded media, logs, and backup copies of gamelist files in the local folders described in the README.
- Users control these local files and can remove them manually.

## Contact

For questions about this policy or GMM's network behavior, open an issue in the public repository:

https://github.com/chaosxplay/GameMetadataManager/issues
