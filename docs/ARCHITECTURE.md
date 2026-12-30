# GMM 软件架构 / GMM Architecture

**项目 / Project：** Game Metadata Manager (GMM)  
**当前基线 / Current baseline：** 已正式发布的 v1.5.0（main / tag `v1.5.0`）  
**源码核对日期 / Source reconciliation date：** 2026-12-30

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

### 3.2 主资料与其他来源工作区

ScreenScraper 是主资料来源，其 `gamelist.xml` 和标准媒体目录直接位于平台目录根部。ScreenScraper 专属扩展媒体及其他来源数据位于 `Extras/<Provider>/`。

例如：

```text
GameData/
└── gba/
    ├── gamelist.xml                    # ScreenScraper 主列表
    ├── covers/
    ├── 3dboxes/
    ├── screenshots/
    ├── titlescreens/
    ├── fanart/
    ├── marquees/
    ├── videos/
    ├── manuals/
    ├── physicalmedia/
    ├── miximages/                      # 只使用主媒体生成
    └── Extras/
        ├── ScreenScraper/
        │   ├── steamgrid/
        │   ├── wheel-carbon/
        │   ├── wheel-steel/
        │   ├── bezel/
        │   └── support-texture/
        ├── LaunchBox/
        │   ├── gamelist.xml
        │   └── images/、3dboxes/、screenshots/、logos/、fanart/ 等
        ├── ArcadeDB/
        │   ├── gamelist.xml
        │   └── images/、screenshots/、decals/、marquees/、videos/ 等
        ├── SteamGridDB/
        │   ├── gamelist.xml
        │   └── grids/、heroes/、logos/、icons/
        ├── TheGamesDB/
        │   ├── gamelist.xml
        │   └── images/、screenshots/、titlescreens/、fanart/、logos/ 等
        ├── Steam/
        │   ├── gamelist.xml
        │   └── images/、screenshots/、fanart/
        └── GOG/
            ├── gamelist.xml
            └── images/、screenshots/、fanart/
```

`AppPaths` 提供以下路径方法：

- `GetPlatformDirectory(platformId)`：GameData 下的平台或 ROM 根目录工作区。
- `GetSourceDirectory(platformId, sourceName)`：ScreenScraper 返回平台根目录；其他来源返回 `Extras/<Provider>/`。
- `GetGamelistPath(platformId, sourceName)`：主 `gamelist.xml` 或对应来源的独立 gamelist。
- `GetMediaDirectory(platformId, sourceName, mediaKey)`：根据 `SourceProviderCatalog` 中的来源类别目录映射计算媒体目录。

ScreenScraper 的标准媒体直接写入平台根目录；ScreenScraper 扩展媒体写入 `Extras/ScreenScraper/`；其他来源媒体写入 `Extras/<Provider>/`。媒体目录名称和主媒体语义映射是两个独立概念，融合时必须使用明确的 `MainMediaKey`，不得通过目录名称猜测目标类别。

运行时来源隔离流程如下：

1. 切换资料来源时，准备目标来源的独立工作区。
2. 将内存中的游戏对象重置为 ROM 原始名称，并清空该来源拥有的元数据与媒体字段。
3. 若目标来源已有自己的 gamelist，则导入该文件；ScreenScraper 使用平台根目录的主列表。
4. 若目标来源列表不存在，则保持该来源没有资料元数据，并清除当前文件指示。
5. 媒体发现只检查当前来源对应的目录映射，不把其他来源的文件视为当前来源媒体。
6. 工作区仍代表 ROM 扫描范围内的完整游戏列表，即使本次只选择部分游戏进行刮削。

**不同来源之间不会自动复制或同步 metadata、media、translation 或 gamelist。** 只有用户显式执行“更新到主媒体”“更新到主资料”或“更新到主列表”时才融合数据。Miximage 只读取平台根目录的主媒体并输出到 `miximages/`。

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

| 资料来源 | 当前状态 | 凭据/范围 |
|---|---|---|
| ScreenScraper | 启用 | 官方构建包含 GMM 应用开发者凭据；个人会员账号可选；主资料来源 |
| LaunchBox | 启用 | 无需用户 API Key；使用本地数据库索引 |
| ArcadeDB | 启用 | 无需用户 API Key；适用于兼容的 MAME 街机 ROM 集名称 |
| SteamGridDB | 启用 | 用户 API Key |
| TheGamesDB | 启用 | 用户 API Key；与已移除的 GameTDB 是不同服务 |
| Steam | 启用 | Steam 商店公开查询 |
| GOG | 启用 | GOG 商店公开查询 |
| IGDB | 停用/未验证 | 客户端代码存在，界面不可用 |
| MobyGames | 停用/未验证 | 客户端代码存在，界面不可用 |
| HFSDB | 不可用 | 目录项目存在，没有活动客户端 |

