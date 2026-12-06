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

The application follows SkyscraperGUI's page-oriented workflow with a left navigation rail and five independent pages: **游戏选择**, **资料来源**, **游戏列表**, **中文化**, and **网络设置**. ROM directory selection, platform inference/manual entry, and selected or batch scraping actions live on 游戏选择; source credentials are managed on 资料来源; standalone ES-DE XML editing lives on 游戏列表; Gemini description translation and RomNameCN title matching live on 中文化; proxy configuration is embedded directly in 网络设置. A persistent runtime log is displayed along the bottom of the main window. It deliberately has no traditional top menu bar. The application includes ROM scanning, editable game metadata, ES-DE XML import/export, context actions, local settings, and Windows DPAPI-protected API credentials. It calculates CRC32, MD5, and SHA-1 in one sequential file pass; resolves ScreenScraper platform IDs from its system catalogue without a user-maintained mapping table; supports selected-game and sequential batch lookup; and falls back to a user-confirmed title search when a hash lookup misses. Batch lookup reads the account's quota counters, applies request pacing, skips already matched games, and stops on quota errors. Media downloads support selected games and batches, skip existing files by default, optionally refresh existing media using local media hashes, and can be cancelled.

## ScreenScraper integration requirements

ScreenScraper's official WebAPI documentation states that its API may be integrated into applications that are free and distributed; other distribution models require prior authorization from ScreenScraper. Developers must contact ScreenScraper through its forum to obtain application developer credentials. API requests use HTTPS GET endpoints and support JSON or XML responses. The service enforces per-user request quotas and concurrency limits, so GMM will throttle requests and handle quota responses rather than launching unrestricted parallel scraping.

Configure only your personal account in **资料来源页 → 资料源账号与凭据设置**:

- `ScreenScraper.UserName`
- `ScreenScraper.UserPassword`

The application developer ID and password identify GMM itself, not the individual user. Official release builds can receive these values from the repository's GitHub Actions Secrets named `GMM_SCREENSCRAPER_DEVELOPER_ID` and `GMM_SCREENSCRAPER_DEVELOPER_PASSWORD`; ordinary users do not need to apply for or enter them. Repository maintainers should add the two values under **Settings → Secrets and variables → Actions**. Never commit them to source code.

For security, note that any credential embedded in a distributed desktop executable can potentially be extracted by a determined user. Build-time secrets keep the values out of the public source repository and build logs, but they are not equivalent to a server-side credential relay. A relay service would be required if the developer pair must remain confidential after distribution.

Personal account credentials are protected with Windows DPAPI in the current Windows user profile. Do not share the generated settings file as a way to transfer credentials to another Windows account.

## Network proxy

Open **网络设置** from the left navigation to configure direct connections, HTTP proxies, HTTPS proxies, and SOCKS5 proxies directly in the main window. Enter the proxy server IP/URL and port in two separate fields, followed by the optional username and password (for example, server `127.0.0.1`, port `7890` for an HTTP proxy, or port `1080` for SOCKS5). Proxy credentials are kept separate from the address; the password is protected with Windows DPAPI and is not written to the settings JSON in plaintext. The same proxy configuration is used by ScreenScraper account tests, system catalogue downloads, metadata lookups, and media downloads. SOCKS5 authentication is passed through the proxy credential interface rather than embedded in the proxy URL.

Before looking up a ROM, GMM retrieves ScreenScraper's system catalogue and resolves the matching system ID automatically. Users do not need to maintain a platform-ID mapping table. GMM does not assume that ES-DE platform IDs and ScreenScraper system IDs are interchangeable; ambiguous or unsupported platforms are rejected instead of guessed. On the **游戏选择** page, **查询所选游戏** sends CRC32, MD5, SHA-1, ROM filename, platform system ID, and exact byte size. If the hash lookup has no result, GMM searches by a cleaned ROM filename and asks the user to select the correct candidate rather than silently choosing one. **开始批量查询** processes unmatched games sequentially, skips records that already have both ScreenScraper IDs, computes missing hashes, and uses account quota values (maxrequestsperdmin, maxrequestsperday, and maxrequestskoperday) to pace or stop requests. A stop control preserves completed matches. The API integration has not yet been validated against a live account with real developer credentials.

