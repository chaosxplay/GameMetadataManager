# Game Metadata Manager (GMM)

**快速导航 / Quick links:** [简体中文](#简体中文) · [English](#english)

---

# 简体中文

**游戏资料管理器（Game Metadata Manager，简称 GMM）** 是一款面向 Windows x64 的免费开源便携式桌面应用，专为游戏 ROM 收藏管理设计。它可以扫描和识别 ROM、从多个资料来源获取游戏信息与媒体、编辑游戏列表，并维护兼容 ES-DE 的 `gamelist.xml`。

GMM 将 ROM 扫描、资料刮削、媒体管理、列表编辑和简介翻译整合在一个桌面应用中，同时为不同资料来源维护相互独立的数据，方便用户按自己的前端和收藏目录组织游戏资料。

- **当前稳定版本：** [v1.4.0](https://github.com/chaosxplay/GameMetadataManager/releases/tag/v1.4.0)
- **v1.5.0 发行准备：** [双语发行说明草稿](docs/releases/v1.5.0.md)（尚未正式发布）
- **下载：** [Windows x64 便携版](https://github.com/chaosxplay/GameMetadataManager/releases/download/v1.4.0/GameMetadataManager-win-x64.zip) · [全部版本与发行说明](https://github.com/chaosxplay/GameMetadataManager/releases)
- **文档：** [项目状态](docs/PROJECT_STATUS.md) · [v1.5.0 主资料与媒体目录设计](docs/V1.5.0_MAIN_METADATA_DESIGN.md) · [开发指南](docs/DEVELOPMENT.md) · [开发路线图（v1.5.0 / 2.0 多前端支持）](docs/ROADMAP.md) · [Miximages 生成器](docs/MIXIMAGE_GENERATOR.md) · [自动化测试指南](docs/TESTING.md) · [软件架构](docs/ARCHITECTURE.md) · [前端 Gamelist 与媒体兼容方案](docs/FRONTEND_GAMELIST_AND_MEDIA_COMPATIBILITY.md) · [平台映射](docs/PLATFORM_MAPPING.md) · [隐私政策](docs/PRIVACY.md) · [代码签名政策](docs/CODE_SIGNING_POLICY.md)
- **运行平台：** Windows x64
- **技术栈：** C#、.NET 8、Windows Forms、WebView2
- **许可证：** [GNU GPL-3.0](LICENSE)
- **作者：** [chaosxplay](https://github.com/chaosxplay)

## 核心功能

### ROM 扫描与平台识别

- 递归扫描指定 ROM 目录，识别平台并支持手动选择。
- 支持单个游戏、所选游戏和整个目录的批量处理。
- 平台目录整合 ES-DE 与 ScreenScraper 系统信息，并按街机、任天堂、世嘉、索尼、微软、其他游戏主机、电脑及计算平台、其他及新兴平台分类。
- 支持 ZIP ROM 容器，不会为了扫描或识别而将 ROM 解压到原目录。单个 ROM 的容器信息不能用于推断整个未识别 ROM 目录的平台。
- 保留 ROM 的相对目录结构，能够区分根目录及不同子目录中同名的 ROM 文件。
- 街机 ROM 可结合内置 MAME machine name index 进行短名称和机器名称回退匹配。

### 多资料来源刮削

GMM 集成多个游戏资料和媒体来源。用户可以选择资料来源、配置该来源支持的资料与媒体类别，并执行单个或批量刮削。

| 资料来源 | 用户凭据 | 主要用途 |
|---|---|---|
| ScreenScraper | 可使用 GMM 应用凭据；个人账号可选 | ROM 哈希及名称匹配、游戏资料和多种媒体；主资料来源 |
| LaunchBox | 无需用户 API Key | LaunchBox 游戏数据库资料及媒体 |
| ArcadeDB | 无需 API Key | 兼容的 MAME 街机 ROM-set 短名称 |
| SteamGridDB | API Key | Grid、Hero、Logo、Icon 等图片类别 |
| TheGamesDB | API Key（每月额度有限） | 游戏资料及其支持的图片类别 |
| Steam | 无需用户 API Key | Steam 商店游戏资料及支持的图片 |
| GOG | 无需用户 API Key | GOG 商店游戏资料及支持的图片 |

各资料来源的 API、平台覆盖、资料字段、媒体类别和请求限制不同；具体可用内容以服务商接口及账号权限为准。GameTDB 已从当前版本移除；TheGamesDB 是不同的服务，仍保留。IGDB、MobyGames 当前未验证并保持禁用，HFSDB 不可用。GitHub Raw 已从当前版本移除。

### 统一游戏名称匹配

- 统一处理游戏名称规范化、平台别名、地区/语言标记、候选标题和模糊评分，减少不同资料来源之间的匹配差异。
- 保留各资料来源原生的哈希、平台 ID、游戏 ID、精确文件名等查询方式。
- 正常刮削和模糊搜索统一删除 ROM 文件名/搜索标题中的圆括号 `(...)`、方括号 `[...]` 及其内部全部内容，不保留括号内容作为备用查询词。
- 正常刮削只自动采用唯一的规范化精确匹配；没有候选、只有模糊候选或存在多个可能结果时跳过，不暂停批量流程等待人工选择。
- 提供独立的**模糊搜索**功能。用户可选中单个游戏，编辑搜索词并重新查询，检查候选资料和图片预览，确认后再应用匹配结果。未知平台目录中的游戏逐个进入模糊搜索；选择的平台只用于查询和游戏归属，不改变 GameData 存储位置。
- 街机名称匹配可使用随程序内置的 MAME machine name index；SteamGridDB 街机搜索会将 MAME ROM-set 短名称转换为规范游戏标题，clone 优先使用 parent 标题。

### 来源独立的数据与媒体管理

- ScreenScraper 是主资料来源：主 `gamelist.xml` 和标准媒体目录位于 `GameData/<platform>/` 根目录。
- ScreenScraper 专属扩展媒体和其他来源的数据位于 `GameData/<platform>/Extras/<Provider>/`。
- 不同来源分别保存资料、媒体、简介翻译和 gamelist；不会自动互相复制，只有用户明确执行融合操作才更新主资料。
- 媒体按 ROM 文件名及相对目录组织；来源实际提供的类别可能包括封面、截图、标题画面、Logo、Marquee、Fanart、视频和游戏手册。
- 图片支持打开原图；媒体路径与 ROM 子目录保持对应。
- 视频使用 WebView2 播放兼容的 H.264/AVC1 视频。

### ES-DE 游戏列表编辑

- 查看、编辑并保存与当前资料来源对应的 `gamelist.xml`。
- 支持导入 XML；保存前自动创建带时间戳的备份。
- 资料来源与平台分别管理列表和媒体路径，避免同名 ROM 或相同媒体文件在不同目录之间混淆。
- 生成的游戏列表面向 ES-DE 使用。

### 游戏名称与简介翻译

**本地 RomNameCN 名称匹配**
- 使用随发行包提供的 CSV 数据，在本地匹配游戏中文名称。
- 街机统一使用 `arcade.csv`，支持 MAME ROM 短名称和英文标题查询。
- 无需联网，不提供在线下载或更新功能。

**游戏简介翻译**
- 支持 Google Gemini、百度通用文本翻译和百度大模型文本翻译。
- Gemini 可使用 Gemini 3.1 Flash Lite 与 Gemini 3.5 Flash Lite，并配置互为备用及请求速率控制。
- 百度通用翻译使用 APP ID 和 Secret Key；百度大模型翻译使用 APP ID 和 API Key。
- 支持选择目标语言；目标语言独立于 GMM 界面语言。
- 长文本处理、请求取消和服务响应解析由对应翻译服务处理。使用在线翻译时，所选游戏简介会发送给相应服务商。

### 界面、配置与诊断

- 简体中文、繁体中文和英文三种界面语言。
- 支持网络代理配置、运行日志、凭据保护和数据备份。
- 用户 API 凭据及代理密码在本机使用 Windows DPAPI 保护。
- 主界面包含六个页面：**资料刮削、资料编辑、资料翻译、来源设置、其他设置、关于**。

## 使用流程

1. 在**资料刮削**页面选择 ROM 目录，确认自动识别的平台或手动指定平台。
2. 选择资料来源及该来源支持的资料、媒体类别。
3. 执行单个游戏、所选游戏或整个目录的刮削；需要人工确认时，可对指定游戏单独使用**模糊搜索**。
4. 在**资料编辑**页面检查、修改当前来源的游戏资料，并保存对应的 `gamelist.xml`。
5. 在**资料翻译**页面应用本地 RomNameCN 名称，或配置在线翻译服务翻译游戏简介。
6. 在**来源设置**和**其他设置**页面配置 API 凭据、代理及其他选项。

每个资料来源拥有自己的数据工作区。首次切换到尚无列表文件的来源时，列表为空；可从该来源开始刮削，或导入该来源自己的 XML 文件。

## 下载、安装与升级

GMM 通过 GitHub Releases 提供 Windows x64 self-contained 便携式 ZIP，无需单独安装 .NET Runtime。

1. 从 [GitHub Releases](https://github.com/chaosxplay/GameMetadataManager/releases) 下载最新 Windows x64 ZIP。
2. 解压到合适的目录。
3. 运行解压目录根目录中的 `GMM.exe`。

升级前建议备份旧版本的 `conf`、`GameData` 和个人自定义文件；请勿在程序运行时覆盖应用目录。**v1.5.0 不提供 v1.4.0 及更早版本媒体目录结构的自动兼容或迁移**，旧版 `GameData` 请另行备份保存。GMM 不使用传统安装程序，卸载时退出程序并删除解压目录即可；如需保留游戏资料，请先备份或另行保存 `GameData`。

典型目录结构：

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

- `conf/`：用户设置及运行日志。
- `GameData/`：按平台和资料来源组织的游戏列表、资料与媒体。
- `RomNameCN/`：随发行包提供的本地 CSV 名称数据。
- MAME machine name index 作为资源随主程序提供。

## 隐私与安全

GMM 不包含广告、分析或遥测功能。使用资料刮削、媒体下载或在线翻译时，应用会向用户选择的第三方服务发送完成请求所需的信息，例如 ROM 文件名、哈希、平台、搜索词、游戏资料或用户配置的 API 凭据。常规名称/哈希查询流程不会上传 ROM 文件本身。

用户配置的 API 凭据和代理密码在本机使用 Windows DPAPI 保护。ScreenScraper 应用开发者凭据由正式构建注入，但由于桌面程序需要分发这些凭据，它们仍可能被分析和提取，不能视为服务器端机密。详情请阅读[隐私政策](docs/PRIVACY.md)。

## 发行包校验与签名

正式 GitHub Release 提供以下文件：

- `GameMetadataManager-win-x64.zip`：Windows x64 发行包。
- `GameMetadataManager-win-x64.zip.sha256`：ZIP 文件的 SHA-256 校验值。
- `GameMetadataManager-win-x64.zip.sigstore.json`：Sigstore keyless 签名证明。

Sigstore 用于验证发行包与 GitHub Actions 工作流身份及透明日志记录之间的绑定关系。它**不是 Windows Authenticode 签名**，也不代表 Windows SmartScreen 已建立发布者信誉。验证方法见[代码签名政策](docs/CODE_SIGNING_POLICY.md)。

## 开发与自动化测试

项目使用 C#、.NET 8、Windows Forms 和 WebView2。开发环境需要 .NET 8 SDK；在 Windows 环境中可运行：

```powershell
dotnet restore GameMetadataManager.sln
dotnet build GameMetadataManager.sln --configuration Release
dotnet test GameMetadataManager.sln --configuration Release --no-restore
```

GitHub Actions 会在 Windows 构建流程中运行自动化测试，并生成 Cobertura 覆盖率报告。测试覆盖名称匹配、ROM/ZIP 扫描与哈希、平台解析、来源隔离、XML 路径与安全读取、媒体下载、设置持久化、网络请求及翻译客户端等核心逻辑。更多开发说明见[开发指南](docs/DEVELOPMENT.md)。

## 许可证

GMM 使用 **GNU General Public License v3.0（GPL-3.0）** 发布，详见 [LICENSE](LICENSE)。

---

# English

**Game Metadata Manager (GMM)** is a free and open-source portable Windows x64 desktop application designed for managing game ROM collections. It scans and identifies ROMs, retrieves game metadata and artwork from multiple providers, manages game lists, and maintains ES-DE-compatible `gamelist.xml` files.

GMM brings ROM scanning, metadata scraping, media management, list editing, and description translation into one desktop application. Data from each metadata provider is kept in a separate workspace, allowing users to organize game information independently for their collections and frontend setup.

- **Latest stable release:** [v1.4.0](https://github.com/chaosxplay/GameMetadataManager/releases/tag/v1.4.0)
- **v1.5.0 release preparation:** [Bilingual release notes draft](docs/releases/v1.5.0.md) (not yet released)
- **Download:** [Portable Windows x64 package](https://github.com/chaosxplay/GameMetadataManager/releases/download/v1.4.0/GameMetadataManager-win-x64.zip) · [All releases and release notes](https://github.com/chaosxplay/GameMetadataManager/releases)
- **Documentation:** [Project Status](docs/PROJECT_STATUS.md) · [v1.5.0 Main Metadata and Media Layout](docs/V1.5.0_MAIN_METADATA_DESIGN.md) · [Development Guide](docs/DEVELOPMENT.md) · [Development Roadmap (v1.5.0 / 2.0 Multi-Frontend Support)](docs/ROADMAP.md) · [Miximage Generator](docs/MIXIMAGE_GENERATOR.md) · [Automated Testing Guide](docs/TESTING.md) · [Architecture](docs/ARCHITECTURE.md) · [Frontend Gamelist and Media Compatibility](docs/FRONTEND_GAMELIST_AND_MEDIA_COMPATIBILITY.md) · [Platform Mapping](docs/PLATFORM_MAPPING.md) · [Privacy Policy](docs/PRIVACY.md) · [Code Signing Policy](docs/CODE_SIGNING_POLICY.md)
- **Platform:** Windows x64
- **Technology:** C#, .NET 8, Windows Forms, WebView2
- **License:** [GNU GPL-3.0](LICENSE)
- **Author:** [chaosxplay](https://github.com/chaosxplay)

## Core Features

### ROM Scanning and Platform Detection

- Recursively scan a selected ROM directory and detect or manually select its platform.
- Process an individual game, selected games, or an entire directory.
- Use a unified platform catalogue based on ES-DE and ScreenScraper systems, organized into eight platform families.
- Support ZIP ROM containers without extracting ROMs into the source directory. Individual archive contents are not used to infer the platform of an otherwise unrecognized ROM root.
- Preserve ROM-relative directory paths and distinguish same-named ROMs stored in different folders.
- Use the bundled MAME machine-name index as a fallback for arcade short-name matching.

### Multi-Provider Metadata Scraping

GMM integrates multiple metadata and artwork providers. Choose a provider, select the metadata and media categories it supports, and scrape individual games or batches.

| Provider | User credentials | Main purpose |
|---|---|---|
| ScreenScraper | GMM application credentials; personal account optional | ROM hash/title matching, metadata, and multiple media categories; main metadata source |
| LaunchBox | No user API key | LaunchBox database metadata and media |
| ArcadeDB | No API key | Compatible MAME arcade ROM-set short names |
| SteamGridDB | API key | Grid, Hero, Logo, Icon, and related artwork |
| TheGamesDB | API key (limited monthly quota) | Game metadata and supported artwork |
| Steam | No user API key | Steam store metadata and supported artwork |
| GOG | No user API key | GOG store metadata and supported artwork |

Provider APIs differ in platform coverage, metadata fields, media categories, and request limits. Actual availability depends on each service and the user's account permissions. GameTDB has been removed; TheGamesDB is a separate service and remains supported. GitHub Raw has also been removed. IGDB and MobyGames remain unverified and disabled; HFSDB is unavailable.

### Unified Game Title Matching

- Share title normalization, platform aliases, region/language tag handling, candidate-title generation, and fuzzy scoring across providers.
- Retain provider-native lookup methods such as ROM hashes, platform IDs, game IDs, and exact filename matching.
- Normal scraping and Fuzzy Search both remove all parenthesized `(...)` and square-bracketed `[...]` content from ROM filenames and search titles; the removed text is never reused as a fallback query.
- Normal scraping automatically accepts only a unique normalized exact-title match. No result, fuzzy-only results, and ambiguous matches are skipped without pausing a batch for user input.
- An independent **Fuzzy Search** action lets users select one game, edit the search term, retry searches, inspect candidates and artwork previews, and confirm a match before applying it. Unknown-platform roots use per-game fuzzy search; the selected platform affects lookup and game classification, never the GameData storage namespace.
- Arcade SteamGridDB lookups resolve MAME ROM-set short names to catalogue-friendly titles using the bundled index, preferring parent titles for clone sets. SteamGridDB candidate previews use Grid artwork.

### Provider-Isolated Metadata and Media

- Each provider stores its own metadata, media, description translations, and `gamelist.xml`.
- Switching providers does not automatically copy metadata or translations from another provider, and provider media does not overwrite other providers' files.
- Media is organized by ROM filename and relative directory. Depending on the provider, available categories may include box art, screenshots, title screens, logos, marquees, fan art, videos, and manuals.
- Images can be opened at original size; media paths retain the ROM's subdirectory structure.
- WebView2 plays compatible H.264/AVC1 videos.

### ES-DE Game List Editor

- Review, edit, and save the `gamelist.xml` associated with the selected provider.
- Import XML files; create a timestamped backup before saving.
- Keep list and media paths isolated by provider and platform, distinguishing same-named ROMs in different folders.
- Generated game lists are intended for use with ES-DE.

### Game Titles and Description Translation

**Local RomNameCN title matching**
- Uses bundled CSV datasets to match Chinese game titles locally.
- Arcade matching uses the unified `arcade.csv` dataset and supports MAME short ROM names and English titles.
- No network access is required; online dataset download or update is not provided.

**Game description translation**
- Supports Google Gemini, Baidu General Text Translation, and Baidu LLM Text Translation.
- Gemini offers Gemini 3.1 Flash Lite and Gemini 3.5 Flash Lite with mutual fallback and request-rate controls.
- Baidu General Text Translation uses an App ID and Secret Key; Baidu LLM Text Translation uses an App ID and API Key.
- Selectable target languages are independent of the GMM interface language.
- Long-text handling, request cancellation, and provider-response parsing are implemented by the respective translation clients. When online translation is used, the selected game descriptions are sent to that provider.

### Interface, Settings, and Diagnostics

- Three UI languages: Simplified Chinese, Traditional Chinese, and English.
- Network proxy configuration, runtime logs, credential protection, and data backups.
- User API credentials and proxy passwords are protected locally with Windows DPAPI.
- Six main sections: **Metadata Scraping, Metadata Editor, Metadata Translation, Source Settings, Settings, and About**.

## Workflow

1. Select a ROM directory in **Metadata Scraping**, then confirm the detected platform or choose one manually.
2. Select a metadata provider and the metadata/media categories supported by that provider.
3. Scrape one game, selected games, or the entire directory. Use **Fuzzy Search** separately when a specific game needs manual matching.
4. Review and edit the current provider's metadata in **Metadata Editor**, then save its `gamelist.xml`.
5. Apply local RomNameCN titles or configure an online translation provider in **Metadata Translation**.
6. Configure API credentials, proxy settings, and other options in **Source Settings** and **Settings**.

ScreenScraper is the main workspace. Its gamelist and standard media live at `GameData/<platform>/`; ScreenScraper-specific extra media and other providers' gamelists/media live under `GameData/<platform>/Extras/<Provider>/`. Each provider remains isolated. When switching to a provider that does not yet have a list file, the list is empty; scrape data for that provider or import its own XML file.

## Download, Installation, and Upgrade

GMM is distributed through GitHub Releases as a self-contained portable Windows x64 ZIP. A separate .NET Runtime installation is not required.

1. Download the latest Windows x64 ZIP from [GitHub Releases](https://github.com/chaosxplay/GameMetadataManager/releases).
2. Extract it to a suitable folder.
3. Run `GMM.exe` from the root of the extracted folder.

Before upgrading, back up your existing `conf`, `GameData`, and personal custom files. Do not overwrite the application directory while GMM is running. **v1.5.0 does not automatically read or migrate the v1.4.0-and-earlier media directory layout**; keep a separate backup of the old `GameData`. GMM has no traditional installer; to uninstall, exit the application and delete the extracted directory. Back up or move `GameData` first if you want to keep your game metadata and media.

Typical package layout:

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

- `conf/`: user settings and runtime logs.
- `GameData/`: game lists, metadata, and media organized by platform and provider.
- `RomNameCN/`: bundled local CSV title datasets.
- The MAME machine-name index is bundled as an application resource.

## Privacy and Security

GMM contains no advertising, analytics, or telemetry. When scraping metadata, downloading media, or translating descriptions online, the application sends the information required by the selected third-party service. This may include ROM filenames, hashes, platform identifiers, search terms, game metadata, or user-configured API credentials. The ROM file itself is not uploaded during normal title/hash lookup workflows.

User-configured API credentials and proxy passwords are protected locally with Windows DPAPI. ScreenScraper application developer credentials are injected into official builds, but because they are distributed with a desktop application they may still be extracted through application analysis and must not be treated as server-side secrets. See the [Privacy Policy](docs/PRIVACY.md).

## Release Integrity and Signing

Official GitHub Releases provide:

- `GameMetadataManager-win-x64.zip`: Windows x64 package.
- `GameMetadataManager-win-x64.zip.sha256`: SHA-256 checksum of the ZIP archive.
- `GameMetadataManager-win-x64.zip.sigstore.json`: Sigstore keyless signing bundle.

Sigstore verifies the binding between the release archive, the GitHub Actions workflow identity, and the transparency-log record. It is **not Windows Authenticode signing** and does not establish Windows SmartScreen publisher reputation. See the [Code Signing Policy](docs/CODE_SIGNING_POLICY.md) for verification instructions.

## Development and Automated Tests

GMM uses C#, .NET 8, Windows Forms, and WebView2. The .NET 8 SDK is required for development. On Windows, run:

```powershell
dotnet restore GameMetadataManager.sln
dotnet build GameMetadataManager.sln --configuration Release
dotnet test GameMetadataManager.sln --configuration Release --no-restore
```

GitHub Actions runs automated tests as part of the Windows build and generates Cobertura coverage reports. Tests cover core logic including title matching, ROM/ZIP scanning and hashing, platform resolution, provider isolation, XML path handling and secure parsing, media downloads, settings persistence, network requests, and translation clients. See the [Development Guide](docs/DEVELOPMENT.md) for more information.

## License

GMM is released under the **GNU General Public License v3.0 (GPL-3.0)**. See [LICENSE](LICENSE).