GitHub Raw 和 GameTDB 已从当前版本移除。

资料来源下拉框还会依平台支持情况筛选：

- ArcadeDB：arcade。
- Steam 与 GOG：dos、scummvm、windows。
- ES-DE 平台选择器将系统归入八个可本地化家族；分组不改变 canonical ID 或资料源 ID。
- Steam 与 GOG：dos、scummvm、windows。
- 其他已启用来源不受此处特定平台筛选限制。

源码中存在客户端不代表该来源已启用或经过验证；是否可选由目录中的可用状态控制。

### 5.2 各来源与共用职责

资料来源客户端负责 API 身份验证、平台映射、查询构造、响应解析、原生 ID/哈希查询、候选选择、媒体类别映射及来源特定的请求节流。

共用基础设施包括：

- GameNameMatcher：通用标题规范化、候选生成、评分及次优候选比较。
- ProviderPlatformMappings：各来源专属的平台 ID 与别名。
- RegionVersionPriority：各来源的地区/版本优先级。
- NetworkHttpClientFactory：HTTP 客户端及代理设置。
- AppPaths：按资料来源隔离的输出路径。

MainForm 明确选择客户端并调用它们。这是显式调度，不是动态加载的插件架构。

### 5.3 ScreenScraper 流程

ScreenScraper 有独立的查询及批次处理流程：

1. 读取设置并建立 ScreenScraperClient。
2. 若配置了个人会员账号，则查询账号额度，并根据返回限制配置请求速率。
3. 若没有会员凭据，则跳过会员额度查询，使用保守的单工作线程模式。
4. 从资料来源系统目录解析 ScreenScraper 系统 ID；客户端会缓存系统目录。
5. 对所选 ROM 按适用情况使用哈希、文件名或标题查询。
6. 记录匹配诊断，包括匹配方式、匹配标题、分数及次优候选分数。
7. 除非用户已本地化标题或简介，否则应用所选元数据字段。
8. 将选定媒体类别下载到 ScreenScraper 自己的目录。
9. 成功取得元数据后，提示保存当前资料来源的 gamelist。

批次并发数在可取得会员授权线程数时遵循该数值，并限制在 1–8；没有会员凭据时使用单线程。额度或速率限制错误会取消关联的工作线程批次。

官方构建工作流程会把 ScreenScraper 应用开发者凭据写入程序集元数据。它们用于识别 GMM 应用，并非服务器端秘密；分发的桌面应用中的这些值仍可能被提取。

### 5.4 其他资料来源流程

其他已启用来源使用 MainForm 的外部资料来源流程：

1. 准备所选来源的独立工作区。
2. 读取设置并建立对应客户端。
3. 必要时初始化来源专用资源，例如 LaunchBox 本地数据库。
4. 使用来源 API 与平台映射搜索或查询所选游戏。
5. 将所选候选结果应用到内存中的游戏记录。
6. 将可用媒体下载到该来源自己的目录。
7. 按来源特性执行请求节流及服务错误停止处理。
8. 成功取得元数据后，提示保存该来源的 gamelist。

当前调度涵盖 TheGamesDB、ArcadeDB、LaunchBox、SteamGridDB、Steam、GOG 及仅提供媒体的来源。IGDB/MobyGames 分支仍保留在代码中，但在目录停用期间不可选择。

外部来源流程主要是顺序执行。保留的 IGDB 候选搜索分支最多使用四个并行工作线程，但 IGDB 当前处于停用状态。不能据此认为所有已启用来源都会并行运行。

## 6. 共用游戏名称匹配

GameNameMatcher 提供可复用的标题匹配工具：

1. 根据 ROM/游戏标题与平台上下文生成搜索词。
2. 统一清理搜索标题：删除圆括号 `(...)`、方括号 `[...]` 及其中全部内容；不保留括号内容作为备用候选。
3. 规范化 Unicode、大小写、标点和空格。
4. 在适用时生成有界的 token 前缀搜索变体。
5. 排除不合理候选。
6. 根据字符串与 token 相似度计算候选分数。
7. 选择最佳候选，同时保留次优候选分数，以判断结果是否存在歧义。