After a successful match, **下载所选媒体** downloads the selected media categories for one game; **批量下载媒体** processes all matched games sequentially. Both support cover art, screenshots, title screens, wheel logos, marquees, fan art, preview videos, and PDF manuals. Downloads are stored under the configured output folder, grouped by GMM platform; the default output is the package's GameData/ directory. Existing media paths are skipped by default; the selection dialog can enable overwrite, in which case GMM sends the local media CRC32/MD5/SHA-1 so ScreenScraper can return CRCOK/MD5OK/SHA1OK when the remote file is unchanged. Batch media work can be cancelled, and completed files remain in place. The initial manual variant is EU.

## Windows release security and code signing

The Windows CI workflow can Authenticode-sign the launcher and every EXE/DLL in the published application. Signing uses SHA-256 and an RFC 3161 timestamp. To enable it, configure these repository Actions secrets:

- `GMM_CODESIGN_CERT_BASE64`: the Base64-encoded PFX code-signing certificate.
- `GMM_CODESIGN_CERT_PASSWORD`: the PFX password.

The private certificate file and password must never be committed to the repository or sent in chat. The workflow writes the PFX only to the temporary GitHub Actions runner and deletes it after signing. It verifies each signature before packaging. If the two secrets are absent, the workflow explicitly reports that the build is unsigned; it does not create a fake or self-signed public-trust signature.

The package also contains `SHA256SUMS.txt`, listing SHA-256 hashes for the packaged files. CI artifacts are retained for 14 days.

A valid Authenticode signature identifies the publisher and detects post-signing modification, but does not guarantee immediate SmartScreen or Chrome Safe Browsing approval. Reputation and malware classification are separate services. If a clean, signed release is still flagged, submit the exact binary to the relevant vendor for review.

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

- `conf/gui-settings.json` stores persistent settings and DPAPI-protected credentials. Runtime logs are written to `conf/Logs/`. No API secret is committed to the repository.
- `GameData/` is the default media output root. ScreenScraper uses `GameData/<platform>/`; secondary metadata providers will use their own source-named subdirectories so their media and gamelists remain independent.
- Media categories are stored in separate subfolders under each platform.
- The **中文化** page accepts a Gemini API key and model name, stores the key with Windows DPAPI, applies a local RomNameCN title match first, and then translates non-Chinese game descriptions sequentially. On first use, supported platform CSV tables are downloaded from the upstream RomNameCN repository into the local `RomNameCN/` directory; **更新 RomNameCN 数据** refreshes those local tables. Translation results remain in memory until saved to the active `gamelist.xml` from **游戏列表**.\n- ScreenScraper media category selections are remembered separately in local settings, so the next download dialog starts with the last selected categories for that source.\n- `RomNameCN/<platform>.csv` contains local ROM-name translations. Use a UTF-8 CSV with a header row such as `rom,chinese_name`; the first column identifies the ROM filename (extension optional), and the second column contains the translated title. The **中文化页 → 应用中文名称到当前游戏列表** action applies matching files by platform ID. Save the updated XML afterward on **游戏列表页**. Duplicate conflicting names are skipped rather than guessed.
- These directories are resolved relative to the package root, not the current working directory or the ROM scan folder.


### 中文化页面平台选择

在中文化页面载入外部 `gamelist.xml` 后，可在页面顶部确认或手动指定游戏平台。平台信息会用于 RomNameCN 对照表选择及 Gemini 简介翻译；保存中文化结果时仅更新游戏名称和简介，保留原有媒体路径及其他资料。

## License

Game Metadata Manager is licensed under the **GNU General Public License v3.0 (GPL-3.0)**. See [LICENSE](LICENSE) for the full license text.

## Code signing policy

GMM is preparing an application for free open-source code signing through the SignPath Foundation. The application is not yet approved, and current builds must not be described as SignPath-signed.

See the project's [Code signing policy](docs/CODE_SIGNING_POLICY.md) and [Privacy Policy](docs/PRIVACY.md) for signing roles, release controls, and network behavior.
