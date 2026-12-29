# GMM 软件架构 / GMM Architecture

**项目 / Project：** Game Metadata Manager (GMM)  
**当前基线 / Current baseline：** v1.3.0 发布后的当前实现状态（main）  
**源码核对日期 / Source reconciliation date：** 2026-12-24

本文档描述当前 main 分支中已经实现的软件结构与行为，不是未来路线图。下文先提供完整的简体中文说明，再附英文版本；两种语言描述同一实现基线。若代码发生变化，应以当前源码为准并同步更新本文档。

This document describes the implementation on the current main branch. It is an implementation reference, not a roadmap.

**快速导航 / Quick links:** [简体中文](#中文说明) · [English](#english-version)

## 中文说明

## 1. 系统概览

GMM 是 Windows x64 桌面应用程序，用于扫描 ROM 目录、从多个资料来源获取游戏元数据与媒体、管理各资料来源独立的数据，并编辑兼容 ES-DE 的 `gamelist.xml`。

应用由两个分别编译的可执行文件组成：

- **GMM.exe**：独立启动器。
- **App/GameMetadataManager.exe**：基于 .NET 8 Windows Forms 的主程序。

启动器检查相邻的主程序、显示内嵌的透明 PNG 启动画面、启动主程序并记录启动诊断信息。主程序负责界面、设置、ROM 扫描、资料来源调度、匹配、下载、本地化、翻译和 gamelist 编辑。

GMM 运行时独立于 Skyscraper，不会启动、依赖或链接 Skyscraper.exe。Skyscraper 仅作为设计与行为参考；GMM 使用独立的 C# 实现。

### 1.1 运行流程

```text
GMM.exe
  -> App/GameMetadataManager.exe
  -> Program.cs（设置、UI 语言、WinForms 启动、异常日志）
  -> MainForm（WinForms 主窗口，按职责拆分为 partial 文件）
       -> ROM 扫描与平台识别
       -> 资料来源选择及工作区切换
       -> ScreenScraper 或其他资料来源的刮削流程
       -> 资料来源客户端、共用匹配工具及媒体下载
       -> 资料编辑与 Gemini / 百度简介翻译
       -> GamelistXmlStore
```

**实现说明：** MainForm 仍是 WinForms 表现层和主要工作流协调器，但其代码已按职责拆分到多个 partial 文件。partial 文件仍属于同一个 `MainForm` 类，共享私有字段、控件及生命周期，并非独立服务或独立模块。资料来源客户端及辅助服务虽拆分为独立类，但目前没有统一的资料来源适配器接口、独立应用服务层或动态插件加载器。

## 2. 源码组织

主程序源码目录：`src/GameMetadataManager/`

| 模块 | 主要文件 | 职责 |
|---|---|---|
| 启动 | Program.cs | 加载设置、设置 UI 语言、初始化 WinForms、处理致命异常及启动日志 |
| 界面与流程协调 | `MainForm.cs` 及 `MainForm.*.cs` | 主窗口协调层；具体职责见下方 MainForm partial 文件表 |
| 领域模型 | Domain/GameMetadata.cs、Domain/PlatformDefinition.cs、Domain/EsDeSystemCatalog.cs | 游戏内存模型、平台定义、ES-DE 系统目录及 ROM 扩展名 |
| 资料来源目录 | SourceProviderCatalog.cs | 资料来源可用状态、说明及支持的资料/媒体类别 |
| 资料来源设置 | SourceSettingsForm.cs | 资料来源选择、凭据及设置控件 |
| 名称匹配 | Services/GameNameMatcher.cs | 标题规范化、候选生成、续作/标题合理性过滤、模糊评分及次优候选比较 |
| 平台映射 | Services/ProviderPlatformMappings.cs、Services/UnifiedPlatformDatabase.cs | 各资料来源的平台 ID、别名及 ScreenScraper/ES-DE 运行时平台目录 |
| ROM 扫描与哈希 | Services/RomScanner.cs、Services/RomArchiveSupport.cs、Services/HashService.cs | ROM 枚举、ZIP 容器检查、平台识别及 CRC32/MD5/SHA-1 |
| 路径 | Services/AppPaths.cs | 软件包根目录及资料来源独立存储路径 |
| XML 持久化 | Services/GamelistXmlStore.cs | Gamelist 导入/导出、本地化更新、备份及 ES-DE 简介适配 |
| 设置 | Services/SettingsStore.cs | JSON 设置、序列化/原子写入及凭据迁移 |
| 网络 | Services/NetworkHttpClientFactory.cs | HTTP 客户端及 HTTP/HTTPS/SOCKS5 代理 |
| 凭据 | Services/CredentialProtection.cs | Windows DPAPI 加密保护 |
| 本地名称 | Services/RomNameCnStore.cs | 本地 CSV 查询及中文标题应用 |
| MAME 名称 | Services/MameMachineIndex.cs | 内嵌压缩 MAME 索引及街机名称解析 |
| 视频 | Services/WebView2VideoPlayer.cs | 共用 WebView2 HTML5 视频播放器 |
| 翻译 | Services/GeminiTranslationClient.cs、Services/BaiduTranslationClient.cs、Services/BaiduLlmTranslationClient.cs | Gemini 双模型互备、百度通用文本翻译及百度大模型文本翻译 |
| 本地化 | Strings 资源文件、UiText.cs 与 Localization | 简体中文、繁体中文及英文 |

### 2.1 MainForm partial 文件职责

MainForm 已按职责拆分为以下 16 个文件（包含主文件）。这些文件通过 C# partial class 组成同一个 WinForms 窗口类型：

| 文件 | 当前职责 |
|---|---|
| `MainForm.cs` | 构造与服务初始化、窗口生命周期、标题、通用消息框、日志及通用 UI 辅助方法 |
| `MainForm.Interface.cs` | 主界面与各页面控件的构建 |
| `MainForm.MetadataEditor.cs` | 游戏元数据编辑与显示 |
| `MainForm.ListEditor.cs` | Gamelist 导入/导出、游戏列表刷新及 ROM 操作 |
| `MainForm.Scraping.cs` | ScreenScraper 与其他资料来源的刮削协调、候选匹配及补充搜索 |
| `MainForm.MediaDownloads.cs` | 已匹配游戏的媒体下载工作流 |
| `MainForm.MediaPreview.cs` | 刮削结果中的资料卡片与媒体预览 |
| `MainForm.VideoPlayback.cs` | WebView2 视频播放器初始化、播放、停止及释放 |
| `MainForm.Settings.cs` | 网络、资料来源及应用设置的加载与保存 |
| `MainForm.PlatformWorkflows.cs` | 刮削平台解析、平台应用及平台工作流 |
| `MainForm.EsDeDescriptions.cs` | ES-DE 简介适配与恢复 |
| `MainForm.BusyState.cs` | 忙碌状态下控件状态保存、禁用与恢复 |
| `MainForm.RomScanning.cs` | ROM 目录选择、扫描、导入及未匹配路径诊断 |
| `MainForm.Layout.cs` | SplitContainer 初始比例及布局辅助方法 |
| `MainForm.Localization.cs` | 简介翻译、本地化平台选择及翻译 Gamelist 保存 |
| `MainForm.RomNameCn.cs` | 本地 ROM 中文名称应用 |

**结构边界：** 这是按文件和职责组织的 partial class 重构，不代表每个文件已经成为独立的应用服务。partial 文件仍共享 MainForm 的字段、控件和事件生命周期。后续架构审查应先识别真实的跨职责依赖，再决定是否抽取独立服务；不应仅根据文件大小或行数继续拆分。

自动化测试位于 `tests/GameMetadataManager.Tests`，并由解决方案及 Windows 构建工作流执行。测试范围、运行方式和具体覆盖项见 [DEVELOPMENT.md](DEVELOPMENT.md)。

### 2.2 资料来源客户端


IgdbClient 和 MobyGamesClient 虽然存在，但在资料来源目录中处于停用、未验证状态。HFSDB 只有目录项目，没有集成客户端。

资料来源选择与调度由 MainForm 明确执行。ScreenScraper 使用独立流程，其他资料来源使用外部资料来源流程；共用匹配工具仅在明确接入的路径中使用。

### 2.3 启动器

源码：`src/Launcher/Launcher.cs`

启动器由 Windows 工作流程使用 Windows .NET Framework C# 编译器单独编译。它不是 .NET 8 主程序，也没有发布为 .NET 单文件程序。

启动器负责解析软件包根目录、检查主程序、显示支持逐像素 Alpha 透明度的 gmm-splash.png、启动并监控主程序、记录启动诊断，并使用 Windows Restart Manager 辅助诊断文件占用问题。启动器使用独立的 LauncherText 文本目录，不依赖主程序的资源管理器。

## 3. 运行路径与数据布局

### 3.1 软件包根目录

软件包根目录是包含 GMM.exe 的目录。虽然主程序位于 App/ 并从该目录运行，但 AppPaths 会在上级目录检测到 GMM.exe 时将其识别为软件包根目录。因此，持久化数据相对于软件包根目录定位，而不是相对于进程工作目录或用户选择的 ROM 目录。

| 路径 | 用途 |
|---|---|
| GMM.exe | 启动器 |
| App/GameMetadataManager.exe | .NET 8 WinForms 主程序 |
| conf/gui-settings.json | 设置及加密凭据数据 |
| conf/Logs/ | 启动器与主程序日志 |
| GameData/ | 按平台及资料来源隔离的 gamelist 和媒体 |
| RomNameCN/ | 本地平台 ROM 中文名称 CSV 数据 |

### 3.2 各资料来源独立工作区

**每个资料来源都在平台目录下使用自己的独立目录，ScreenScraper 也不例外。** 当前实现不会把 ScreenScraper 数据放在平台目录根部。

例如：

```text
GameData/
└── gba/
    ├── ScreenScraper/
    │   ├── gamelist.xml
    │   ├── covers/、screenshots/、titlescreens/、wheels/
    │   ├── marquees/、fanart/、bezels/、videos/、manuals/
    ├── TheGamesDB/
    │   ├── gamelist.xml
    │   └── 媒体目录
    ├── LaunchBox/
    │   ├── gamelist.xml
    │   └── 媒体目录
        ├── gamelist.xml
        └── 媒体目录
```

AppPaths 提供以下路径方法：

- `GetPlatformDirectory(platformId)`：GameData 下的平台目录。
- `GetSourceDirectory(platformId, sourceName)`：平台目录下的资料来源目录。
- `GetGamelistPath(platformId, sourceName)`：该资料来源目录中的 gamelist.xml。
- `GetMediaDirectory(platformId, sourceName, mediaKey)`：该资料来源目录中的媒体类别目录。

GetMediaSubdirectory 会规范化类别名称，例如 image/cover 对应 covers、screenshot 对应 screenshots、video 对应 videos、manual 对应 manuals，各种 bezel 类别对应 bezels。

运行时隔离流程如下：

1. 切换资料来源时，准备目标资料来源的工作区。
2. 将内存中的游戏对象重置为 ROM 原始名称，并清空该资料来源的元数据与媒体字段。
3. 若目标资料来源已有自己的 gamelist，则导入该文件。
4. 若不存在，则保持该工作区没有资料来源元数据，并清除当前文件指示。
5. 媒体文件只在当前资料来源目录中检查；其他资料来源的文件不会被视为当前来源已有媒体。
6. 工作区仍代表该平台扫描到的完整 ROM 列表，即使本次只选择部分游戏进行刮削。

**不要在不同资料来源之间自动复制或同步元数据、媒体、翻译内容或 gamelist。**

## 4. 领域模型与 ROM 扫描

### 4.1 GameMetadata

`Domain/GameMetadata.cs` 是核心游戏内存记录，包含：

- 稳定内部 ID、ROM 绝对路径、ROM 文件名及字节大小。
- 平台 ID 与资料来源标识，包括 ScreenScraper ID 和各来源 ID 字典。
- 标题、简介、开发商、发行商、发行日期、类型、玩家人数及评分。
- 本地化标记，避免后续资料来源结果覆盖已本地化的标题或简介。
- 是否存在资料来源元数据的标记。
- 按资料来源保存的媒体路径字典。
- ScreenScraper 媒体选择/下载流程使用的媒体资源描述。

资料来源工作区激活期间，界面与流程代码共用这些游戏对象。切换工作区时，通过清空并重新载入资料来源拥有的字段来实现隔离。

### 4.2 PlatformDefinition

`Domain/PlatformDefinition.cs` 定义平台 ID、显示名称及接受的 ROM 扩展名。RomScanner 根据这些定义识别平台，并限制目录扫描范围。

当前平台目录涵盖家用机、掌机、街机、电脑、游戏引擎/自制游戏及其他系统，例如 NES/SNES/N64、Game Boy 系列、DS/3DS、GameCube/Wii/Wii U/Switch、PlayStation 系列、Sega、MAME 街机、Atari、Amiga、MSX、DOS/Windows、ScummVM、Arduboy、EasyRPG、PICO-8、OpenBOR、TIC-80 和 N-Gage。

平台别名用于目录识别及查询辅助，与各资料来源自己的平台 ID 是不同概念。除非资料来源明确采用相同标识，否则不能直接把 GMM 平台 ID 发送给资料来源 API。

### 4.3 ROM 扫描与哈希

- RomScanner 枚举用户选择目录中的文件，并依据平台扩展名定义进行筛选。
- RomArchiveSupport 为 ZIP 容器提供共享检查；当内部 ROM 扩展名能唯一指向平台时用于辅助识别，否则保留用户选择，不猜测平台。
- ZIP 外层文件名是主要标题；单个内部 ROM 文件名仅作为回退。多文件街机集合保留集合级语义，不任意选择其中一个文件。读取 ZIP 条目不会将文件解压到 ROM 目录。
- 目录别名与扩展名检测用于推断平台，用户可在界面中确认或修改。
- 每个扫描结果建立一个 GameMetadata 对象，保存完整 ROM 路径、文件名、大小及平台 ID。
- HashService.ComputeAllAsync 在一次顺序文件读取中计算 CRC32、MD5 和 SHA-1，并返回准确文件大小。
- 当资料来源支持哈希识别时使用哈希；文件名/标题搜索仍作为备用路径。


## 5. 资料来源目录与刮削流程

### 5.1 资料来源可用状态

`SourceProviderCatalog.All` 是完整资料来源目录；`SourceProviderCatalog.Available` 筛选可供用户选择的来源。

| 资料来源 | v1.3.0 状态 | 凭据/范围 |
|---|---|---|
| ScreenScraper | Enabled | GMM application developer credentials in official builds; personal member account optional |
| LaunchBox | Enabled | No user API key; local database index |
| ArcadeDB | Enabled | No user API key; compatible MAME arcade ROM-set names |
| SteamGridDB | Enabled | User API key |
| TheGamesDB | Enabled | User API key |
| Steam | Enabled | Public Steam store lookup |
| GOG | Enabled | Public GOG store lookup |
| IGDB | Disabled / unverified | Client code exists; unavailable in UI |
| MobyGames | Disabled / unverified | Client code exists; unavailable in UI |
| HFSDB | Not integrated | Catalogue entry only; no active client |

The provider dropdown is filtered by platform support:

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
2. Normalize each search title by removing parentheses `(...)`, square brackets `[...]`, and all enclosed content; bracketed text is not retained as a fallback candidate.
3. Normalize Unicode, case, punctuation and spacing for comparison.
4. Generate bounded token-prefix search variants where useful.
5. Reject implausible candidates.
6. Score candidates using string/token similarity.
7. Select the best candidate while retaining the runner-up score for ambiguity decisions.

Provider-native exact paths remain first-class and should not be replaced by fuzzy search: ROM hashes, provider game IDs, exact filenames, exact normalized titles, provider autocomplete/search results, and provider-specific alternate-title databases.

### 6.1 Integration status

- ScreenScraper has provider-specific hash/title matching and emits match-method diagnostics.
- SteamGridDB uses normalized exact-title priority and shared GameNameMatcher scoring for fallback candidates. Ambiguous results are not automatically treated as correct.
- LaunchBox has its own local indexed database and canonical/alternate-title matching, with safeguards against short-prefix false positives.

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

MetadataJsonStore exists as a JSON serialization utility, but it is not the main persistence path used by the current main-window scraping workflow. Do not document a separate persistent metadata JSON database as part of the current normal workflow.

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

The current export uses the selected ROM root as its base and writes the ROM-relative directory as well as the filename (for example, `./cps1/captcommj.zip`). It exports name, description, developer, publisher, release date, genre, players, rating and gmm_metadata. It does **not** export media tags in the normal export method. Legacy media tags can still be read when importing existing XML. If a safe relative path cannot be calculated from the ROM root, export falls back to the best available relative path or filename.

The XML store normalizes ES-DE date, genre and rating values. ScreenScraper ratings are normalized from its 0–20 scale into the ES-DE 0.0–1.0 rating representation.

### 8.3 Safe writes and backups

Gamelist replacement uses a same-directory temporary file, creates a backup of the existing XML, then moves the temporary file into place. The backup naming convention is:

    gamelist-YYYYMMDDHHMMSSbackup.xml

### 8.4 Media layout and naming

Media is stored under the active provider directory and a normalized category folder. The ROM basename is used as the media filename; ordinary media categories do not append category suffixes such as -image, -marquee, -video or -titlescreen.

When multiple Bezel variants are retained, stable type suffixes distinguish them and prevent filename collisions. A provider only exposes media categories that its catalogue and implementation support. ArcadeDB does not expose a Bezel category.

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

## 13. Local RomNameCN and online description translation

### 13.1 RomNameCN

RomNameCnStore loads platform-specific CSV files from the package-root RomNameCN directory and applies local title matching. It normalizes ROM filenames and common region/colon/hyphen variations.

- Matching is local; no network request is made.
- Data is bundled into the release package by the Windows build workflow.
- Arcade title matching uses the single three-column `arcade.csv` dataset (MAME short name, English title, Simplified Chinese title), containing 9,533 unique ROM mappings; separate cps1, cps2 and cps3 CSV lookups are no longer used.
- There is no in-app online dataset download/update feature.

### 13.2 Gemini translation

Online description translation supports Google Gemini, Baidu General Text Translation, and Baidu LLM Text Translation. Gemini offers Gemini 3.1 Flash Lite and Gemini 3.5 Flash Lite with mutual fallback and request-rate controls. Baidu General Text Translation uses an App ID and Secret Key; Baidu LLM Text Translation uses an App ID and API Key. The target language is independent of the UI language.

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
11. Optionally Authenticode-sign GMM-owned binaries only if a trusted certificate is configured. No trusted Authenticode certificate is currently configured. The v1.3.0 release archive uses Sigstore keyless signing.
12. Create the package layout and copy RomNameCN CSV datasets.
13. Generate the per-file SHA-256 manifest, create the ZIP, and validate manifest entries, ZIP entries, required files and CSV presence.
14. For tag releases or a manual dispatch with a release tag, install Cosign, sign and verify the ZIP using Sigstore keyless signing.
15. Upload the unpacked build artifact and publish/update Release assets.

### 14.2 Release assets and trust model

Official v1.3.0 release assets:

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
- Online description translation sends selected description text to the configured Google Gemini or Baidu provider.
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
7. **RomNameCN is offline/local.** Online description translation through Gemini and Baidu is separate from RomNameCN.
8. **Disabled provider clients are not verified features.** IGDB and MobyGames remain disabled; HFSDB is not integrated.
9. **Build success is not a substitute for user-environment testing.** Provider APIs, codecs, quotas, proxies and ROM formats still need representative regression tests.

## 17. Unknown and mixed ROM-root workspaces

An unresolved ROM root may contain games from several platforms. The directory-level platform and each game's platform are separate pieces of state and must not be conflated.

- The directory-level platform comes only from a recognized ROM-root name, an explicit user selection, or a persisted manual selection for that root. A per-ROM extension or ZIP-content guess must not promote the entire root to one platform.
- When the root remains unknown, all providers use one shared storage namespace derived from the lowercase ROM-root folder name: `GameData/<rom-root>/<provider>/`. A per-game platform selected during fuzzy search is used for provider lookup and metadata classification; it must not replace the shared storage folder.
- Gamelist import/save and media operations must retain the complete ROM-relative path. Same-named ROMs in different subdirectories must remain distinct. Provider isolation remains mandatory.
- Translation-page platform selection is independent state. It must not mutate the scraping-page directory platform or overwrite individual games' platform IDs.

### Media discovery in an unknown workspace

`MediaDiscoveryService` resolves both the game's platform ID and its storage folder. An empty platform ID is not, by itself, a reason to stop disk discovery: if the shared storage folder is known, the service still scans that provider's media directories and filters candidates using the ROM-relative directory. This preserves media discovery for games in mixed roots while preventing a same-basename asset from another ROM subdirectory from being displayed. Only when neither a platform ID nor a storage folder can be resolved does discovery fall back to media paths already recorded in the provider gamelist.

This behavior is covered by `MediaDiscovery_FindsExistingMediaInUnknownMixedWorkspaceWithoutGamePlatformId`. PR #275 contains the implementation and test; until that PR is merged, this section describes the validated PR branch rather than the current `main` baseline.

## 18. Key source references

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