资料来源原生的精确查询路径仍然优先，不应被模糊匹配取代，包括 ROM 哈希、资料来源游戏 ID、精确文件名、规范化精确标题、资料来源自动补全/搜索结果及来源专用别名数据库。

### 6.1 接入状态

- ScreenScraper 使用自己的哈希/标题匹配逻辑，并输出匹配方式诊断。
- SteamGridDB 优先使用规范化精确标题；备用候选使用共用 GameNameMatcher 评分。存在歧义的结果不会自动视为正确匹配。
- LaunchBox 使用本地索引数据库及规范/别名标题匹配，并防止短前缀造成误匹配。

**目前不存在所有资料来源统一执行的单一匹配流水线。** 共用匹配表示已接入的备用路径使用相同的标题比较工具，同时保留各来源原生识别机制。

ProviderPlatformMappings 保存各来源独立的平台 ID 与别名。GMM 平台 ID 是稳定的内部标识；同一平台在不同资料来源中可能使用不同 ID，映射必须按来源隔离。

## 7. 街机 MAME 名称索引

MameMachineIndex 从内嵌资源 `Resources/MameMachineIndex.json.gz` 载入压缩索引。

索引由 `tools/build_mame_index.py` 根据 MAME 0.289 完整 driver XML 生成。构建过程会先验证上游压缩包校验和，再生成压缩 JSON。Windows 工作流程会在编译前暂存该资源，主程序将其作为程序集内嵌资源。

运行时行为：

- 不需要下载 MAME 数据库。
- 可将街机 ROM 集短名称解析为机器名称。
- 资料来源特定的街机备用查询可使用 parent/clone 及搜索标题候选。
- 该索引用于名称解析，不保证每个 ROM 集都存在于任一元数据资料来源中。

归属与数据说明请参阅 MAME-DATA-NOTICE.md。

## 8. Gamelist 与媒体持久化

### 8.1 持久化工作区

目前用户可见的主要持久化数据，是各资料来源独立的 gamelist.xml 及其媒体文件。切换工作区时，当前来源的数据会载入内存中的 GameMetadata 列表。

MetadataJsonStore 虽然作为 JSON 序列化工具存在，但不是当前主窗口刮削流程的主要持久化路径。不要把独立的持久化 JSON 元数据数据库描述为当前正常工作流程的一部分。

### 8.2 GamelistXmlStore

GamelistXmlStore 负责：

- 安全载入 XML：禁止 DTD 处理，不使用外部 XML resolver。
- 将现有 ES-DE 游戏条目导入已扫描的 ROM 记录。
- 优先按唯一完整路径匹配；无法匹配时，谨慎使用唯一文件名作为备用。
- 导入时保留标题/简介的本地化标记。
- 为兼容性读取旧版媒体标签。
- 导出游戏元数据字段及 GMM 资料来源元数据标记。
- 更新现有 gamelist 中的本地化名称/简介。
- 执行 ES-DE 简介换行适配操作。
- 替换现有 gamelist 前建立带时间戳的备份。
- 先写入临时文件，序列化成功后再替换目标文件。

当前导出会以所选 ROM 根目录为基准，写入包含 ROM 相对目录的路径（例如 `./cps1/captcommj.zip`），并导出名称、简介、开发商、发行商、发行日期、类型、玩家人数、评分及 gmm_metadata。**正常导出方法不会导出媒体标签。** 导入现有 XML 时仍可读取旧媒体标签。若无法根据 ROM 根目录计算安全的相对路径，则回退到可用的相对路径或文件名。媒体路径标签不会由正常导出生成。

XML 存储会规范化 ES-DE 日期、类型及评分值。ScreenScraper 的 0–20 评分会转换为 ES-DE 使用的 0.0–1.0 表示方式。

### 8.3 安全写入与备份

替换 gamelist 时，会在同一目录建立临时文件、备份现有 XML，再将临时文件移动到目标位置。备份命名格式：

```text
gamelist-YYYYMMDDHHMMSSbackup.xml
```

### 8.4 媒体目录与命名

媒体保存在当前资料来源目录下，并按规范化类别分目录。媒体文件使用 ROM 基本文件名；一般媒体类别不会附加 `-image`、`-marquee`、`-video` 或 `-titlescreen` 等类别后缀。

Bezel 变体如需并存，应使用稳定的类型后缀区分，避免同名覆盖。每个来源只能使用其目录与实现实际支持的媒体类别；ArcadeDB 不提供 Bezel 类别。

