# Game Metadata Manager

**游戏资料管理器** — A standalone Windows application for scraping and managing video game metadata and media from multiple sources.

## Project goals

- Scan ROM folders and identify platforms and games.
- Match games using file hashes, names, and platform information.
- Retrieve game metadata and media directly from supported source APIs.
- Keep each metadata source's records and media separate.
- Generate ES-DE-compatible `gamelist.xml` files and media folders.
- Support incremental media downloads by source, game, and media category.

## Technology

- C# / .NET 8
- Windows Forms
- Windows x64

This project is independent of Skyscraper and will implement its own API clients, matching pipeline, media management, and ES-DE export.

## Terminology

| English | Chinese |
|---|---|
| Game Metadata | 游戏资料 |
| Metadata Management | 游戏资料管理 |
| Metadata Source | 资料来源 |
| Metadata Editor | 游戏资料编辑器 |
| Fetch Metadata | 获取资料 |
| Update Metadata | 更新资料 |

## Initial development status

The application currently includes ROM scanning, editable game metadata, JSON and ES-DE XML import/export, context actions, local settings, and Windows DPAPI-protected API credentials. It can calculate CRC32, MD5, and SHA-1 in one sequential file pass, retrieve the ScreenScraper system catalogue, configure explicit platform-to-system ID mappings, and perform a hash-and-size based lookup for the selected ROM. Metadata lookup is currently a selected-game workflow; batch scraping, robust localized field mapping, and media downloads remain in development.

## ScreenScraper integration requirements

ScreenScraper's official WebAPI documentation states that its API may be integrated into applications that are free and distributed; other distribution models require prior authorization from ScreenScraper. Developers must contact ScreenScraper through its forum to obtain application developer credentials. API requests use HTTPS GET endpoints and support JSON or XML responses. The service enforces per-user request quotas and concurrency limits, so GMM will throttle requests and handle quota responses rather than launching unrestricted parallel scraping.

Configure only your personal account in **资料来源 → 来源与网络设置**:

- `ScreenScraper.UserName`
- `ScreenScraper.UserPassword`

The application developer ID and password identify GMM itself, not the individual user. Official release builds can receive these values from the repository's GitHub Actions Secrets named `GMM_SCREENSCRAPER_DEVELOPER_ID` and `GMM_SCREENSCRAPER_DEVELOPER_PASSWORD`; ordinary users do not need to apply for or enter them. Repository maintainers should add the two values under **Settings → Secrets and variables → Actions**. Never commit them to source code.

For security, note that any credential embedded in a distributed desktop executable can potentially be extracted by a determined user. Build-time secrets keep the values out of the public source repository and build logs, but they are not equivalent to a server-side credential relay. A relay service would be required if the developer pair must remain confidential after distribution.

Personal account credentials are protected with Windows DPAPI in the current Windows user profile. Do not share the generated settings file as a way to transfer credentials to another Windows account.

## Network proxy

The network settings support direct connections, HTTP proxies, HTTPS proxies, and SOCKS5 proxies. Enter the proxy server IP/URL and port in two separate fields, followed by the optional username and password (for example, server `127.0.0.1`, port `7890` for an HTTP proxy, or port `1080` for SOCKS5). Proxy credentials are kept separate from the address; the password is protected with Windows DPAPI and is not written to the settings JSON in plaintext. The same proxy configuration is used by ScreenScraper account tests, system catalogue downloads, metadata lookups, and media downloads. SOCKS5 authentication is passed through the proxy credential interface rather than embedded in the proxy URL.

Before looking up a ROM, GMM retrieves ScreenScraper's system catalogue and resolves the matching system ID automatically. Users do not need to maintain a platform-ID mapping table. GMM does not assume that ES-DE platform IDs and ScreenScraper system IDs are interchangeable. Select a game and use **ScreenScraper 查询所选**; the lookup sends CRC32, MD5, SHA-1, ROM filename, platform system ID, and exact byte size. The API integration has not yet been validated against a live account with real developer credentials.

After a successful match, select **下载所选游戏媒体** to download cover art, screenshots, title screens, wheel logos, marquees, fan art, preview videos, and PDF manuals. Downloads are stored under the configured media output folder, grouped by GMM platform; if no output folder is configured, GMM creates a `media` folder beneath the scanned ROM root. The resulting local paths are written to the game's media metadata and can be included when exporting an ES-DE gamelist. Media download requests are currently performed sequentially. The initial media set uses the EU manual variant and the standard ScreenScraper media identifiers.

## Build

Open `GameMetadataManager.sln` with Visual Studio 2022 (with the .NET desktop development workload), or run:

```powershell
dotnet build GameMetadataManager.sln -c Release
```



## Runtime directory layout

GMM keeps its working data beside the top-level `GMM.exe`, following the directory convention used by SkyscraperGUI. The launcher starts the application from the sibling `App` directory, while the application resolves the parent package directory as its data root.

```text
GMM/
├── GMM.exe
├── App/
│   └── GameMetadataManager.exe
├── conf/
│   └── gui-settings.json
├── GameData/
│   └── <platform>/
│       ├── covers/
│       ├── screenshots/
│       ├── titlescreens/
│       ├── wheels/
│       ├── marquees/
│       ├── fanart/
│       ├── videos/
│       ├── manuals/
│       └── gamelist.xml
└── RomNameCN/
    └── <platform>.csv
```

- `conf/gui-settings.json` stores persistent settings, platform mappings, and DPAPI-protected credentials. Runtime logs are written to `conf/Logs/`. No API secret is committed to the repository.
- `GameData/` is the default media output root. ScreenScraper uses `GameData/<platform>/`; secondary metadata providers will use their own source-named subdirectories so their media and gamelists remain independent.
- Media categories are stored in separate subfolders under each platform.
- `RomNameCN/` is reserved for platform ROM-name translation CSV files. CSV acquisition and the manual update workflow will be wired into the localization feature.
- These directories are resolved relative to the package root, not the current working directory or the ROM scan folder.
