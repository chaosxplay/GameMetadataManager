# Game Metadata Manager

**游戏资料管理器（GMM）** 是一款面向 Windows x64 的开源游戏资料管理工具，用于扫描 ROM、获取和整理游戏资料与媒体，并管理 ES-DE 的 `gamelist.xml`。

<details>
<summary>版本信息</summary>

- 当前版本：**v0.2.0**
- 运行平台：Windows x64
- 开源协议：GPL-3.0
- 当前已接入资料源：**ScreenScraper（SS）**

</details>

## 功能概览

- 扫描 ROM 目录，自动识别或手动指定游戏平台。
- 通过 ScreenScraper 查询游戏资料，支持单个游戏及批量处理。
- 下载封面、截图、标题画面、Logo、视频等游戏媒体。
- 管理游戏列表和资料，导入、编辑及保存 ES-DE `gamelist.xml`。
- 使用 RomNameCN 匹配游戏中文名称。
- 使用 Gemini 翻译游戏简介，并适配 ES-DE 简介显示。
- 配置网络代理，查看运行日志；保存 XML 前自动备份。

**资料源说明：** v0.1.0 目前只有 ScreenScraper 已完成接入和配置。其他资料源尚未在此版本中提供，后续版本再逐步扩展。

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

## Application workflow

主界面采用左侧导航和底部运行日志布局，包含 **游戏刮削、游戏列表、中文化、资料来源、网络设置** 五个页面。游戏刮削页面负责选择 ROM 目录、识别或指定平台以及执行单个或批量刮削；游戏列表页面用于查看和编辑资料、管理 ES-DE XML；中文化页面负责 RomNameCN 中文名称匹配及 Gemini 简介翻译；资料来源页面管理 ScreenScraper 账号；网络设置页面配置代理。应用支持取消正在执行的刮削或翻译任务，并保留已完成的结果。

GMM 可计算 CRC32、MD5 和 SHA-1，通过 ScreenScraper 系统目录解析平台 ID；哈希查询无结果时，可改用 ROM 文件名搜索并由用户确认候选项。批量查询会参考账号配额并控制请求节奏。媒体下载支持单个或批量游戏，默认跳过已存在文件，也可选择覆盖，并可取消任务。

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

Before looking up a ROM, GMM retrieves ScreenScraper's system catalogue and resolves the matching system ID automatically. Users do not need to maintain a platform-ID mapping table. GMM does not assume that ES-DE platform IDs and ScreenScraper system IDs are interchangeable; ambiguous or unsupported platforms are rejected instead of guessed. On the **游戏选择** page, **查询所选游戏** sends CRC32, MD5, SHA-1, ROM filename, platform system ID, and exact byte size. If the hash lookup has no result, GMM searches by a cleaned ROM filename and asks the user to select the correct candidate rather than silently choosing one. **开始批量查询** processes unmatched games sequentially, skips records that already have both ScreenScraper IDs, computes missing hashes, and uses account quota values (maxrequestsperdmin, maxrequestsperday, and maxrequestskoperday) to pace or stop requests. A stop control preserves completed matches. 当前版本已提供 ScreenScraper 查询和媒体下载功能；实际可用性仍取决于 ScreenScraper 服务状态、账号权限及其 API 配额。

After a successful match, **下载所选媒体** downloads the selected media categories for one game; **批量下载媒体** processes all matched games sequentially. Both support cover art, screenshots, title screens, wheel logos, marquees, fan art, preview videos, and PDF manuals. Downloads are stored under the configured output folder, grouped by GMM platform; the default output is the package's GameData/ directory. Existing media paths are skipped by default; the selection dialog can enable overwrite, in which case GMM sends the local media CRC32/MD5/SHA-1 so ScreenScraper can return CRCOK/MD5OK/SHA1OK when the remote file is unchanged. Batch media work can be cancelled, and completed files remain in place. The initial manual variant is EU.

## Windows release security and code signing

Windows CI 支持在配置可信代码签名证书后进行 Authenticode 签名。目前签名范围仅包括 GMM 自有的启动器和主程序文件，不包括随包提供的 .NET 运行时组件。 Signing uses SHA-256 and an RFC 3161 timestamp. To enable it, configure these repository Actions secrets:

- `GMM_CODESIGN_CERT_BASE64`: the Base64-encoded PFX code-signing certificate.
- `GMM_CODESIGN_CERT_PASSWORD`: the PFX password.

The private certificate file and password must never be committed to the repository or sent in chat. The workflow writes the PFX only to the temporary GitHub Actions runner and deletes it after signing. It verifies each signature before packaging. If the two secrets are absent, the workflow explicitly reports that the build is unsigned; it does not create a fake or self-signed public-trust signature.

发布压缩包附带 SHA-256 校验文件；GitHub Actions 临时构建产物保留 14 天。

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

## Uninstall

GMM is distributed as a portable ZIP package and does not use a system-wide installer. To uninstall it, close GMM and delete the folder where the archive was extracted. Back up any game data or configuration you want to keep before deleting that folder.

## License

Game Metadata Manager is licensed under the **GNU General Public License v3.0 (GPL-3.0)**. See [LICENSE](LICENSE) for the full license text.

## Code signing policy

GMM is preparing an application for free open-source code signing through the SignPath Foundation. The application is not yet approved, and current builds must not be described as SignPath-signed.

See the project's [Code signing policy](docs/CODE_SIGNING_POLICY.md) and [Privacy Policy](docs/PRIVACY.md) for signing roles, release controls, and network behavior.