媒体下载逻辑只检查当前资料来源目录中的既有文件。ScreenScraper 根据选定媒体定义及响应标记下载；其他来源使用其返回的 URL 下载。临时下载文件仅用于写入安全，不是持久化资源缓存。

## 9. 网络与来源专用缓存

### 9.1 HTTP 客户端与代理

NetworkHttpClientFactory 建立配置好的 HTTP 客户端，并应用用户代理设置。支持 HTTP/HTTPS 与 SOCKS5 代理。代理主机与端口分开保存；代理凭据通过代理凭据机制设置，而不是嵌入代理 URI。

并非每个客户端都必然采用相同请求策略或共用同一个长期存活的 HttpClient；该工厂是资料来源与媒体操作使用的共用基础设施。

### 9.2 LaunchBox 本地索引

LaunchBoxClient 会下载/导入官方 LaunchBox 元数据数据库，并建立本地 SQLite 索引。

缓存初始化包含缓存目录锁，以协调不同 GMM 进程；同时使用进程内同步、唯一暂存文件、数据库验证、完成后原子发布，以及失败时清理临时文件。

SQLite 索引属于 LaunchBox 来源专用基础设施/缓存，不是跨来源元数据工作区，也不是 GMM 全局资源缓存。

### 9.3 ArcadeDB 响应缓存

ArcadeDbClient 内含小型本地响应缓存及请求节流，目标是兼容的 MAME 街机 ROM 集短名称。请求量应保持保守；不要把它当成通用家用机元数据服务。

## 10. 设置与凭据

### 10.1 设置

SettingsStore 读写 `conf/gui-settings.json`。设置模型包括 UI 语言、翻译目标语言、上次 ROM 目录与平台、输出目录设置、资料来源启用状态及上次选择来源、各来源媒体/资料类别、地区/版本优先级、API 凭据及代理设置。

设置写入通过进程级 SemaphoreSlim 锁串行化，并采用原子写入。一般设置保存流程会保留最新 ROM 目录与平台，避免较早打开的设置窗口快照覆盖较新的扫描选择。

### 10.2 凭据保护

用户输入的 API 凭据与代理密码通过 CredentialProtection 使用 Windows DPAPI 保护。一般 JSON 序列化会排除明文凭据字典与代理密码；加密数据载荷保存在设置文件中。

DPAPI 保护与 Windows 用户上下文绑定，不设计为可在不同 Windows 用户配置文件之间直接迁移。载入旧版明文凭据设置时，会迁移至受保护存储。

ScreenScraper 应用开发者凭据采用独立的构建时机制：官方工作流程从 GitHub Actions Secrets 读取，并将值嵌入程序集元数据。这些值不会进入源码管理，但分发桌面应用的用户仍可能提取它们。

## 11. 本地化

主程序使用 .NET 资源文件：

- Strings.resx：简体中文源资源。
- Strings.zh-TW.resx：繁体中文。
- Strings.en.resx：英文。

UiText 是运行时访问层。新增界面文字优先使用语义化资源键。迁移尚未完成的旧调用点仍通过 `Localization/legacy-map.json` 和 `Legacy_####` 兼容键支持。

独立启动器单独编译，并使用 `src/Launcher/Launcher.cs` 中的 LauncherText 文本目录。其语言处理独立于主程序的 .NET 资源管理器。

Windows 构建会在编译前运行 `scripts/Validate-Localization.ps1`。该脚本检查资源 XML、键值一致性、缺失/未知键、旧键映射、源码中的资源键引用、格式占位符，以及源码中文硬编码覆盖情况。此验证不会调用在线翻译服务。

详见 LOCALIZATION.md。

## 12. 视频播放

WebView2VideoPlayer 是由 MainForm 承载的共用 WinForms 控件。

- 初始化单一 WebView2 实例。
- 加载包含 HTML5 video 元素的小型 HTML 文档。
- 通过虚拟 HTTPS 主机名及 WebView2 虚拟主机到文件夹映射访问本地视频。
- 映射媒体目录变化时重新载入播放器文档，使资源加载器使用当前映射。
- 点击视频区域切换播放/暂停；没有独立的暂停/继续/停止工具栏。
- 切换游戏时停止并清除当前媒体源。
- 记录响应状态、内容类型、播放能力及媒体错误。
- 播放器控件销毁时释放 WebView2 实例。

应用没有使用 VLC/LibVLCSharp、MFPlay 或 FFmpeg 作为备用播放后端。播放目标是已安装 WebView2 Runtime 与 Windows 底层媒体组件支持的 H.264/AVC1 媒体；这不保证所有 MP4 编码/音频配置都能在每台 Windows 电脑播放。

