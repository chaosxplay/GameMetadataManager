# Game Metadata Manager (GMM)

**Game Metadata Manager (GMM)** is a free, open-source, portable Windows application for organizing video game ROM collections. It retrieves game metadata and artwork from multiple providers, keeps each provider's data independent, and maintains game lists for ES-DE.

**Current release: v1.5.0**

- **Download:** [Windows x64 portable package](https://github.com/chaosxplay/GameMetadataManager/releases/download/v1.5.0/GameMetadataManager-win-x64.zip)
- **All releases:** https://github.com/chaosxplay/GameMetadataManager/releases
- **License:** GNU GPL-3.0

## 简体中文

GMM 是一款面向 Windows x64 的免费开源便携式游戏 ROM 资料管理软件。它可以扫描和识别游戏目录，从多个资料来源获取游戏信息与媒体，分别管理各来源的数据，并维护 ES-DE 使用的 `gamelist.xml`。

**当前版本：v1.5.0**

### 功能介绍

#### 1. 刮削

- **ROM 扫描与平台识别：**扫描指定目录，识别游戏平台和支持的 ROM 文件；支持 ZIP 等常见 ROM 容器，不需要将 ROM 解压到游戏目录。
- **批量获取游戏资料：**选择游戏平台和 ROM 目录后，可一次性为目录中的大量游戏自动获取基本资料、简介及封面、截图、背景图、Logo、视频等媒体；也可只处理选中的游戏，并查看任务进度和结果日志。
- **支持多个资料来源：**目前支持 ScreenScraper、LaunchBox、ArcadeDB、SteamGridDB、TheGamesDB、Steam 和 GOG。可根据需要启用不同来源；各来源提供的游戏资料字段和媒体类别可能不同。
- **自动匹配：**优先使用资料来源自身支持的标识和检索方式，并结合统一的游戏名称匹配机制。正常刮削不中断等待人工确认；无法得到唯一可信匹配的游戏会跳过。
- **模糊搜索：**自动刮削未找到游戏或匹配结果不理想时，可针对单个游戏使用模糊搜索。支持修改搜索关键词、选择游戏平台、浏览候选游戏及其图片，并手动确认正确结果。
- **街机 ROM 匹配：**内置 MAME 名称索引，可将兼容的 ROM-set 短名称解析为规范游戏标题，改善街机资料检索。
- **媒体查看与管理：**查看游戏基本资料、封面、截图、标题画面、背景图、Logo、视频、手册及其他来源实际提供的媒体；可预览媒体，并管理主媒体或将其他来源的媒体更新到主媒体。

#### 2. 编辑

- 查看和编辑当前资料来源的游戏基本资料及描述。
- 按当前游戏平台和资料来源加载对应的游戏列表。
- 保存修改到该来源自己的 `gamelist.xml`，并保留独立的来源数据。
- 支持在来源没有现有列表时从当前游戏资料开始建立列表。

#### 3. 翻译

- **游戏简介翻译：**支持 Gemini、百度通用文本翻译和百度大模型文本翻译服务。
- 可设置翻译目标语言；翻译功能与软件界面语言相互独立。
- 各资料来源的翻译结果保持独立，避免在切换来源时混用不同来源的资料。

#### 4. 来源

- 管理各资料来源的启用状态、API Key、账号凭据及来源专属选项。
- 当前可用来源依次为 ScreenScraper、LaunchBox、ArcadeDB、SteamGridDB、TheGamesDB、Steam 和 GOG。
- ScreenScraper 可使用 GMM 提供的应用凭据；个人会员账号可按需配置。SteamGridDB 和 TheGamesDB 需要用户自己的 API Key。
- IGDB、MobyGames 尚未验证并禁用；HFSDB 当前不可用。

#### 5. 设置

- 配置软件界面语言及全局网络选项，例如网络代理。
- 管理通用运行设置；来源专属凭据和选项则在“来源”页面配置。

#### 6. 关于

查看 GMM 版本、项目与许可信息，以及资料来源和开源项目致谢。

### 多来源资料与媒体管理

ScreenScraper 是 GMM 当前的主资料来源。主 `gamelist.xml` 和标准媒体保存在 `GameData/<platform>/`；其他来源的资料、媒体和列表保存在各自的 `Extras/<Provider>/` 工作区。

各来源的游戏资料、媒体、翻译和 `gamelist.xml` 相互独立，不会自动复制或覆盖。用户可以明确选择将其他来源的媒体、基本资料或列表更新到主资料；融合操作按 ROM 完整路径定位游戏，来源原始数据仍予保留。

### Miximage 合成图

GMM 可使用本地媒体生成 ES-DE 风格的 Miximage 合成图。生成过程离线执行，以游戏截图为必需素材，并可组合 Wheels、3D 游戏盒、封面回退和实体介质。支持手动批量生成、画面适配及尺寸选项；刮削后自动生成可选，默认关闭。

v1.5.0 的 Miximage 只使用 ScreenScraper 主媒体，输出到 `GameData/<platform>/miximages/`，不会从其他资料来源借用素材，也不会自动复制到 ES-DE 的 `downloaded_media` 目录。

### 下载与升级

1. 下载上方的 Windows x64 ZIP。
2. 解压到合适目录。
3. 运行 `GMM.exe`。

发行包为 self-contained 便携版，包含所需 .NET 运行时，无需单独安装 .NET Runtime。

升级前请退出 GMM，并备份 `conf`、`GameData` 和个人自定义文件。**v1.5.0 不会自动兼容或迁移 v1.4.0 及更早版本的媒体目录结构**；旧版 `GameData` 应单独备份保留。

### 发行包验证

发行包提供 SHA-256 校验文件和 Sigstore keyless 签名证明。Sigstore 用于验证发行包完整性及 GitHub Actions 工作流身份，不等同于 Windows Authenticode 签名，也不代表 Windows SmartScreen 发布者信誉。

验证方法见[代码签名与发行包验证政策](docs/CODE_SIGNING_POLICY.md)。

### 项目文档

- [项目状态](docs/PROJECT_STATUS.md)
- [开发指南](docs/DEVELOPMENT.md)
- [开发路线图](docs/ROADMAP.md)
- [软件架构](docs/ARCHITECTURE.md)
- [主资料与媒体目录设计](docs/V1.5.0_MAIN_METADATA_DESIGN.md)
- [Miximage 生成器](docs/MIXIMAGE_GENERATOR.md)
- [自动化测试指南](docs/TESTING.md)
- [前端 Gamelist 与媒体兼容方案](docs/FRONTEND_GAMELIST_AND_MEDIA_COMPATIBILITY.md)
- [平台映射](docs/PLATFORM_MAPPING.md)
- [隐私政策](docs/PRIVACY.md)
- [本地化](docs/LOCALIZATION.md)
- [代码签名政策](docs/CODE_SIGNING_POLICY.md)

## English

GMM is a free, open-source, portable Windows x64 application for organizing video game ROM collections. It scans ROM directories, retrieves game information and artwork from multiple providers, keeps provider data independent, and maintains ES-DE-compatible `gamelist.xml` files.

**Current release: v1.5.0**

### Features

#### 1. Scrape

- **ROM scanning and platform detection:** Scan a selected directory, identify supported platforms and ROM files, and work with common ROM containers such as ZIP without extracting them into the game directory.
- **Batch metadata retrieval:** Automatically retrieve game information, descriptions, and available artwork such as covers, screenshots, backgrounds, logos, and videos for many games in a selected ROM directory. You can also process selected games and monitor task progress and result logs.
- **Supported metadata providers:** GMM currently supports ScreenScraper, LaunchBox, ArcadeDB, SteamGridDB, TheGamesDB, Steam, and GOG. Enable the providers you want to use; available metadata fields and artwork types vary by provider.
- **Automatic matching:** Prefer provider-native identifiers and lookup methods, supported by a shared game-title matching system. Normal scraping does not pause for manual decisions; games without a unique, trustworthy match are skipped.
- **Fuzzy Search:** When automatic scraping cannot find a game or the result is unsatisfactory, search for that game separately. Change the search terms, select a platform, review candidate entries and artwork, and manually confirm the correct match.
- **Arcade ROM matching:** An embedded MAME name index resolves supported ROM-set short names to canonical game titles to improve arcade lookups.
- **Artwork and media management:** Browse game information, box art, screenshots, title screens, backgrounds, logos, videos, manuals, and other media actually provided by each source. Preview media, manage main media, or promote selected artwork from another provider to the main media set.

#### 2. Edit

- Review and edit game information and descriptions for the currently selected provider.
- Load the game list associated with the selected platform and provider.
- Save changes to that provider's own `gamelist.xml`, keeping its data separate from other providers.
- Start a list from available game metadata when the selected provider does not yet have an existing game list.

#### 3. Translate

- **Game description translation:** Supports Gemini, Baidu General Text Translation, and Baidu LLM Text Translation.
- Choose a target language independently of the application interface language.
- Keep translation results isolated by provider to prevent data from being mixed when switching sources.

#### 4. Sources

- Configure provider availability, API keys, account credentials, and provider-specific options.
- Currently available providers, in display order: ScreenScraper, LaunchBox, ArcadeDB, SteamGridDB, TheGamesDB, Steam, and GOG.
- ScreenScraper can use GMM application credentials; a personal membership account is optional. SteamGridDB and TheGamesDB require the user's own API keys.
- IGDB and MobyGames are unverified and disabled; HFSDB is currently unavailable.

#### 5. Settings

- Configure the application language and global network options such as the proxy.
- Manage general application preferences; provider-specific credentials and options are configured on the Sources page.

#### 6. About

View the GMM version, project and license information, provider acknowledgements, and open-source credits.

### Provider-isolated metadata and media

ScreenScraper is GMM's main metadata provider. The main `gamelist.xml` and standard media are stored under `GameData/<platform>/`. Other providers keep their metadata, media, and game lists in separate `Extras/<Provider>/` workspaces.

Metadata, media, translations, and `gamelist.xml` files remain isolated by provider; they are not copied or overwritten automatically. Users can explicitly promote selected media, basic metadata, or list entries to the main dataset. These operations locate games by their full ROM paths and preserve the original provider data.

### Miximage generation

GMM can create ES-DE-style Miximages from local artwork. Generation is offline and requires a gameplay screenshot; optional assets include Wheels, 3D boxes, cover fallback, and physical media. It supports manual batch generation, image-fitting and sizing options, and optional post-scrape generation, which is disabled by default.

In v1.5.0, Miximages use only ScreenScraper main media and are saved under `GameData/<platform>/miximages/`. Assets are never borrowed from other providers, and Miximages are not automatically copied to ES-DE's `downloaded_media` directory.

### Download and upgrade

1. Download the Windows x64 ZIP package.
2. Extract it to a suitable directory.
3. Run `GMM.exe`.

The package is self-contained and includes the required .NET runtime.

Before upgrading, exit GMM and back up `conf`, `GameData`, and personal custom files. **v1.5.0 does not automatically support or migrate the v1.4.0-and-earlier media directory layout**; keep the old `GameData` separately.

### Package verification

The release includes a SHA-256 checksum file and a Sigstore keyless signing bundle. Sigstore verifies archive integrity and GitHub Actions workflow identity. It is not Windows Authenticode signing and does not establish Windows SmartScreen publisher reputation.

See the [Code Signing and Release Verification Policy](docs/CODE_SIGNING_POLICY.md).

### Project documentation

- [Project Status](docs/PROJECT_STATUS.md)
- [Development Guide](docs/DEVELOPMENT.md)
- [Roadmap](docs/ROADMAP.md)
- [Architecture](docs/ARCHITECTURE.md)
- [Main Metadata and Media Layout](docs/V1.5.0_MAIN_METADATA_DESIGN.md)
- [Miximage Generator](docs/MIXIMAGE_GENERATOR.md)
- [Automated Testing Guide](docs/TESTING.md)
- [Frontend Gamelist and Media Compatibility](docs/FRONTEND_GAMELIST_AND_MEDIA_COMPATIBILITY.md)
- [Platform Mapping](docs/PLATFORM_MAPPING.md)
- [Privacy Policy](docs/PRIVACY.md)
- [Localization](docs/LOCALIZATION.md)
- [Code Signing Policy](docs/CODE_SIGNING_POLICY.md)

**Repository:** https://github.com/chaosxplay/GameMetadataManager  
**License:** GNU GPL-3.0
