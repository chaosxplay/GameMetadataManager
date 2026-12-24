# Game Metadata Manager (GMM)

**快速导航 / Quick links:** [简体中文](#简体中文) · [English](#english)

---

# 简体中文

**游戏资料管理器（Game Metadata Manager，简称 GMM）** 是一款面向 Windows x64 的免费开源便携式桌面应用，用于扫描和识别游戏 ROM、从多个资料来源获取游戏信息与媒体、管理游戏列表，并维护兼容 ES-DE 的 `gamelist.xml`。正式版采用 .NET 8 self-contained 发布，用户无需另行安装 .NET Runtime。

- **当前稳定版本：** [v1.3.0](https://github.com/chaosxplay/GameMetadataManager/releases/tag/v1.3.0)
- **立即下载：** [Windows x64 发行包](https://github.com/chaosxplay/GameMetadataManager/releases/download/v1.3.0/GameMetadataManager-win-x64.zip) · [全部版本与发行说明](https://github.com/chaosxplay/GameMetadataManager/releases)
- **完整发行说明：** [v1.3.0 简体中文 / English](docs/releases/v1.3.0.md)
- **开发与架构文档：** [开发指南](docs/DEVELOPMENT.md) · [软件架构](docs/ARCHITECTURE.md) · [平台映射](docs/PLATFORM_MAPPING.md)
- **运行平台：** Windows x64
- **技术：** C#、.NET 8、Windows Forms、WebView2
- **许可证：** [GNU GPL-3.0](LICENSE)
- **作者：** [chaosxplay](https://github.com/chaosxplay)

## v1.3.0 发布内容

- **双平台翻译服务：** 新增百度通用文本翻译和百度大模型文本翻译，保留 Gemini 翻译；各服务使用独立凭据配置。
- **Gemini 模型优化：** 仅保留 Gemini 3.1 Flash Lite 和 Gemini 3.5 Flash Lite，互为备用，并完善 RPM 限速和失败回退。
- **翻译设置优化：** 根据所选模型显示对应凭据，保留其他模型已保存的密钥，完善本地化名称、日志和界面布局。
- **MainForm 架构重构：** 将刮削、媒体、平台、ROM 扫描、列表编辑、简介翻译、设置及界面等职责拆分为独立模块和服务，降低耦合并保持行为兼容。
- **自动化测试扩展：** 覆盖 ScreenScraper 批量工作流、媒体下载与来源隔离、模糊搜索、平台解析、设置持久化、gamelist 导入和翻译客户端等场景。
- **CI 覆盖率报告：** 自动运行测试并生成 Cobertura 覆盖率报告。
- **刮削预览优化：** 修复窗口缩放时的卡片布局和多余水平滚动条。
## 主要功能

- **ROM 扫描与平台识别：** 扫描指定目录，识别或手动指定平台；支持单个、批量和多选游戏处理，并扩展平台别名与 ROM 扩展名识别。支持 ZIP 格式 ROM 容器，可根据压缩包内 ROM 文件扩展名辅助识别平台；读取压缩包内容时不会将 ROM 解压到原目录。
- **多来源资料刮削：** 支持 ScreenScraper、TheGamesDB、LaunchBox、ArcadeDB、GitHub Raw（Libretro Thumbnails）、SteamGridDB、Steam、GOG 和 GameTDB。不同来源提供的字段、媒体类别、平台覆盖和凭据要求各不相同。
- **统一名称匹配：** 通过名称规范化、平台别名、候选标题和模糊评分改善匹配，并在各资料来源间共用候选过滤规则；可区分带数字编号的不同续作，减少相似标题误匹配。文件名中的 `(Chinese)`、`(CHS)`、`(繁体中文)` 等汉化/语言标记不会干扰游戏名称匹配。街机 ROM 可结合 MAME machine name index 进行名称回退匹配。
- **来源数据独立：** 每个资料来源分别保存自己的 metadata、媒体文件、简介翻译和 `gamelist.xml`。切换来源不会自动把另一来源的资料或翻译复制过来，也不会让不同来源的媒体互相覆盖。
- **媒体下载与管理：** 按 ROM 文件名保存媒体，支持封面、截图、标题画面、Logo、Marquee、Fanart、视频及手册等来源实际提供的类别；图片可打开原图。
- **视频播放：** 使用 WebView2 播放兼容的 H.264/AVC1 视频；切换游戏时关闭当前视频，点击视频区域播放或暂停。
- **ES-DE 列表编辑：** 查看、编辑和保存各资料来源独立的 `gamelist.xml`，保存前自动备份。
- **本地中文名称：** 使用随发行包提供的 RomNameCN CSV 数据；街机统一使用 `arcade.csv`，支持通过 MAME ROM 短名称和英文游戏标题查找。该功能在本地运行，不提供在线下载或更新。
- **简介翻译：** 可使用用户自己的 Google Gemini API Key 翻译游戏简介，支持选择多种目标语言；翻译目标语言独立于界面语言。
- **三种界面语言：** 简体中文、繁体中文和英文。
- **设置与诊断：** 支持网络代理、凭据保护、运行日志和数据备份。

### 已接入资料来源

| 资料来源 | 凭据要求 | 主要用途与说明 |
|---|---|---|
| ScreenScraper | 个人账号；应用开发者凭据由正式构建注入 | ROM 哈希及名称匹配；资料和多种媒体类别 |
| TheGamesDB | API Key | 游戏资料及其支持的图片类别；模糊搜索候选会显示可用的平台、发行日期、开发商和发行商信息 |
| LaunchBox | 无需用户 API Key | LaunchBox 游戏资料数据库及对应媒体 |
| ArcadeDB | 无需 API Key | 适用于兼容的 MAME 街机 ROM-set 短名称 |
| GitHub Raw | 无需 API Key | Libretro Thumbnails 图片资源；支持候选名称模糊匹配 |
| SteamGridDB | API Key | Grid、Hero、Logo、Icon 等图像类别 |
| Steam | 无需用户 API Key | Steam 商店游戏资料及支持的图片 |
| GOG | 无需用户 API Key | GOG 商店游戏资料及支持的图片 |
| GameTDB | 无需用户 API Key | GameTDB 提供的游戏图片资源，适用平台依其数据库覆盖情况 |

**尚未作为可用来源开放：** IGDB 和 MobyGames 当前处于未验证/禁用状态；HFSDB 尚未接入。它们不属于 v1.2.0 已验证可用的资料来源。各服务的实际字段、媒体类别、平台覆盖和请求额度以服务商当前 API、账号权限及条款为准。

## 使用流程

主界面包含六个页面：**资料刮削、列表编辑、简介翻译、资料来源、其他设置、关于**。

1. 在 **资料刮削** 页面选择 ROM 目录，确认或调整识别的平台；平台选择列表按街机、任天堂、世嘉、索尼、微软、其他游戏主机、电脑及计算机、其他及新型平台分组显示。
2. 选择资料来源，执行单个游戏、所选游戏或整个目录的刮削。
3. 在来源支持的媒体类别中选择需要下载的内容。
4. 在 **列表编辑** 页面检查和编辑当前来源的游戏资料，并保存该来源的 `gamelist.xml`。
5. 在 **简介翻译** 页面应用本地 RomNameCN 名称数据，或配置 Gemini API 翻译简介。
6. 在 **资料来源** 页面配置各来源凭据及偏好；在 **其他设置** 页面调整通用选项。

来源之间的数据相互独立。若切换到尚无 `gamelist.xml` 的来源，列表会显示为空并标示“当前文件：无”；用户可从该来源开始刮削，或手动导入该来源的 XML。

## 配置说明

### ScreenScraper

在 **资料来源** 页面填写个人 ScreenScraper 账号。GMM 使用平台目录解析平台 ID，并按账号及服务端规则控制请求节奏。个人账号凭据保存在本机，并使用 Windows DPAPI 保护。

ScreenScraper 的公开刮削器文档列出已注册用户每日 20,000 次请求的常见额度；实际额度仍可能因账号状态、IP、贡献等级及服务端规则而变化，请以 ScreenScraper 当前账户/服务端提示为准。GMM 会控制批量请求节奏，避免不受限制的并发。参考：[Skyscraper ScreenScraper provider documentation](https://github.com/muldjord/skyscraper/blob/master/docs/SCRAPINGMODULES.md)。

正式构建通过 GitHub Actions Secrets 注入应用开发者凭据：

- `GMM_SCREENSCRAPER_DEVELOPER_ID`
- `GMM_SCREENSCRAPER_DEVELOPER_PASSWORD`

这些应用开发者凭据用于识别 GMM 应用，不是用户的个人账号。由于它们会随桌面程序分发，仍可能被有意分析程序的用户提取；构建时注入只能避免将其直接写入公开源码，不能提供服务器端密钥代理的保密级别。

### 其他来源

- TheGamesDB 需要用户自己的 API Key；模糊搜索候选会在来源提供时显示游戏平台、发行日期、开发商和发行商；候选图片预览遵循统一优先级并使用临时缓存。
- SteamGridDB 需要用户自己的 API Key。
- ArcadeDB 仅面向其支持的街机 ROM-set 短名称，不是通用家用机 ROM 搜索服务。
- LaunchBox、GitHub Raw、Steam、GOG 和 GameTDB 不要求用户填写 API Key；其服务端限制和资源覆盖仍然适用。
- IGDB、MobyGames 和 HFSDB 当前不属于已验证可用来源。

### Gemini 简介翻译

用户需自行提供 Google Gemini API Key 和模型名称。翻译请求会将选定游戏的简介文本发送给 Google Gemini API。API Key 在本机使用 Windows DPAPI 保护。请先阅读 Google 的服务条款和隐私政策，并自行确认账号配额及费用。

## 发行包与数据目录

GMM 以 Windows x64 self-contained ZIP 发行，无需安装 .NET Runtime。解压后运行根目录中的 `GMM.exe`：

```text
GameMetadataManager-win-x64/
├── GMM.exe
├── App/
│   └── GameMetadataManager.exe
├── conf/
│   └── Logs/
├── GameData/
└── RomNameCN/
    └── *.csv
```

- `conf/` 保存设置及运行日志。
- `GameData/` 保存各平台、各资料来源的游戏列表和媒体。
- `RomNameCN/` 保存随发行包提供的本地 CSV 名称数据。
- MAME machine name index 随主程序资源一起提供。

## 隐私与安全

GMM 不包含广告、分析或遥测功能。资料查询、媒体下载及 Gemini 翻译会按用户所选功能向相应第三方服务发送必要请求。ROM 文件本身不会在常规名称/哈希查询流程中上传；服务可能收到 ROM 文件名、哈希、平台信息、搜索词或用户配置的 API 凭据。

用户提供的 API 凭据和代理密码在本机使用 Windows DPAPI 保护。ScreenScraper 应用开发者凭据属于发行程序的一部分，不能视为客户端中的机密。完整说明见 [隐私政策](docs/PRIVACY.md)。

## 校验与签名

正式 GitHub Release 将提供：

- `GameMetadataManager-win-x64.zip`：Windows x64 发行包。
- `GameMetadataManager-win-x64.zip.sha256`：ZIP 文件 SHA-256 校验值。
- `GameMetadataManager-win-x64.zip.sigstore.json`：Sigstore keyless 签名证明。

Sigstore 使用 GitHub Actions OIDC、Fulcio 和 Rekor 对发行 ZIP 进行签名及验证，不需要长期保存签名私钥。**这不是 Windows Authenticode 签名，也不会直接建立 Windows SmartScreen 信誉。** 请按 [代码签名政策](docs/CODE_SIGNING_POLICY.md) 验证发行包。

## 构建

使用安装了 .NET 8 SDK 和 Windows 桌面开发组件的 Windows 环境：

```powershell
dotnet restore GameMetadataManager.sln
dotnet build GameMetadataManager.sln --configuration Release
```

正式 Windows x64 self-contained 发行包由 GitHub Actions 构建。发布流程、版本说明和校验文件以 GitHub Release 附件为准。

## 许可证

GMM 使用 **GNU General Public License v3.0（GPL-3.0）** 发布。详见 [LICENSE](LICENSE)。

---

# English

**Game Metadata Manager (GMM)** is a free and open-source portable Windows x64 desktop application for scanning and identifying game ROMs, retrieving game information and media from multiple sources, managing game lists, and maintaining ES-DE-compatible `gamelist.xml` files. The official package is self-contained and does not require a separate .NET Runtime installation.

- **Latest stable release:** [v1.3.0](https://github.com/chaosxplay/GameMetadataManager/releases/tag/v1.3.0)
- **Download:** [Windows x64 package](https://github.com/chaosxplay/GameMetadataManager/releases/download/v1.3.0/GameMetadataManager-win-x64.zip) · [All releases](https://github.com/chaosxplay/GameMetadataManager/releases)
- **Release notes:** [v1.3.0 — Simplified Chinese / English](docs/releases/v1.3.0.md)
- **Development and architecture:** [Development Guide](docs/DEVELOPMENT.md) · [Architecture](docs/ARCHITECTURE.md) · [Platform Mapping](docs/PLATFORM_MAPPING.md)
- **Platform:** Windows x64
- **Technology:** C#, .NET 8, Windows Forms, WebView2
- **License:** [GNU GPL-3.0](LICENSE)
- **Author:** [chaosxplay](https://github.com/chaosxplay)

## v1.3.0 Release Highlights

- **Expanded translation providers:** Adds Baidu General Text Translation and Baidu LLM Text Translation alongside Gemini, with provider-specific credentials.
- **Gemini model improvements:** Retains Gemini 3.1 Flash Lite and Gemini 3.5 Flash Lite with mutual fallback, RPM throttling, and improved failure recovery.
- **Translation settings:** Shows credentials for the selected provider, preserves credentials for other providers, and improves localization, logs, and layout.
- **MainForm architecture refactoring:** Separates scraping, media, platform, ROM scanning, list editing, description translation, settings, and UI responsibilities into focused modules and services.
- **Expanded automated tests:** Covers ScreenScraper batch workflows, media downloads and provider isolation, fuzzy search, platform resolution, settings persistence, gamelist import, and translation clients.
- **CI coverage reporting:** Runs automated tests and publishes Cobertura coverage reports.
- **Scraping preview polish:** Fixes card layout on window resize and removes stale horizontal scrolling.
## Main Features

- **ROM scanning and platform detection:** Scan ROM directories, identify platforms or select them manually, and process individual, selected, or all games. Platform aliases and recognized ROM extensions have been expanded. ZIP ROM containers are supported; GMM can infer a platform from contained ROM extensions when unambiguous and reads entries without extracting them into the ROM folder.
- **Multi-source metadata scraping:** Supports ScreenScraper, TheGamesDB, LaunchBox, ArcadeDB, GitHub Raw (Libretro Thumbnails), SteamGridDB, Steam, GOG, and GameTDB. Provider fields, media categories, platform coverage, and credential requirements vary.
- **Shared title matching:** Name normalization, platform aliases, candidate titles, and fuzzy scoring improve matching across providers. Shared candidate filtering distinguishes numbered sequels and reduces false matches between similar titles. Chinese localization markers such as `(Chinese)`, `(CHS)`, and `(Traditional Chinese)` are ignored during title matching. Arcade matching can fall back to the bundled MAME machine-name index.
- **Provider-isolated data:** Each provider maintains its own metadata, media, description translations, and `gamelist.xml`. Switching providers does not automatically copy metadata or translations between providers, and their media files do not overwrite one another.
- **Media management:** Media is stored using ROM-based filenames. Supported categories depend on the provider and may include box art, screenshots, title screens, logos, marquees, fan art, videos, and manuals. Images can be opened at their original size.
- **Video playback:** WebView2 playback for compatible H.264/AVC1 videos. Switching games closes the current video; clicking the video area toggles playback and pause.
- **ES-DE game-list editor:** Review, edit, and save provider-specific `gamelist.xml` files with automatic backups before saving.
- **Local Chinese title matching:** Uses bundled RomNameCN CSV datasets. Arcade matching uses the unified `arcade.csv` dataset and supports MAME short ROM names and English titles. Matching is local; there is no online download or update feature.
- **Description translation:** Uses the user's own Google Gemini API key to translate game descriptions into multiple selectable target languages. The target language is independent of the UI language.
- **Three UI languages:** Simplified Chinese, Traditional Chinese, and English.
- **Settings and diagnostics:** Network proxy configuration, protected credentials, runtime logs, and data backups.

### Integrated metadata providers

| Provider | User credentials | Main use and notes |
|---|---|---|
| ScreenScraper | Personal account; application developer credentials supplied to official builds | ROM hash and title matching; metadata and multiple media categories |
| TheGamesDB | API key | Game metadata and supported artwork; manual-match candidates show platform, release date, developer, and publisher information |
| LaunchBox | No user API key | LaunchBox game database metadata and associated media |
| ArcadeDB | No API key | Compatible MAME arcade ROM-set short names |
| GitHub Raw | No API key | Libretro Thumbnails artwork with fuzzy filename matching |
| SteamGridDB | API key | Grid, Hero, Logo, Icon, and related artwork |
| Steam | No user API key | Steam store metadata and supported artwork |
| GOG | No user API key | GOG store metadata and supported artwork |
| GameTDB | No user API key | GameTDB artwork for platforms covered by its database |

**Not enabled as verified providers:** IGDB and MobyGames remain unverified/disabled. HFSDB is not integrated. They are not presented as verified usable providers in v1.2.0. Actual fields, media categories, platform coverage, and request quotas are subject to each service's current API, account permissions, and terms.

## Workflow

The main window contains six sections: **Game Scraping, List Editor, Description Translation, Metadata Sources, Other Settings, and About**.

1. Select a ROM directory and confirm the detected platform in **Game Scraping**. The platform selector is organized into eight groups: Arcade, Nintendo, Sega, Sony, Microsoft, Other Game Consoles, Computers and Computing Platforms, and Other and Emerging Platforms.
2. Choose a metadata provider and scrape one game, selected games, or the entire directory.
3. Select the media categories supported by that provider.
4. Review and edit the provider's game data in **List Editor**, then save its `gamelist.xml`.
5. Apply local RomNameCN titles or configure Gemini description translation in **Description Translation**.
6. Configure provider credentials and preferences in **Metadata Sources**; adjust general options in **Other Settings**.

Provider data is isolated. If the selected provider does not yet have a `gamelist.xml`, the list is empty and the current-file indicator shows that no file is loaded. You can scrape data for that provider or import its own XML file manually.

## Configuration

### ScreenScraper

Enter your personal ScreenScraper account in **Metadata Sources**. GMM resolves platform IDs from the system catalogue and paces requests according to account and service rules. Personal account credentials are stored locally and protected with Windows DPAPI.

The published scraper documentation lists 20,000 requests per day as the typical quota for registered users. Actual limits may vary with account status, IP address, contribution level, and server-side rules; follow the current account/server messages from ScreenScraper. GMM paces batch requests to avoid unrestricted concurrency. Reference: [Skyscraper ScreenScraper provider documentation](https://github.com/muldjord/skyscraper/blob/master/docs/SCRAPINGMODULES.md).

Official builds receive the application developer credentials through GitHub Actions Secrets:

- `GMM_SCREENSCRAPER_DEVELOPER_ID`
- `GMM_SCREENSCRAPER_DEVELOPER_PASSWORD`

These identify the GMM application; they are not users' personal account credentials. Because they are distributed with a desktop application, a determined user may extract them. Build-time injection keeps them out of the public source tree but does not provide the confidentiality of a server-side secret relay.

### Other providers

- TheGamesDB requires your own API key. Fuzzy-search candidates show platform, release date, developer, and publisher where available when available. TheGamesDB does not provide an authoritative language-version field, so unavailable language information is left blank rather than inferred from release country.
- SteamGridDB requires your own API key.
- ArcadeDB is intended for supported arcade ROM-set short names, not general home-console ROM title searches.
- LaunchBox, GitHub Raw, Steam, GOG, and GameTDB do not require a user API key; their service limits and database coverage still apply.
- IGDB and MobyGames are unverified/disabled; HFSDB is not integrated.

### Gemini description translation

You provide your own Google Gemini API key and model name. Translation sends the selected game-description text to Google's Gemini API. The API key is protected locally using Windows DPAPI. Review Google's terms and privacy policy and check your account's quota and pricing before use.

## Package layout and data

GMM is distributed as a self-contained Windows x64 ZIP and does not require a separate .NET Runtime. Extract the archive and run `GMM.exe`:

```text
GameMetadataManager-win-x64/
├── GMM.exe
├── App/
│   └── GameMetadataManager.exe
├── conf/
│   └── Logs/
├── GameData/
└── RomNameCN/
    └── *.csv
```

- `conf/` stores settings and runtime logs.
- `GameData/` stores game lists and media organized by platform and provider.
- `RomNameCN/` contains the bundled local CSV title datasets.
- The MAME machine-name index is bundled as an application resource.

## Privacy and security

GMM contains no advertising, analytics, or telemetry. Metadata lookups, media downloads, and Gemini translation send the information required for the selected feature to the relevant third-party service. ROM files themselves are not uploaded in the normal title/hash lookup workflow; services may receive ROM filenames, hashes, platform information, search terms, or user-configured API credentials.

User-provided API credentials and proxy passwords are protected locally with Windows DPAPI. ScreenScraper application developer credentials are part of the distributed application and must not be considered secret from end users. See the [Privacy Policy](docs/PRIVACY.md).

## Checksums and signatures

Official GitHub Releases provide:

- `GameMetadataManager-win-x64.zip`: the Windows x64 package.
- `GameMetadataManager-win-x64.zip.sha256`: the ZIP archive's SHA-256 checksum.
- `GameMetadataManager-win-x64.zip.sigstore.json`: the Sigstore keyless signing bundle.

Sigstore uses GitHub Actions OIDC, Fulcio, and Rekor to sign and verify the release ZIP without a long-lived signing private key. **This is not a Windows Authenticode signature and does not establish Windows SmartScreen reputation.** Follow the [Code Signing Policy](docs/CODE_SIGNING_POLICY.md) to verify a release.

## Build

On Windows with the .NET 8 SDK and Windows desktop development components installed:

```powershell
dotnet restore GameMetadataManager.sln
dotnet build GameMetadataManager.sln --configuration Release
```

Official Windows x64 self-contained packages are built by GitHub Actions. Refer to the GitHub Release assets for the published package, release notes, and verification files.

## License

GMM is distributed under the **GNU General Public License v3.0 (GPL-3.0)**. See [LICENSE](LICENSE).