## 13. 本地 RomNameCN 与在线简介翻译

### 13.1 RomNameCN

RomNameCnStore 从软件包根目录的 RomNameCN 文件夹载入平台 CSV，并执行本地标题匹配。它会规范化 ROM 文件名及常见地区、冒号、连字符变体。

- 匹配在本地完成，不发送网络请求。
- 数据由 Windows 构建工作流程打包进发行版。
- 街机统一读取 `arcade.csv`，其三列数据包含 MAME ROM 短名称、英文标题和简体中文名称，共 9,533 条唯一 ROM 映射；不再分别读取 cps1、cps2、cps3 CSV。
- 软件内没有在线下载/更新数据集的功能。

### 13.2 在线简介翻译

GMM 提供 Google Gemini、百度通用文本翻译和百度大模型文本翻译客户端。Gemini 仅提供 Gemini 3.1 Flash Lite 与 Gemini 3.5 Flash Lite，并配置互为备用、请求速率控制和失败回退。百度通用翻译使用 APP ID 与 Secret Key；百度大模型翻译使用 APP ID 与 API Key。

翻译目标语言独立于 UI 语言。在线翻译需要网络请求，并会将用户选定的游戏简介文本发送至所选服务商；本地 RomNameCN 标题匹配则完全在本机执行。

## 14. 构建与发行架构

官方构建工作流程为 `.github/workflows/windows-build.yml`。

### 14.1 构建步骤

1. 检出仓库。
2. 从 main 检出 MAME 索引与 RomNameCN 数据集到暂存目录。
3. 将压缩 MAME 索引复制到主项目内嵌资源目录。
4. 验证本地化资源与源码字符串。
5. 安装 .NET 8 SDK。
6. 还原并构建 GameMetadataManager.sln。
7. 以 win-x64、自包含方式发布主程序，`PublishSingleFile=false`。
8. 从 GitHub Actions Secrets 注入 ScreenScraper 应用开发者凭据至程序集元数据。
9. 移除 PDB 文件及未使用的卫星语言目录。
10. 使用 Windows .NET Framework C# 编译器单独编译启动器，并嵌入启动图片及本地化资源。
11. 仅在配置可信证书时，对 GMM 自有二进制文件进行可选 Authenticode 签名；当前未配置此类证书；v1.5.0 官方发行包使用 Sigstore 无密钥签名。
12. 建立软件包目录结构并复制 RomNameCN CSV 数据集。
13. 生成逐文件 SHA-256 清单、建立 ZIP，并验证清单条目、ZIP 内容、必需文件及 CSV 存在性。
14. 对标签发行版或带发行标签的手动工作流程，安装 Cosign，使用 Sigstore 无密钥签名并验证 ZIP。
15. 上传解压构建产物，并发布/更新 GitHub Release 资产。

### 14.2 发行资产与信任模型

v1.5.0 官方发行资产：

- GameMetadataManager-win-x64.zip
- GameMetadataManager-win-x64.zip.sha256
- GameMetadataManager-win-x64.zip.sigstore.json

Sigstore 无密钥签名使用 GitHub Actions OIDC、Fulcio 与 Rekor，可验证产物完整性及工作流程身份。它不是 Windows Authenticode 签名，也不会建立 Windows SmartScreen 信誉。

如果目标 GitHub Release 已存在，工作流程可以上传/替换其资产；只有目标 Release 不存在时才会创建。

详见 CODE_SIGNING_POLICY.md。

## 15. 隐私与安全边界

- GMM 不包含广告、分析或遥测功能。
- 一般元数据查询会发送游戏标题、ROM 文件名、平台 ID 及资料来源支持的哈希等标识；正常查询流程不会上传 ROM 文件内容。
- 媒体下载从资料来源返回的 URL 获取资源。
- 在线简介翻译会将所选简介文本发送给用户配置的 Google Gemini 或百度翻译服务。
- 用户 API 凭据与代理密码在本机使用 Windows DPAPI 保护。
- 桌面版本中嵌入的 ScreenScraper 应用开发者凭据可能被有意提取，并非服务器端秘密。
- 资料来源的配额、API 行为及隐私条款由第三方控制，可能发生变化。

详见 PRIVACY.md。

## 16. 实现边界

1. **资料来源调度是显式调用，不是插件架构。** 新增来源需要客户端，并接入设置、可用状态、平台支持、匹配、媒体映射及 UI 流程协调。
2. **资料来源按平台隔离。** 不要在不同来源之间引入共用媒体或 gamelist 路径。
3. **匹配工具是选择性共用。** 保留来源原生哈希/ID/精确名称路径；只有候选检索确有需要时才接入共用模糊评分。
4. **Gamelist 是主要持久化游戏工作区。** 不要假设当前刮削 UI 使用持久化 JSON 元数据数据库。
5. **媒体标签目前主要用于导入兼容。** 当前 XML 导出输出元数据字段及 gmm_metadata，不输出媒体路径。
6. **WebView2 是唯一视频后端。** 不要重新引入 VLC、MFPlay 或 FFmpeg 作为隐藏备用方案。
7. **RomNameCN 是离线本地功能。** Gemini 和百度简介翻译是独立的在线功能。
8. **停用的客户端不代表已验证功能。** IGDB 与 MobyGames 仍停用；HFSDB 尚未集成。
9. **构建成功不能替代用户环境测试。** 资料来源 API、编解码器、配额、代理及 ROM 格式仍需有代表性的回归测试。

## 17. 关键源码参考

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
- [Windows 构建工作流程](../.github/workflows/windows-build.yml)

---

## English Version

**Project:** Game Metadata Manager (GMM)  
**Current baseline:** officially released v1.5.0 (`main` / tag `v1.5.0`)  
**Source reconciliation date:** 2026-12-19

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
      -> MainForm (WinForms main window, organized into responsibility-based partial files)
           -> ROM scan and platform resolution
           -> provider selection and workspace switching
           -> ScreenScraper or external-provider scraping workflow
           -> provider client, shared matching helpers and media download
           -> metadata editing and description translation (Gemini and Baidu)
           -> GamelistXmlStore

**Implementation note:** MainForm remains the WinForms presentation layer and primary workflow orchestrator, but its code is now organized into responsibility-based partial files. These files are still one `MainForm` class and share its private fields, controls and lifecycle; they are not independent services or modules. Provider clients and supporting services are separate classes, but there is no universal provider-adapter interface, independent application-service layer, or dynamic provider plugin loader.

## 2. Source organization

Main application source root: src/GameMetadataManager/

| Area | Main files | Responsibility |
|---|---|---|
| Startup | Program.cs | Settings load, UI culture, WinForms initialization, fatal exception handling and startup logs |
| UI and orchestration | `MainForm.cs` and `MainForm.*.cs` | Main-window coordination; see the partial-file responsibility table below |
| Domain | Domain/GameMetadata.cs, Domain/PlatformDefinition.cs, Domain/EsDeSystemCatalog.cs | In-memory game model, platform definitions, ES-DE system catalogue and ROM extensions |
| Provider catalogue | SourceProviderCatalog.cs | Provider availability, descriptions and supported metadata/media categories |
| Provider settings | SourceSettingsForm.cs | Provider selection and credential/settings controls |
| Matching | Services/GameNameMatcher.cs | Title normalization, candidate generation, sequel/title-plausibility filtering, fuzzy scoring and runner-up comparison |
| Platform mapping | Services/ProviderPlatformMappings.cs, Services/UnifiedPlatformDatabase.cs | Provider-specific platform IDs, aliases, and runtime ScreenScraper/ES-DE platform catalogue |
| ROM scan/hash | Services/RomScanner.cs, Services/RomArchiveSupport.cs, Services/HashService.cs | ROM enumeration, ZIP inspection, platform detection, CRC32/MD5/SHA-1 |
| Paths | Services/AppPaths.cs | Package-root resolution and provider-specific storage paths |
| XML persistence | Services/GamelistXmlStore.cs | Gamelist import/export, localization updates, backups and ES-DE description adaptation |
| Settings | Services/SettingsStore.cs | JSON settings, serialized/atomic writes and credential migration |
| Network | Services/NetworkHttpClientFactory.cs | HTTP client construction and HTTP/HTTPS/SOCKS5 proxy support |
| Credentials | Services/CredentialProtection.cs | Windows DPAPI protection |
| Local titles | Services/RomNameCnStore.cs | Local CSV lookup and Chinese title application |
| MAME names | Services/MameMachineIndex.cs | Embedded compressed MAME index and arcade name resolution |
| Video | Services/WebView2VideoPlayer.cs | Shared WebView2 HTML5 video player |
| Translation | Services/GeminiTranslationClient.cs, Services/BaiduTranslationClient.cs and Services/BaiduLlmTranslationClient.cs | Gemini model fallback, Baidu general text translation and Baidu LLM text translation |
| Localization | Strings resource files, UiText.cs and Localization | Simplified Chinese, Traditional Chinese and English |

### 2.1 MainForm partial-file responsibilities

MainForm is organized into the following 16 files, including the main file. They form one WinForms window type through C# partial classes:

| File | Current responsibility |
|---|---|
| `MainForm.cs` | Construction and service initialization, window lifecycle, title, common message boxes, logging and shared UI helpers |
| `MainForm.Interface.cs` | Main interface and page-control construction |
| `MainForm.MetadataEditor.cs` | Game metadata editing and presentation |
| `MainForm.ListEditor.cs` | Gamelist import/export, game-list refresh and ROM actions |
| `MainForm.Scraping.cs` | ScreenScraper and external-provider workflow coordination, candidate matching and supplemental search |
| `MainForm.MediaDownloads.cs` | Media-download workflows for matched games |
| `MainForm.MediaPreview.cs` | Metadata cards and media previews in scraping results |
| `MainForm.VideoPlayback.cs` | WebView2 player initialization, playback, stopping and disposal |
| `MainForm.Settings.cs` | Loading and saving network, provider and application settings |
| `MainForm.PlatformWorkflows.cs` | Scraping-platform resolution, platform application and platform workflows |
| `MainForm.EsDeDescriptions.cs` | ES-DE description adaptation and restoration |
| `MainForm.BusyState.cs` | Capturing, disabling and restoring controls during busy operations |
| `MainForm.RomScanning.cs` | ROM-folder selection, scanning, import and unmatched-path diagnostics |
| `MainForm.Layout.cs` | SplitContainer initial ratios and layout helpers |
| `MainForm.Localization.cs` | Description translation, localization-platform selection and translated-gamelist saving |
| `MainForm.RomNameCn.cs` | Applying local Chinese ROM titles |

**Architectural boundary:** This is a file- and responsibility-oriented partial-class refactor. It does not mean each file is already an independent application service. Partial files still share MainForm fields, controls and event lifecycle. Further service extraction should follow an inspection of actual cross-responsibility dependencies, not file size or line count alone.

Automated tests are located in `tests/GameMetadataManager.Tests` and run through the solution and Windows build workflow. See [DEVELOPMENT.md](DEVELOPMENT.md) for test scope, commands and detailed coverage.

### 2.2 Provider clients


IgdbClient and MobyGamesClient also exist, but those providers are disabled and unverified in the provider catalogue. HFSDB has a catalogue entry but no integrated client.

Provider selection and dispatch happen in MainForm. ScreenScraper has a dedicated workflow; other providers use the external-provider workflow. Shared matching is used only where explicitly integrated.

### 2.3 Launcher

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

### 3.2 Main metadata and provider workspaces

ScreenScraper is the main metadata provider. Its `gamelist.xml` and standard media folders live directly under the platform directory. ScreenScraper-specific extra media and all other provider data live under `Extras/<Provider>/`.

Example:

```text
GameData/
└── gba/
    ├── gamelist.xml                    # ScreenScraper main list
    ├── covers/
    ├── 3dboxes/
    ├── screenshots/
    ├── titlescreens/
    ├── fanart/
    ├── marquees/
    ├── videos/
    ├── manuals/
    ├── physicalmedia/
    ├── miximages/                      # generated from main media only
    └── Extras/
        ├── ScreenScraper/
        │   ├── steamgrid/
        │   ├── wheel-carbon/
        │   ├── wheel-steel/
        │   ├── bezel/
        │   └── support-texture/
        ├── LaunchBox/
        │   ├── gamelist.xml
        │   └── provider media folders
        ├── ArcadeDB/
        │   ├── gamelist.xml
        │   └── provider media folders
        ├── SteamGridDB/
        │   ├── gamelist.xml
        │   └── grids/、heroes/、logos/、icons/
        ├── TheGamesDB/
        │   ├── gamelist.xml
        │   └── provider media folders
        ├── Steam/
        │   ├── gamelist.xml
        │   └── images/、screenshots/、fanart/
        └── GOG/
            ├── gamelist.xml
            └── images/、screenshots/、fanart/
```

AppPaths provides these path helpers:

- `GetPlatformDirectory(platformId)`: platform or ROM-root workspace under GameData.
- `GetSourceDirectory(platformId, sourceName)`: returns the platform root for ScreenScraper and `Extras/<Provider>/` for other providers.
- `GetGamelistPath(platformId, sourceName)`: main gamelist or the selected provider's independent gamelist.
- `GetMediaDirectory(platformId, sourceName, mediaKey)`: resolves media folders using the provider category mapping in `SourceProviderCatalog`.

Standard ScreenScraper media is stored at the platform root; ScreenScraper-specific extra media is stored under `Extras/ScreenScraper/`; other providers' media is stored under `Extras/<Provider>/`. Folder names and semantic main-media mappings are separate concepts. Integration must use the explicit `MainMediaKey`; it must not infer the target category from folder names.

Provider isolation is enforced at runtime:

1. Switching providers prepares the target provider's workspace.
2. In-memory game objects are reset to ROM-derived names and empty provider-owned metadata/media fields.
3. The target provider's gamelist is imported when present; ScreenScraper uses the platform-root main list.
4. If a provider-specific gamelist does not exist, the provider workspace has no metadata and the current-file indicator is cleared.
5. Media discovery checks only the active provider's mapped directories.
6. A workspace represents the full ROM scan scope, even when the current scrape selects only a subset.

**Metadata, media, translations, and gamelists are never copied or synchronized between providers automatically.** Only explicit Update to Main Media, Update to Main Metadata, and Update to Main List actions integrate selected data. Miximages read only platform-root main media and are written to `miximages/`.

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


## 5. Provider catalogue and scraping workflows

### 5.1 Provider availability

SourceProviderCatalog.All is the authoritative provider list; SourceProviderCatalog.Available filters to selectable providers.

| Provider | Current status | Credentials / scope |
|---|---|---|
| ScreenScraper | Enabled | GMM application developer credentials in official builds; personal member account optional; main metadata source |
| LaunchBox | Enabled | No user API key; local database index |
| ArcadeDB | Enabled | No user API key; compatible MAME arcade ROM-set names |
| SteamGridDB | Enabled | User API key |
| TheGamesDB | Enabled | User API key; distinct from the removed GameTDB service |
| Steam | Enabled | Public Steam store lookup |
| GOG | Enabled | Public GOG store lookup |
| IGDB | Disabled / unverified | Client code exists; unavailable in UI |
| MobyGames | Disabled / unverified | Client code exists; unavailable in UI |
| HFSDB | Unavailable | Catalogue entry only; no active client |

GitHub Raw and GameTDB have been removed from the current version.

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
11. Optionally Authenticode-sign GMM-owned binaries only if a trusted certificate is configured. No trusted Authenticode certificate is currently configured. The official v1.5.0 release archive uses Sigstore keyless signing.
12. Create the package layout and copy RomNameCN CSV datasets.
13. Generate the per-file SHA-256 manifest, create the ZIP, and validate manifest entries, ZIP entries, required files and CSV presence.
14. For tag releases or a manual dispatch with a release tag, install Cosign, sign and verify the ZIP using Sigstore keyless signing.
15. Upload the unpacked build artifact and publish/update Release assets.

### 14.2 Release assets and trust model

Official v1.5.0 release assets:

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

- The directory-level platform comes only from a recognized ROM-root name or an explicit/persisted manual selection. A per-ROM extension or ZIP-content guess must not promote the entire root to one platform.
- When the root remains unknown, the storage folder is the lowercase original ROM-root folder name, for example `NextGen` becomes `GameData/nextgen/`. ScreenScraper uses that folder as the main workspace; other providers use its `Extras/<Provider>/` subdirectories. A per-game platform selected during fuzzy search is used for provider lookup and metadata classification; it never changes this storage folder.
- Gamelist import/save and media operations retain the complete ROM-relative path. Same-named ROMs in different subdirectories remain distinct. Provider isolation remains mandatory.
- Unknown-platform roots without a manual platform selection do not run normal automatic scraping. Selected games are routed to per-game fuzzy search. Selecting a platform is required before Search is enabled.
- Translation-page platform selection is independent state. It must not mutate the scraping-page directory platform or overwrite individual games' platform IDs.

### Media discovery in an unknown workspace

`MediaDiscoveryService` resolves both the game's platform ID and its storage folder. An empty platform ID is not, by itself, a reason to stop disk discovery: if the shared storage folder is known, the service still scans the active provider's mapped media directories and filters candidates using the ROM-relative directory. This preserves media discovery for games in mixed roots while preventing a same-basename asset from another ROM subdirectory from being displayed. Only when neither a platform ID nor a storage folder can be resolved does discovery fall back to media paths already recorded in the provider gamelist.

This behavior is covered by `MediaDiscovery_FindsExistingMediaInUnknownMixedWorkspaceWithoutGamePlatformId` and is merged into `main` in PR #275.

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
