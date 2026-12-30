# Game Metadata Manager — Development Guide

**项目 / Project:** Game Metadata Manager (GMM)  
**维护者 / Maintainer:** [chaosxplay](https://github.com/chaosxplay)  
**当前稳定版本 / Current stable release:** [v1.5.0](https://github.com/chaosxplay/GameMetadataManager/releases/tag/v1.5.0)  
**文档状态 / Document status:** Consolidated development record, updated 2026-12-30

**快速导航 / Quick links:** [简体中文](#简体中文) · [English](#english)

**项目资料 / Project docs:** [当前状态](PROJECT_STATUS.md) · [开发路线图](ROADMAP.md) · [自动化测试](TESTING.md) · [架构](ARCHITECTURE.md) · [Miximages](MIXIMAGE_GENERATOR.md)

> 本文整理了 GMM 早期“GMM开发”、GMM1～GMM23 及相关专题聊天中的重要需求和设计决策，并以当前 GitHub 主分支、已合并 PR、正式发行包和自动化测试为实现状态的核对依据。历史讨论不自动代表功能已经实现；如与当前代码和测试结果不一致，以当前代码和可复现测试结果为准。
>
> This document consolidates important requirements and design decisions from the early “GMM Development” conversation, GMM1–GMM23, and related topic-specific conversations. Implementation status is checked against the current main branch, merged pull requests, the official release package, and automated tests. Historical discussion is not proof that a feature shipped; current code and reproducible test results take precedence.

---

# 简体中文

## 1. 项目目标与当前状态

Game Metadata Manager（GMM）是一款面向 Windows x64 的免费开源便携式桌面应用，目标是提供一个可自行维护、可扩展的游戏 ROM 资料管理工具，作为 SkyscraperGUI 的免费开源替代方案。

核心工作流程：

1. 扫描 ROM 目录并识别平台。
2. 通过用户选择的资料来源查找游戏资料。
3. 下载该来源实际提供的媒体。
4. 在来源独立的工作区中查看和编辑资料。
5. 维护 ES-DE 可使用的 `gamelist.xml`。
6. 使用本地 RomNameCN 数据，或通过 Gemini、百度通用翻译和百度大模型翻译游戏简介。

**v1.5.0 已于 2026-12-30 正式发布。** 当前稳定版本使用 ScreenScraper 作为主资料源：主工作区位于 `GameData/<platform>/`，其他来源工作区位于 `Extras/<Provider>/`。不同来源的资料、媒体、翻译和 gamelist 保持独立，只有用户明确执行融合操作才更新主资料。Miximage 只读取 ScreenScraper 主媒体并输出到 `GameData/<platform>/miximages/`，不自动导出到 ES-DE `downloaded_media`。未知平台目录采用逐游戏模糊搜索；正常刮削和模糊搜索统一移除圆括号、方括号及其内部内容；街机 SteamGridDB 使用内置 MAME 索引解析规范标题。PR #265–#284 已合并；发布后的 PR #281–#283 完成版本文档、导航名称和 README 对齐，PR #284 修复 RomNameCN 平台重复日志并清理街机中文名称中的括号备注。主分支最新提交 `4c267e7` 的 Windows Build #2277 已通过 889 项测试。正式发行工作流 Windows Build #2248 已通过 889 项测试，并完成 Windows x64 构建、打包、checksum、Sigstore 签名和 GitHub Release 发布。v1.5.0 不迁移 v1.4.0 及更早版本媒体目录。详细实现见 [v1.5.0 主资料与媒体目录设计](V1.5.0_MAIN_METADATA_DESIGN.md)、[项目状态](PROJECT_STATUS.md) 和 [开发路线图](ROADMAP.md)。

### 早期专题聊天索引

除 GMM1～GMM23 连续开发记录外，项目历史还包括以下专题讨论：启动画面与应用图标、两阶段刮削提案及其后续废弃、MAME 辅助资料文件、HFSDB 资料来源调研、SteamGridDB API 申请。它们用于追溯需求和技术背景；当前有效规则以本文件“当前项目状态”、路线图和代码实现为准。

### 当前项目状态（2026-12-30）

- v1.5.0 发布后的维护已继续推进：PR #282 统一六个导航页面名称，PR #283 丰富中英文 README，PR #284 修复 RomNameCN 平台切换重复日志并清理街机中文名称中的括号备注。
- 最新主分支提交：`4c267e7cae75c620f830bc7f864ae9d2d364919b`；Windows Build #2277：889 项测试通过、0 失败、0 跳过；行覆盖率 47%，分支覆盖率 45.19%；本地化验证、Windows x64 构建、Launcher、ZIP 和 checksum 校验均通过。该工作流未执行发布/签名步骤，不代表产生了新版本发行包。

- 最新稳定版本：v1.5.0（已正式发布）。
- 正式发行 Tag 指向当前 main 发布提交；GitHub Release 及三项发行资产均已发布。
- v1.4.0 的 Miximage 功能已完成并发布；用户已完成 ES-DE 实机验证并反馈正常。v1.5.0 的 Miximage 只使用 ScreenScraper 主目录素材，输出到 `GameData/<platform>/miximages/`，不自动导出或复制到 ES-DE `downloaded_media`。
- Miximages 素材目录采用 ES-DE 一致的名称：`3dboxes` 与 `physicalmedia`。
- 来源地区优先级新增“欧洲”，默认位于“美国”之后、“其他”之前，并兼容旧配置。
- GMM 2.0 多前端支持是长期规划；v1.x 继续以 ES-DE 为目标，暂不提前启动多前端适配开发。
- 当前主线正常刮削保持不中断；未匹配或结果不满意的游戏由独立“模糊搜索”处理。旧的两阶段刮削方案已废弃，不应重新纳入路线图。

- [项目首页](https://github.com/chaosxplay/GameMetadataManager)
- [v1.5.0 Release](https://github.com/chaosxplay/GameMetadataManager/releases/tag/v1.5.0)
- [v1.5.0 下载](https://github.com/chaosxplay/GameMetadataManager/releases/download/v1.5.0/GameMetadataManager-win-x64.zip)
- [发行说明](releases/v1.5.0.md)
- [隐私政策](PRIVACY.md)
- [代码签名政策](CODE_SIGNING_POLICY.md)

## 2. 技术与发行架构

### 2.1 技术栈

- C# / .NET 8
- Windows Forms
- WebView2：嵌入式视频播放
- SQLite：LaunchBox 本地索引缓存
- GitHub Actions：Windows x64 构建、打包、校验与发布
- Sigstore Cosign：发行 ZIP 的 keyless 签名和验证

### 2.2 启动器与主程序

发行包保留独立启动器和主程序，不采用 .NET single-file 合并：

- `GMM.exe`：根目录启动器，负责启动体验及主程序启动。
- `App/GameMetadataManager.exe`：Windows Forms 主程序。
- 启动器与主程序使用项目图标；启动画面资源嵌入启动器。
- 启动画面保持 PNG alpha 透明通道，显示约 2 秒，启动文字为 `Starting...`。
- 不显示多余控制台窗口。

### 2.3 发行目录

典型发行目录：

```text
GameMetadataManager-win-x64/
├── GMM.exe
├── App/
│   └── GameMetadataManager.exe
├── conf/
│   ├── gui-settings.json
│   └── Logs/
├── GameData/
└── RomNameCN/
    └── *.csv
```

- `conf/gui-settings.json`：用户设置和来源配置。
- `conf/Logs/`：启动及运行日志，例如 `startup-YYYYMMDD.log`。
- `GameData/`：平台、来源对应的游戏列表和媒体数据。
- `RomNameCN/`：随包提供的本地 CSV 名称数据。
- MAME machine-name index 以压缩资源嵌入主程序，不要求用户运行时下载。

实际数据目录和文件名应以当前发行包及代码为准。

## 3. 主界面与功能边界

主界面采用六个主要页面，顺序固定为：

1. **刮削**：选择 ROM 目录、确认平台、选择资料来源并执行刮削。
2. **编辑**：查看和编辑当前资料来源的 `gamelist.xml`。
3. **翻译**：应用本地 RomNameCN 名称数据，或使用 Gemini、百度通用翻译和百度大模型翻译游戏简介。
4. **来源**：配置资料来源凭据、来源相关选项及区域/版本优先级。
5. **设置**：通用设置，例如代理等。
6. **关于**：项目 Logo、项目介绍、版本、作者及鸣谢。

界面底部提供运行日志显示区域。

### 3.1 刮削

- ROM 目录决定扫描范围；平台通过目录识别并可在平台下拉框中选择。
- 平台控件是选择列表，不是任意文本输入框；平台列表按街机、任天堂、世嘉、索尼、微软、其他游戏主机、计算机与计算平台、其他及新兴平台八个家族分组。
- 支持 ZIP ROM 容器；在内部扩展名能够明确识别时辅助判断平台，不明确时不猜测。
- 支持单个游戏、所选游戏和整个目录的处理。
- 支持按资料来源选择需要获取的资料和媒体类别。
- ROM 列表与右侧资料/媒体显示区域分栏呈现。
- 用户选择的 ROM 目录和平台应可靠保存，避免旧设置快照覆盖新选择。

### 3.2 编辑

- 编辑 ES-DE 兼容的 `gamelist.xml`。
- 保存前生成时间戳备份，格式为 `gamelist-YYYYMMDDHHMMSSbackup.xml`。
- 列表和当前文件路径必须与当前选中的资料来源、平台保持一致。
- 某来源没有自己的 `gamelist.xml` 时，显示空列表和“当前文件：无”，不应弹出误导性错误。
- 手动导入该来源的 XML 后，列表应重新加载。

### 3.3 翻译与 RomNameCN

两种功能相互独立：

- **RomNameCN**：本地 CSV 游戏中文名称匹配，不调用 Gemini，不提供在线下载或更新按钮。街机统一读取 `RomNameCN/arcade.csv`，按 MAME ROM 短名称及英文标题查找；普通主机平台继续使用两列 CSV 格式。
- **在线简介翻译**：支持 Gemini 3.1 Flash Lite、Gemini 3.5 Flash Lite（互为备用）、百度通用文本翻译和百度大模型文本翻译；按服务类型配置对应 API 凭据。
- 翻译目标语言独立于 UI 语言。
- 游戏名称搜索所附加的语言提示，应遵循当前翻译目标语言，而不是固定使用“中文名”。
- RomNameCN 数据来源说明应保留对开源项目作者及贡献者的致谢。

### 3.4 关于页面

- Logo 位于顶部并水平居中。
- “关于 Game Metadata Manager”和“鸣谢资料来源”作为分开的内容区域并排显示。
- 内容不需要滚动时，不应因为多余空白而出现垂直滚动条。
- 显示当前程序集版本（v1.5.0）、作者 chaosxplay，并鸣谢资料来源及 Skyscraper（Gemba）。
- 项目标题和版本随 UI 语言正确显示。

## 4. 资料来源与接入状态

当前可用来源的显示顺序为 ScreenScraper、LaunchBox、ArcadeDB、SteamGridDB、TheGamesDB、Steam、GOG；IGDB/MobyGames 未验证并禁用，HFSDB 不可用。GitHub Raw 和 GameTDB 已移除。TheGamesDB 与 GameTDB 是两个不同服务；TheGamesDB 仍保留并要求用户 API Key。

当前已验证并开放的资料来源：

| 资料来源 | 用户凭据 | 主要用途 / 限制 |
|---|---|---|
| ScreenScraper | 个人账号可选；GMM 应用开发者凭据由正式构建注入 | ROM 哈希和名称匹配、资料及多种媒体 |
| LaunchBox | 无需用户 API Key | LaunchBox 数据库资料及媒体 |
| ArcadeDB | 无需 API Key | 兼容的 MAME 街机 ROM-set 短名称 |
| SteamGridDB | API Key | Grid、Hero、Logo、Icon 等图片 |
| TheGamesDB | API Key | 游戏资料及其支持的媒体 |
| Steam | 无需用户 API Key | Steam 商店游戏资料及支持的图片 |
| GOG | 无需用户 API Key | GOG 商店游戏资料及支持的图片 |

以下项目当前仍未验证或尚未接入：

- **IGDB**：未验证，禁用。
- **MobyGames**：未验证，禁用。
- **HFSDB**：尚未接入。

不要仅因代码中存在平台映射或早期开发分支，就将未验证来源描述为可用。

### 4.1 ScreenScraper

- GMM Developer ID/Password 用于识别 GMM 应用；正式构建通过 GitHub Actions Secrets 注入。
- 用户的 ScreenScraper 会员账号可选；不填写会员账号仍可使用 GMM 提供的应用凭据进行刮削。
- 用户名和密码只填写其中一项时应提示配置不完整。
- 未配置会员账号时跳过个人账号 quota 查询，并采用保守请求节奏和单 worker。
- 配置会员账号时按账号额度和并发约束工作。
- 设置界面建议免费注册账号，并提示注册用户常见的每日 20,000 次请求额度；实际额度以服务端和账号状态为准。
- 平台 ID 通过内部平台目录映射，不要求用户手工输入服务端 ID；映射缓存约 12 小时。无法消除歧义时应明确提示，而不是猜测。
- HTTP 404 的哈希查询应允许回退到名称查询；标题搜索 404 应视为没有候选，而不是任务失败。
- 非 JSON 响应诊断记录 HTTP 状态、Content-Type、响应类型和脱敏摘要；不记录含凭据的请求 URL 或查询字符串。

**安全说明：** 构建时注入只能避免把 Developer 凭据直接写入公开源码。桌面程序中的凭据仍可能被分析和提取，不应视为服务器端秘密。

### 4.2 TheGamesDB

- 需要用户自己的 API Key。
- 平台 ID 必须使用 TheGamesDB 自身的映射，不能将 GMM 平台 ID 直接当作服务端 ID。
- 使用 v1.1 自然语言全文搜索改善召回，同时保留保守的自动匹配门槛。
- 对标题后缀、语言/地区标记和多词标题进行规范化与定向搜索。
- 过滤仅共享一个泛化词（例如 “War”）的无关结果。
- API Key 缺失应在任务初始化阶段给出明确提示。
- TheGamesDB 的月度请求额度较紧；维护者检查的账号页面显示每月 1,000 次请求。实际额度以用户自己的账号页面为准，使用时应控制请求量。

### 4.3 LaunchBox

- 使用官方 LaunchBox 元数据数据库并建立本地 SQLite 索引。
- 缓存初始化必须防止同一进程内多任务，以及多个 GMM 进程同时下载/导入/替换数据库。
- 使用进程内同步、缓存目录文件锁、唯一临时文件和原子替换。
- SQLite 缓存以不可变数据库文件方式发布，避免连接池持有临时数据库锁。
- 定期检查上游数据库更新，不能无限期使用过期缓存。
- 匹配同时考虑 canonical title 和 alternate titles，但短前缀不能作为普通平台的完整标题精确匹配，以避免把长标题误判为短标题。
- 街机查询可先解析 MAME 短名称，再尝试父集/clone 标题。
- 缓存初始化状态应准确说明：先检查本地数据库，只有缺失或需要更新时才下载/导入。

### 4.4 ArcadeDB

- 面向兼容的 MAME ROM-set 短名称，不是通用家用机 ROM 搜索源。
- 不需要用户 API Key。
- 已测试过街机 ROM 刮削场景；请求节奏应保守，服务方建议一 IP 一请求。
- ArcadeDB 不提供可用的 Bezel 资源映射，因此已移除该来源的 Bezel 刮削选项。
- 不要将 ArcadeDB 的图片字段误认为所有平台均可用。

#### 4.5 历史资料源：GitHub Raw / Libretro Thumbnails（已从当前版本移除）

- 历史实现：曾用于下载 Libretro 官方缩略图仓库中的图片；现已从资料来源目录、刮削调度、设置界面及 About 致谢中移除。
- 优先尝试精确文件名探测，避免不必要的 API 枚举。
- 精确文件名失败时，枚举实际仓库图片文件名，再使用 GMM 统一标题评分逻辑排序候选。
- 目录/仓库索引应缓存，减少 GitHub API 请求；API 请求应带有效 User-Agent。
- 文件名可能包含地区标记、标点差异或平台特定命名形式。
- 街机 ROM 可先通过内置 MAME index 解析短名称和父/clone 标题。
- 图片资源是否存在取决于 Libretro 对应平台仓库实际覆盖情况。

### 4.6 SteamGridDB

- 需要用户自己的 API Key。
- 保留 SteamGridDB autocomplete / 服务端搜索策略作为候选来源。
- 规范化完全匹配应优先。
- autocomplete 没有精确标题时，候选通过 GMM 统一 GameNameMatcher 评分。
- 只有分数足够高且明显领先的候选才自动选中；分数或领先幅度不足时保留歧义提示/人工选择。
- 街机平台的 SteamGridDB 搜索必须先将 MAME ROM-set 短名称解析为适合资料源检索的规范标题：clone 优先使用 parent 标题；描述包含 `/` 或 `~` 的多个别名时，分别加入完整标题候选，避免把整段别名拼接后查询。
- 正常刮削与模糊搜索都执行该映射；模糊搜索仍只提交一个完整标题查询，不拆成多个词或混合多轮结果。
- 不应把“接口返回了候选”直接等同于“已经找到正确游戏”。
- 具体 Grid、Hero、Logo、Icon 等媒体类别以 API 和用户配置为准。

### 4.7 Steam 与 GOG

- Steam 和 GOG 使用各自公开商店搜索及详情接口；无需用户登录账号。
- 服务端搜索、商店 ID 和平台覆盖仍由各自服务定义。
- GameCube/Wii 标识解析支持相应 ISO/GCM、WBFS 以及 Dolphin WIA/RVZ 镜像容器；读取并验证容器/光盘头部标识，不应把不支持的镜像格式视为已验证。

## 5. 统一游戏名称匹配机制

### 5.1 设计原则

GMM 的统一匹配机制用于减少不同来源各自实现名称清洗、候选生成和模糊比较所造成的不一致。统一不意味着所有来源必须放弃自己的 API、哈希、游戏 ID 或文件名策略。

匹配决策遵循以下规则：

1. **来源原生精确路径**：例如 ROM 哈希、服务端游戏 ID、精确文件名、平台专属标识。
2. **统一名称规范化**：生成稳定的比较键，处理 Unicode、大小写、标点、空白和常见拼写差异。
3. **候选标题生成**：ROM 文件名及搜索标题中的圆括号 `(...)`、方括号 `[...]` 连同括号内全部内容统一删除；不区分地区、语言、版本、碟号、dump 标记或有意义的副标题，也不保留括号内容作为备用搜索词。
4. **候选检索**：使用有界的前缀或有意义的标题词检索，不只依赖完整标题开头的少量字符。
5. **统一评分与排序**：对候选标题和别名进行相似度评分。
6. **正常刮削自动决策**：只有恰好一个候选的规范化标题/别名与搜索标题精确相等时才自动采用。没有候选、只有模糊候选、存在多个精确候选（包括不同地区记录）或其他无法唯一确定的情况，均直接跳过，不弹出人工选择窗口，也不保留待处理任务。
7. **独立的模糊搜索入口**：用户可在「刮削」页主动选中目标游戏并使用「模糊搜索」，自行修改默认 ROM 文件名或搜索关键词、重新搜索并查看候选。候选显示名称、地区、语言、发行日期及截图；截图只写入本次操作的临时缓存，操作结束后清理。用户确认候选后才执行该来源的资料获取流程。此功能是独立的人工匹配入口，不依赖正常刮削是否执行过。
8. **诊断记录**：记录匹配路径、命中标题、分数、跳过结果及必要的搜索摘要；不建立未匹配游戏的后台待处理队列。

### 5.2 标题规范化注意事项

- 对圆括号 `(...)` 和方括号 `[...]` 使用统一规则：删除括号本身及括号内全部内容。
- 正常自动刮削和手动模糊搜索必须使用相同的清理规则；不保留括号内容作为备用查询词。
- 不区分括号内容的语义；即使内容是有意义的游戏副标题，也按规则删除。
- 未使用括号包围的标题文本保持原样，再执行常规标点和空白规范化。
- 支持常见 Unicode、标点差异和罗马化长音符号等情况。
- 候选词检索应跳过常见 stop words，但保留有意义的短非拉丁文字词。
- 对 alternate titles 应与 canonical title 使用相同的比较规则。
- 对同一个游戏的多个别名应按唯一游戏 ID 聚合，避免重复别名扭曲歧义分数。
- 自动匹配必须有最低相似度门槛；单一候选并不自动意味着可信。

### 5.3 共享评分与来源专属逻辑

当前实现保留两者：

- 共享部分：标题规范化、候选生成、候选比较、模糊评分，以及正常刮削的自动匹配决策。
- 来源专属部分：API 请求方式、平台 ID、哈希查找、服务端 autocomplete、文件名探测、媒体类别和资源索引。
- 正常刮削没有候选、只有模糊候选、存在多个精确候选或无法唯一确定时，均直接跳过，不弹出人工选择窗口，也不保留待处理任务。
- 模糊搜索是独立的人工操作：用户在「刮削」页主动启动「模糊搜索」，仅处理当前选中的单个游戏和当前资料来源；无论此前是否执行过正常刮削，都可以直接使用。默认搜索词取 ROM 文件名，允许编辑后重搜；无候选时可修改关键词再次搜索。候选显示名称、游戏平台、发行日期、开发商、发行商及优先级图片预览，确认后通过同一来源的详情获取流程应用。
- 模糊搜索参考 ES-DE 3.5.0 的 REFINE SEARCH：默认填入当前游戏名称，用户编辑关键词后，资料来源只按当前完整输入重新查询；不将标题拆成多个单词并把不同查询的结果混在一起。SteamGridDB 街机搜索会先将 MAME ROM 短名称（如 `aof2`、`altbeastj`）转换为规范游戏标题后，再提交单次 autocomplete 查询。候选排序只对资料源实际返回的候选计算通用关键词覆盖率，保留所有返回项并稳定排序，不用本地评分伪造检索结果。正常刮削仍使用严格的候选合理性过滤和唯一精确匹配决策。ScreenScraper 查询必须先把 GMM 统一平台 ID 解析为 ScreenScraper 数字系统 ID，再传入 `systemeid`，确保结果限定在当前游戏平台。
- 候选窗口显示游戏名称、游戏平台、发行日期、开发商和发行商，不显示国家/地区版本、语言版本或图片有无状态。候选图片缓存属于单次模糊搜索，窗口关闭并完成操作后自动清理。常规来源按标题画面、游戏封面、游戏截图、Logo 的顺序尝试；SteamGridDB 候选专用 SteamGrid（Grid）图片，并按封面图片显示。ScreenScraper 使用搜索结果资源；TheGamesDB、MobyGames、Steam 和 GOG 会补取候选详情/美术资源后再执行统一优先级选择。
- 模糊搜索确认候选后的资料应用采用强制覆盖：来源实际返回的非空名称、简介、开发商、发行商、发行日期、类型、玩家数和评分覆盖游戏现有值，包括原有本地化名称/简介；来源未提供或返回空值的字段保留原值。该规则仅用于模糊搜索，不改变正常刮削的字段保护逻辑。
- 模糊搜索媒体下载不检查来源目录中是否已有同名媒体，直接下载并覆盖目标文件；成功后更新游戏媒体路径。仍遵守资料来源独立目录、ROM 相对目录和媒体类别设置。正常刮削及独立媒体下载的既有跳过/覆盖策略不变。

PR #58 明确补齐了 SteamGridDB 与 GitHub Raw 的共享评分路径：

- SteamGridDB：精确标题优先；无精确结果时使用 GameNameMatcher 对候选评分。
- GitHub Raw：精确文件名优先；失败时枚举仓库实际文件名并评分，达到置信度/领先幅度要求才采用。
- 其他来源保持各自已有逻辑，不因该 PR 被不必要地改变。

因此，不应笼统地说所有来源的每一步都使用完全相同的匹配流程。哈希、服务端 ID 和精确文件名等来源原生路径仍然优先；统一评分主要用于名称候选及回退路径。

### 5.4 平台映射

- GMM 使用稳定的平台标识。
- 各服务商拥有自己的平台 ID 和别名映射；不同服务商的 ID 不可互换。
- 映射集中管理，平台名称规范化逻辑复用。
- 用户界面平台选择与服务商内部 ID 映射分离。

### 5.5 街机 MAME 名称回退

- 通过官方 MAME 0.289 full driver XML 构建 machine-name index。
- 构建流程校验上游归档 SHA-256，生成压缩索引并嵌入程序。
- 用户运行时不下载 MAME 数据库。
- 可从 ROM-set 短名称解析 machine title，并考虑 clone/parent 关系及规范化候选。
- 该索引用于名称解析和匹配回退，不代表每个街机 ROM 都一定能在其他服务商找到资料。
- MAME 索引来源及致谢应在项目文档中保留。

## 6. 来源隔离与数据组织

这是 GMM 的重要架构约束：

**每个资料来源必须拥有独立的资料、媒体、简介翻译和 gamelist 工作区。**

具体要求：

- 切换来源时，加载该来源自己的资料和列表。
- 不自动从其他来源导入、复制或同步 metadata。
- 不自动跨来源同步简介翻译。
- 媒体文件存储路径必须属于目标来源；不能因为共享的内存对象中已有另一来源的媒体路径，就误判目标来源已下载媒体。
- 目标来源没有 gamelist 时，应清空旧来源的资料状态，显示空列表和无当前文件状态。
- 来源工作区应覆盖当前平台的完整 ROM 列表；即使用户只选择部分 ROM 刮削，也不能让未选中的 ROM 保留另一来源的旧资料。
- 资料卡是否显示，应依据该来源实际是否返回基本资料，而不是仅凭共享对象残留字段判断。
- 手动导入 XML 只应填充当前来源工作区。

PR #59 完成了来源数据和简介翻译隔离的关键修正。

## 7. 媒体管理与视频播放

### 7.1 文件命名

- 下载媒体使用 ROM basename 命名，不添加 `-image`、`-marquee`、`-video`、`-titlescreen` 等类别后缀。
- Bezel 变体如需并存，使用稳定的比例/类型后缀区分，避免同名覆盖。
- 检查已有文件时优先识别新命名，同时兼容旧的带类别后缀文件，避免重复下载。
- 不同来源的媒体必须隔离在各自目录中。

### 7.2 媒体展示

- 刮削页面展示游戏基本资料及可用媒体卡片。
- 基本资料和游戏手册使用项目提供的 100×100 透明 PNG 图标，按比例显示并保留透明背景。
- 媒体卡片背景略深于页面背景，以便区分。
- 图片单击打开本地原始图片。
- 媒体类别以来源实际支持的类别为准。
- ArcadeDB Bezel 选项已移除，因为该来源没有可用 Bezel 资源。

### 7.3 视频播放

- 当前实现只使用 WebView2 HTML5 video 播放路径。
- Media Foundation MFPlay 和 VLC/LibVLCSharp 均已移除，不作为回退播放器。
- 目标格式为兼容的 H.264/AVC1 视频；不引入 FFmpeg 或无关解码插件。
- 使用共享 WebView2 播放器，不为每张视频卡片重复初始化独立播放器。
- 点击视频区域切换播放/暂停；不显示额外的暂停、继续或停止按钮。
- 切换游戏时停止并清空当前媒体源；主 WebView2 实例在主窗口关闭时释放。
- 本地媒体通过 WebView2 虚拟 HTTPS 主机提供，并设置正确 MIME 类型。
- 初始化失败、媒体请求失败和不支持的媒体格式应分别记录诊断，不能把所有失败都误报为缺少 Runtime。

## 8. 平台与 ROM 支持

- 平台通过目录/平台定义识别，必要时由用户从平台下拉框选择。
- 各平台扩展名集中定义，扫描器依据平台定义决定接收哪些 ROM 文件。
- 已扩展多种平台别名，包括常见任天堂、世嘉、PlayStation 及其他复古平台。
- Nintendo 3DS 支持 `.zcci`；该变更仅扩展扫描器接受的扩展名，没有自动扩展到 `.bcci`。
- PSP 已有 ISO、CSO、PBP 扩展名扫描路径；CSO 支持保持不变。
- ZIP 作为通用 ROM 容器处理；外层 ZIP 文件名是主要游戏标题，只有单个内部 ROM 条目时才可作为回退；多文件集合不会被任意缩减为单一 ROM。内部内容按需读取，不解压到 ROM 目录。
- GameTDB 的 Wii/GameCube 标识读取扩展到 WIA/RVZ。
- 任何新增扩展名都应限定在明确的平台定义中，不要无依据地全局放宽扫描规则。

平台别名和扩展名列表可能随代码继续演进；新增平台时应同时验证平台显示名称、各来源映射、ROM 扩展名、列表路径及本地名称数据覆盖。

## 9. 本地化机制

GMM 提供三种 UI 语言：

- 简体中文：`简体中文`
- 繁体中文：`繁體中文`
- 英文：`English`

语言选择器始终使用上述原生语言名称，不随当前 UI 语言翻译成其他形式。

### 9.1 资源化规则

- UI 文本应使用统一本地化资源，不在业务代码中硬编码中文或英文界面文案。
- 主程序和独立启动器使用一致的语言资源策略。
- 动态状态、进度、日志、错误、匹配结果、媒体类别、资料来源说明和对话框按钮都必须本地化。
- 使用参数化资源模板，不通过字符串替换修改用户提供的游戏名称、ROM 文件名、路径、URL 或服务端响应内容。
- 新增资源键必须同时补齐简体中文、繁体中文和英文。
- 格式占位符必须在三种语言中保持一致。

### 9.2 自动验证

主分支已建立构建时本地化验证：

- 三种资源文件键集合必须一致。
- 不允许空资源值。
- 参数化格式占位符必须匹配。
- 扫描应用和启动器代码中的硬编码 UI 字符串。
- CI 对本地化检查失败应阻止构建通过。

截至 PR #46 的记录，三种语言资源文件均为 1,384 个键；此数字是该次合并时的记录，后续新增资源可能改变总数。

## 10. 设置、凭据和诊断

- 设置文件位于 `conf/gui-settings.json`。
- 设置写入应串行化，并使用原子更新策略，避免多个 UI 操作的旧快照覆盖最新 ROM 目录或平台。
- 用户 API Key、代理密码和个人凭据在本机使用 Windows DPAPI 保护。
- DPAPI 凭据绑定当前 Windows 用户配置，不应假设可以直接复制到另一用户账户使用。
- 运行日志保留足够的匹配和网络诊断信息，同时必须避免记录密码、API Key、完整认证 URL 或敏感查询参数。
- ScreenScraper 非 JSON 响应应区分 HTML/Cloudflare challenge、XML 错误、格式错误 JSON 和普通文本。
- HTTP 状态码与响应类型应帮助判断请求配额、网络代理、服务端错误或格式变化，而不是只显示笼统的 JSON 解析异常。

## 11. 隐私与安全边界

- GMM 不包含广告、分析或遥测功能。
- 常规 ROM 查找发送的是文件名、标题、平台标识和服务商支持的哈希等标识；正常查找流程不会上传 ROM 文件内容。
- 启动刮削、下载媒体或在线简介翻译时，会向对应第三方发送完成该操作所需的信息。
- 在线简介翻译会将所选游戏简介文本发送给用户配置的 Google Gemini 或百度翻译服务。
- 各第三方服务的 API、配额、条款和隐私政策可能变化。
- 用户应自行保管 API Key，并了解各服务的使用条款。

### 11.1 Sigstore

正式发行 ZIP 使用 Sigstore keyless 签名流程：

- GitHub Actions OIDC 身份。
- Fulcio 证书签发。
- Rekor 透明日志。
- Cosign 对发行文件进行签名和验证。
- 同时提供 SHA-256 校验文件及 `.sigstore.json` 签名 bundle。

**Sigstore 不是 Windows Authenticode 签名，也不会自动建立 Windows SmartScreen 发布者信誉。** 不应将 Sigstore 描述为消除 Windows 安全警告的保证。

## 12. 构建、打包与发布

- 正式构建由 GitHub Actions 执行。
- 目标为 Windows x64、.NET 8 self-contained。
- ZIP 应包含启动器、主程序、配置目录占位文件、GameData 目录占位文件和 RomNameCN 数据。
- 打包校验会检查 SHA256 manifest 中的文件、ZIP 实际条目和必要文件是否存在。
- 隐藏文件必须包含在 artifact 上传及 manifest 生成中；否则空目录占位文件可能在 Actions artifact 传递中丢失。
- Release 附件包括 ZIP、SHA256 和 Sigstore bundle。
- 发布流程应兼容目标 Release 已经存在的情况：存在时更新/替换附件，不存在时才创建 Release。
- 创建 Tag、创建 Release 和正式发布属于独立发布步骤，不应由普通文档或代码 PR 隐式执行。

### 12.1 v1.1.1 已验证发行结果

2026-12-19 的 v1.1.1 正式发布工作流成功完成：

- Windows x64 构建及 self-contained 发布成功。
- 包完整性与 SHA-256 检查成功。
- Cosign Sigstore 签名及验证成功（`Verified OK`）。
- v1.1.1 Release 已发布 Windows x64 ZIP、ZIP SHA-256 校验文件及 Sigstore 签名 bundle。
- 发布工作流完成 Windows x64 self-contained 构建、发行包完整性检查、SHA-256 生成，以及 Sigstore 签名与验证。
- 发布包包含启动器、主程序、配置与 GameData 目录占位文件及 RomNameCN 数据集。


### 12.3 v1.3.0 已验证发行结果

v1.3.0 GitHub Release 已正式发布，包含 Windows x64 self-contained ZIP、ZIP SHA-256 校验文件和 Sigstore keyless 签名 bundle。发行资产见 [v1.3.0 Release](https://github.com/chaosxplay/GameMetadataManager/releases/tag/v1.3.0)。本次发布工作流曾修复 publish job 缺少仓库 checkout 的问题，并将覆盖率 artifact 保留时间调整为仓库允许的 1 天。

### 12.2 v1.2.0 已验证发行结果

v1.2.0 GitHub Release 已正式发布，包含 Windows x64 self-contained ZIP、ZIP SHA-256 校验文件和 Sigstore keyless 签名 bundle。发行包可从 [v1.2.0 Release](https://github.com/chaosxplay/GameMetadataManager/releases/tag/v1.2.0) 获取。

## 13. 重要设计决策与明确放弃的方案

| 主题 | 当前决定 |
|---|---|
| 发行形态 | 保留独立 `GMM.exe` 启动器和 `App/GameMetadataManager.exe` 主程序；不改成 .NET single-file |
| 运行时 | .NET 8 self-contained，用户不必另装 .NET Runtime |
| UI 主题 | 放弃曾尝试的全局深色主题 PR #15 |
| 视频后端 | 只保留 WebView2；移除 VLC 和 MFPlay |
| 视频解码 | 不引入 FFmpeg；以 H.264/AVC1 兼容播放为目标 |
| ArcadeDB Bezel | 移除，不显示该来源不支持的 Bezel 选项 |
| RomNameCN | 本地 CSV 随包提供；不增加在线下载/更新机制 |
| 资料来源数据 | 各来源 metadata、media、translation 和 gamelist 独立 |
| 匹配机制 | 共用名称规范化与评分，但保留各来源原生 ID、哈希、精确文件名等路径 |
| UI 本地化 | 三套完整资源；不再依赖旧式子串替换来翻译动态文本 |
| 代码签名 | Sigstore keyless；明确不等同 Authenticode/SmartScreen |
| Packages | 当前面向最终用户的 ZIP 通过 GitHub Releases 分发；当前无需额外引入 GitHub Packages |

## 14. 开发历史摘要

以下按已合并 PR 的主题归纳，不将关闭但未合并的 PR 视为当前实现。

### 早期功能与媒体基础（PR #1–#14）

- 建立视频预览、图片原图打开、ScreenScraper 无会员账号使用等基础行为。
- 引入 WebView2 视频播放，并逐步移除 MFPlay 回退。
- 加入自定义游戏基本资料和游戏手册 PNG 图标。
- 统一媒体 ROM basename 命名，并保留 Bezel 比例区分。
- 明确 ArcadeDB 不提供 Bezel。

### v1.0.0 UI、缓存和 MAME 数据（PR #16–#24）

- 统一启动器与主程序图标，完善 About 页面和版本标识。
- 修复 LaunchBox 元数据缓存并发初始化和 SQLite 文件锁问题。
- 构建并嵌入 MAME 0.289 machine-name index。
- 扩展街机名称回退、Libretro 图片文件名候选和地区后缀处理。
- 建立通用模糊匹配服务及跨来源候选回退。
- 修复可空 Provider client 检查，并升级 GitHub Actions 到 Node.js 24 兼容版本。

### 匹配、来源映射与诊断（PR #25–#34）

- 统一 ROM 标题规范化和候选序列。
- 扩展 LaunchBox alternate title、别名和有界候选检索。
- 集中管理各来源平台映射。
- 加入匹配方法、候选分数、次优分数及搜索过程诊断。
- 扩展 GameTDB 对 WIA/RVZ 镜像的标识读取。
- 修复 LaunchBox 短前缀误匹配。
- 修复不同来源媒体缓存路径混用的问题。

### 本地化体系建设（PR #35–#46）

- 完善运行日志、资料标签、媒体类别和对话框本地化。
- 从旧式翻译映射迁移到资源文件及语义资源键。
- 主程序和启动器统一使用简体中文、繁体中文和英文资源。
- 覆盖手动匹配弹窗、RomNameCN、批量刮削结果和资料来源错误。
- CI 加入资源键、占位符和硬编码 UI 字符串检查。
- PR #46 是完整本地化资源体系的重要合并点。

### 设置可靠性、区域优先级与播放稳定性（PR #47–#56）

- 修复 ROM 目录及平台设置被并发旧快照覆盖的问题。
- 增加各来源独立的地区/版本优先级，默认顺序为中国大陆、台湾、日本、世界、美国、其他。
- 后续新增“欧洲”地区版本，默认插入美国之后、“其他”之前；旧版设置读取时保持兼容，不因新增选项重置用户已有优先级。
- 改进 ScreenScraper 404 处理和非 JSON 响应诊断。
- 调整资料来源列表、About 页面排版和平台选择流程。
- WebView2 播放器改为启动时初始化并由视频卡片共享，改善本地媒体映射和错误诊断。
- 改进 TheGamesDB 搜索召回和候选过滤。

### 来源隔离、统一评分补齐及发布（PR #58–#62）

- PR #58：SteamGridDB 与 GitHub Raw 补齐 GameNameMatcher 共享评分和置信度/分差判断。
- PR #59：来源资料、媒体、简介翻译和 gamelist 完整隔离。
- PR #60：Nintendo 3DS 增加 `.zcci` 扫描支持。
- PR #61：更新 README、隐私政策、v1.0.0 双语发行说明和发布工作流。
- PR #62：修复隐藏占位文件在 artifact 中丢失的问题，并增加 ZIP 内容与 SHA256 完整性校验。

### v1.1.1 平台、匹配与街机修复（PR #63–#74）

- PR #63：修复 GameTDB 3DS 封面标识，改用数据库要求的四字符 NCCH product-code 后缀，并支持从 NCSD/NCCH 与 CIA 启动内容提取。
- PR #64：TheGamesDB 人工匹配候选显示国家/地区，并根据国家信息尽力推断语言；未知值保持空白。
- PR #65：保留 TheGamesDB 候选中的续作数字标记，避免基础作与编号续作混淆。
- PR #66：SteamGridDB 候选接入统一候选评分和人工选择流程。
- PR #67：将续作身份与标题合理性过滤扩展到外部资料来源及 ScreenScraper 文件名回退；哈希精确查询不变。
- PR #68：支持通用 ZIP ROM 容器；以外层 ZIP 文件名作为主要游戏名称，仅在适用情况下使用内部单个 ROM 名称作回退，不解压到 ROM 目录。
- PR #69：统一匹配时忽略括号中的 Chinese、CHS、汉化等中文版本标签，并移除候选窗口中无用的玩家人数列。
- PR #70：整合包含 195 个系统目录项的 ES-DE 平台目录，并与 ScreenScraper 系统清单合并；保留各来源独立平台 ID。
- PR #71：刮削有结果但没有基本资料时显示实际刮削报告，不再误报 gamelist 保存失败。
- PR #72：平台选择器按八个平台家族分组，三种 UI 语言均有对应分类标签。
- PR #73：修复街机 RomNameCN 三列 CSV 读取，统一使用 `arcade.csv` 的 9,533 条映射，并按 ROM 集目录隔离街机资料。
- PR #74：更新程序、程序集和启动器版本至 v1.1.1，并准备双语发行说明。

### 关闭、未合并或被替代的工作

- PR #12（ArcadeDB Bezel）未独立合并；其移除决定已在 v1.0.0 后续工作中落实。
- PR #15（全局深色主题）关闭未合并，主题尝试已放弃。
- PR #42 的语言选择器改动关闭未合并；语言选项保留原生名称。
- PR #44 被 PR #47 的设置持久化修复取代。
- PR #45 被 PR #46 的完整本地化工作取代。
- PR #57 的 PSP 专项 GitHub Raw 模糊匹配改动未合并；随后 PR #58 将 GitHub Raw 候选评分提升为共享机制。不要把 PR #57 标为已合并。

## 15. 当前验证重点与后续工作

以下是需要持续验证的项目，不代表已承诺的新功能：

1. **SteamGridDB 回归测试**：此前用户报告一批游戏刮削失败（其中包括 *Boku no Natsuyasumi 4 - Setouchi Shounen Tantei-dan*）。PR #58 已补齐共享评分路径；仍应使用原失败 ROM 列表复测，确认候选检索、分数、分差和人工选择行为符合预期。
3. **ScreenScraper 网络诊断**：继续区分额度限制、服务端返回 HTML/Cloudflare challenge、XML 错误、无效 JSON、代理故障和普通网络错误；验证无会员账号及有会员账号两种请求节奏。
4. **GBA 与街机匹配**：保留真实 ROM 样本回归测试，特别检查短标题、别名、MAME parent/clone 和错误自动匹配。
5. **多语言回归**：新增 UI、弹窗、日志、来源错误和媒体类别必须同时通过三种语言资源验证。
6. **发行包回归**：每次正式发布都检查 ZIP 条目、隐藏目录占位文件、RomNameCN 数据、SHA256 manifest 和 Sigstore 验证。
7. **第三方 API 演进**：定期核对各来源平台覆盖、凭据要求、API 返回格式和请求限制；未验证来源继续保持禁用状态。

修复问题时应优先复现并查看 GMM 运行日志，再定位对应来源、匹配层或数据隔离层。避免为单一来源的特例改动全局逻辑，除非该行为确实属于共享匹配规则。

## 16. 贡献与变更原则

- 以主分支当前代码为准；历史聊天用于理解需求和设计背景。
- 修改前确认问题属于 UI、本地化、平台映射、匹配、来源 API、缓存、媒体或发行流程中的哪一层。
- 尽量保持 PR 范围单一，避免顺带改动其他资料来源。
- 新增 UI 文本必须同时更新三种语言资源并通过验证。
- 新增来源必须记录 API 凭据、平台映射、媒体类别、请求限制、隐私行为和测试状态。
- 匹配修改必须有精确匹配、模糊匹配、歧义候选和未找到的测试样本。
- 发行相关改动必须验证最终 ZIP，而不只验证编译成功。
- 不要把“代码已合并”“CI 构建成功”和“用户实际环境验证成功”混为一谈。

---

# English

## 1. Project purpose and current status

Game Metadata Manager (GMM) is a free and open-source portable Windows x64 desktop application. Its goal is to provide a maintainable and extensible ROM metadata manager as a free/open-source alternative to SkyscraperGUI.

Core workflow:

1. Scan a ROM directory and identify its platform.
2. Search for game metadata through a user-selected provider.
3. Download media actually offered by that provider.
4. Review and edit data in a provider-isolated workspace.
5. Maintain an ES-DE-compatible `gamelist.xml`.
6. Apply local RomNameCN data or translate game descriptions using Gemini or Baidu translation services.

**v1.5.0 was officially released on 2026-12-30.** ScreenScraper is the main metadata provider, with its main workspace under `GameData/<platform>/` and other provider workspaces under `Extras/<Provider>/`. Provider metadata, media, translations, and gamelists remain isolated unless the user explicitly integrates selected content. Miximages read only ScreenScraper main media and are written to `GameData/<platform>/miximages/`; automatic export to ES-DE `downloaded_media` is not supported. Unknown-platform ROM roots use per-game Fuzzy Search. Normal scraping and Fuzzy Search remove all parenthesized and square-bracketed title content. Arcade SteamGridDB searches use the bundled MAME index to resolve canonical titles. PRs #265–#284 are merged. Post-release PRs #281–#283 aligned release documentation, navigation labels, and the README; PR #284 fixed duplicate RomNameCN platform-selection logs and removed bracketed notes from arcade Chinese titles. The latest main-branch commit `4c267e7` passed 889 tests in Windows Build #2277. Official Windows Build #2248 passed 889 tests and completed Windows x64 packaging, checksum validation, Sigstore signing, and GitHub Release publishing. v1.5.0 does not migrate the v1.4.0-and-earlier media layout. See [the v1.5.0 design](V1.5.0_MAIN_METADATA_DESIGN.md), [project status](PROJECT_STATUS.md), and [roadmap](ROADMAP.md). Building on v1.2.0's uninterrupted batch scraping and independent fuzzy search, earlier releases also added Baidu translation providers, Gemini model fallback, and the MainForm responsibility refactoring, and expands automated regression coverage. The Windows x64 package is self-contained and does not require a separate .NET Runtime installation.

- [Repository](https://github.com/chaosxplay/GameMetadataManager)
- [Latest v1.5.0 Release](https://github.com/chaosxplay/GameMetadataManager/releases/tag/v1.5.0)
- [Windows x64 package](https://github.com/chaosxplay/GameMetadataManager/releases/download/v1.5.0/GameMetadataManager-win-x64.zip)
- [v1.5.0 release notes](releases/v1.5.0.md)
- [Privacy policy](PRIVACY.md)
- [Code signing policy](CODE_SIGNING_POLICY.md)

## 2. Technology and release architecture

### 2.1 Technology stack

- C# / .NET 8
- Windows Forms
- WebView2 for embedded video playback
- SQLite for the LaunchBox local index cache
- GitHub Actions for Windows x64 build, packaging, validation, and release
- Sigstore Cosign for keyless release signing and verification

### 2.2 Launcher and main application

The release package intentionally keeps the launcher and main application separate; it is not converted into a .NET single-file application:

- `GMM.exe`: root-level launcher and startup experience.
- `App/GameMetadataManager.exe`: Windows Forms main application.
- Both executables use the project icon; the splash resource is embedded in the launcher.
- The splash image retains PNG alpha transparency, is displayed for about two seconds, and uses the text `Starting...`.
- No extra console window should be shown.

### 2.3 Release directory

Typical package layout:

```text
GameMetadataManager-win-x64/
├── GMM.exe
├── App/
│   └── GameMetadataManager.exe
├── conf/
│   ├── gui-settings.json
│   └── Logs/
├── GameData/
└── RomNameCN/
    └── *.csv
```

- `conf/gui-settings.json`: application settings and provider configuration.
- `conf/Logs/`: startup and runtime logs, such as `startup-YYYYMMDD.log`.
- `GameData/`: platform- and provider-specific game lists and media.
- `RomNameCN/`: bundled local CSV title datasets.
- The compressed MAME machine-name index is embedded in the application; it is not downloaded at runtime.

Refer to the actual release package and code for the definitive paths and filenames.

## 3. Main UI and functional boundaries

The main window has six pages in this order:

1. **Scrape**: select a ROM directory, confirm the platform, select a provider, and run scraping.
2. **Edit**: view and edit the current provider's `gamelist.xml`.
3. **Translate**: apply local RomNameCN titles or translate descriptions using Gemini or Baidu translation services.
4. **Sources**: configure provider credentials, provider options, and region/version priority.
5. **Settings**: general settings such as network proxy configuration.
6. **About**: project logo, description, version, author, and acknowledgements.

A runtime log area is shown at the bottom of the main window.

### 3.1 Scrape

- The ROM directory defines the scan scope. The platform is detected from the directory and can be selected from a platform dropdown.
- The platform control is a selection list, not arbitrary free-text input.
- Individual games, selected games, or the entire directory can be processed.
- Scraping and media categories are selected according to the active provider.
- The ROM list and metadata/media preview are displayed in separate panes.
- The selected ROM directory and platform must be persisted reliably; stale settings snapshots must not overwrite newer selections.

### 3.2 Edit

- Edits ES-DE-compatible `gamelist.xml` files.
- Creates a timestamped backup before saving, using `gamelist-YYYYMMDDHHMMSSbackup.xml`.
- The list and current-file path must follow the selected provider and platform.
- If a provider has no gamelist of its own, show an empty list and “Current file: None” rather than a misleading error.
- A manual XML import should repopulate the editor.

### 3.3 Translate and RomNameCN

These are independent features:

- **RomNameCN** performs local CSV-based Chinese game-title matching. It does not call Gemini and has no online download/update button. Arcade matching uses the single three-column `RomNameCN/arcade.csv` dataset (MAME short name, English title, Simplified Chinese title), containing 9,533 unique ROM mappings; console platforms retain the two-column CSV format.
- **Online description translation** supports Gemini 3.1 Flash Lite and Gemini 3.5 Flash Lite with mutual fallback, Baidu General Text Translation, and Baidu LLM Text Translation. Each service uses its corresponding credentials.
- The translation target language is independent of the UI language.
- A game-name search suffix must follow the selected translation target language instead of always using a Chinese-name suffix.
- RomNameCN attribution should acknowledge the open-source project's authors and contributors.

### 3.4 About section

- The logo is centered at the top.
- “About Game Metadata Manager” and “Acknowledgements” are separate side-by-side sections.
- Avoid vertical scrolling caused only by excess blank space when the content fits.
- Show the current assembly version (v1.5.0), author chaosxplay, provider acknowledgements, and Skyscraper by Gemba.
- The application title and version must follow the selected UI language.

## 4. Providers and integration status

The current provider order is ScreenScraper, LaunchBox, ArcadeDB, SteamGridDB, TheGamesDB, Steam, and GOG, followed by disabled/unverified IGDB and MobyGames and unavailable HFSDB. GitHub Raw and GameTDB have been removed. TheGamesDB and GameTDB are different services; TheGamesDB remains supported and requires the user's API key.

The following providers are currently verified and enabled:

| Provider | User credentials | Main purpose / limitations |
|---|---|---|
| ScreenScraper | Personal account optional; GMM application developer credentials injected into official builds | ROM hash/title matching, metadata, and multiple media categories |
| LaunchBox | No user API key | LaunchBox database metadata and media |
| ArcadeDB | No API key | Compatible MAME arcade ROM-set short names |
| SteamGridDB | API key | Grid, Hero, Logo, Icon, and related artwork |
| TheGamesDB | API key | Game metadata and supported media |
| Steam | No user API key | Steam store metadata and supported artwork |
| GOG | No user API key | GOG store metadata and supported artwork |

The following remain unverified or are not integrated:

- **IGDB**: unverified and disabled.
- **MobyGames**: unverified and disabled.
- **HFSDB**: not integrated.

Do not describe a provider as usable merely because platform mappings or earlier development branches exist.

### 4.1 ScreenScraper

- GMM Developer ID/Password identify the GMM application and are injected into official builds through GitHub Actions Secrets.
- A personal ScreenScraper member account is optional; scraping can still run with GMM's application credentials when the user has not configured a member account.
- Supplying only a username or only a password must produce a clear incomplete-credentials message.
- Without member credentials, skip personal-account quota lookup and use conservative pacing with a single worker.
- With member credentials, follow account quota and concurrency constraints.
- The settings UI recommends a free registered account and mentions the commonly stated 20,000 daily requests for registered users. Actual limits depend on account and server status.
- Platform IDs are resolved through GMM's internal platform catalogue and cached for about 12 hours. Ambiguous mappings should stop with an explanation instead of guessing.
- HTTP 404 on a ROM-hash lookup should allow filename fallback; HTTP 404 on title search should mean no candidates, not a failed task.
- Non-JSON response diagnostics record HTTP status, Content-Type, response classification, and a sanitized summary. Do not log credential-bearing request URLs or query strings.

**Security note:** Build-time injection keeps Developer credentials out of the public source tree, but credentials distributed in a desktop application may still be extracted. They are not equivalent to server-side secrets.

### 4.2 TheGamesDB

- Requires the user's own API key.
- Uses TheGamesDB-specific platform mappings; a GMM platform ID must never be treated as a TheGamesDB ID.
- Uses v1.1 natural full-text search to improve recall while retaining conservative automatic-match thresholds.
- Normalizes common title suffixes and region/language tags and performs targeted multi-token searches.
- Filters unrelated results that share only a generic word such as “War”.
- Missing API-key errors should be reported clearly during task initialization.
- TheGamesDB has a restrictive monthly request quota; the account checked by the maintainer showed 1,000 requests per month. Actual limits depend on the user's own account and should be checked in its dashboard.

### 4.3 LaunchBox

- Uses the official LaunchBox metadata database and a local SQLite index.
- Cache initialization must be safe across concurrent tasks in one process and multiple GMM processes.
- Uses in-process synchronization, an exclusive cache-directory file lock, unique staging files, and atomic replacement.
- Published SQLite indexes are immutable to avoid connection-pool locks on temporary databases.
- The upstream metadata archive is checked periodically so a stale cache is not reused indefinitely.
- Matching considers canonical and alternate titles, but short prefixes must not be accepted as full canonical-title matches on ordinary platforms.
- Arcade lookups may resolve a MAME short name first, then try parent/clone titles.
- Initialization status must be accurate: check the local database first and download/import the official archive only when needed.

### 4.4 ArcadeDB

- Intended for compatible MAME ROM-set short names, not general home-console ROM searches.
- Requires no user API key.
- Arcade scraping has been tested; request pacing should remain conservative because the service recommends one request per IP.
- The ArcadeDB Bezel option was removed because the provider has no usable Bezel mapping.
- Do not imply that ArcadeDB image fields are available for every platform.

### 4.5 Historical provider: GitHub Raw / Libretro Thumbnails (removed from the current version)

- Historical implementation: retrieved artwork from Libretro's public thumbnail repositories; it has since been removed from the provider catalogue, scraping dispatch, settings UI, and About acknowledgements.
- Exact filename probes are the fast path.
- If exact filenames are absent, enumerate the actual repository artwork filenames and rank candidates with GMM's shared title-matching score.
- Cache repository/directory indexes to reduce GitHub API requests; API requests must include a valid User-Agent.
- Filenames may contain region tags, punctuation differences, or platform-specific naming conventions.
- Arcade ROMs may be resolved through the bundled MAME index, including parent/clone title candidates.
- Actual artwork availability depends on each Libretro platform repository.

### 4.6 SteamGridDB

- Requires the user's own API key.
- Retains SteamGridDB autocomplete/provider search as the source of candidates.
- A normalized exact-title match takes priority.
- If autocomplete has no exact title, rank candidates with GMM's shared GameNameMatcher.
- Automatically select only a high-confidence candidate with a clear lead; otherwise preserve ambiguity and manual selection.
- Arcade SteamGridDB searches first resolve MAME ROM-set short names to a catalogue-friendly title: clone sets prefer their parent title, and descriptions containing `/` or `~` contribute each complete alternate title separately rather than searching a concatenated string.
- Both normal scraping and fuzzy search apply this mapping; fuzzy search still submits one complete title query and does not fan out into word fragments or merge multiple query results.
- A returned candidate is not automatically a correct game match.
- Actual Grid, Hero, Logo, Icon, and other categories depend on the API and user configuration.

### 4.7 Steam and GOG

- Steam and GOG use their respective public store search and detail endpoints; GMM does not require users to log in.
- Search behavior, store IDs, and platform coverage remain provider-specific.
- GameCube/Wii identifier parsing supports the relevant ISO/GCM, WBFS, and Dolphin WIA/RVZ image containers. Container/disc header identifiers are read and validated; unsupported image formats must not be represented as verified.

## 5. Shared game-title matching

### 5.1 Design principles

GMM's shared matching mechanism reduces inconsistencies caused by each provider implementing its own title cleaning, candidate generation, and fuzzy comparison. “Shared” does not mean every provider must abandon its own API, hash, game-ID, or filename strategy.

Matching is layered:

1. **Provider-native exact path**: ROM hash, provider game ID, exact filename, or platform-specific identifier.
2. **Shared title normalization**: stable comparison keys for Unicode, case, punctuation, whitespace, and common spelling differences.
3. **Candidate generation**: remove every parenthesized `(...)` and square-bracketed `[...]` segment, including its delimiters and all enclosed content, from ROM filenames and search titles. Do not distinguish region, language, version, disc, dump tags, or meaningful subtitles, and do not retain bracketed content as fallback search terms.
4. **Candidate retrieval**: bounded prefix or meaningful-token searches rather than relying only on a few characters at the beginning of the full title.
5. **Shared ranking and scoring**: compare candidate titles and aliases with a common similarity score.
6. **Confidence and ambiguity checks**: use a minimum score and the lead over the runner-up to decide automatic matching versus user selection.
7. **Diagnostics**: record the matching path, matched title, score, runner-up, and useful search summary.

### 5.2 Title normalization rules

- Apply one rule to parentheses `(...)` and square brackets `[...]`: remove the delimiters and all enclosed content.
- Normal scraping and manual fuzzy search must use the same cleaning rule; bracketed content is never retained as a fallback query.
- Do not interpret the meaning of bracketed content; even meaningful game subtitles are removed.
- Text outside brackets is retained before normal punctuation and whitespace normalization.
- Handle common Unicode, punctuation, and romanized macron-vowel differences.
- Skip common stop words when generating search tokens, but retain meaningful short non-Latin tokens.
- Compare alternate titles using the same normalization as canonical titles.
- Group aliases by unique game ID so duplicate aliases do not distort ambiguity scoring.
- Require a minimum similarity threshold; a single candidate is not automatically trustworthy.

### 5.3 Shared scoring versus provider-specific logic

GMM retains both:

- Shared: title normalization, candidate generation, candidate comparison, fuzzy scoring, and confidence/margin checks.
- Provider-specific: API requests, platform IDs, hash lookup, autocomplete, filename probes, media categories, and resource indexes.

PR #58 historically completed the shared scoring path for SteamGridDB and GitHub Raw; GitHub Raw has since been removed from the current provider catalogue:

- SteamGridDB: exact normalized titles first; otherwise rank candidates with GameNameMatcher.
- GitHub Raw: exact filename probes first; otherwise enumerate actual repository filenames and score them, selecting only when confidence and lead thresholds are met.
- Other providers retain their existing behavior; PR #58 does not unnecessarily change them.

Therefore, it is inaccurate to say every step at every provider uses an identical matching flow. Provider-native hash, ID, and exact-filename paths remain primary; shared scoring is used for title candidates and fallback paths.

### 5.4 Platform mappings

- GMM uses stable internal platform identifiers.
- Each provider has its own platform IDs and aliases; IDs are not interchangeable.
- Provider mappings are centrally maintained and share platform-name normalization.
- UI platform selection is separate from provider-specific ID mapping.

### 5.5 Arcade MAME title fallback

- The machine-name index is generated from the official MAME 0.289 full driver XML.
- The build verifies the upstream archive SHA-256, generates a compressed index, and embeds it in the application.
- Users do not download the MAME database at runtime.
- A ROM-set short name can resolve to a machine title, with clone/parent relationships and normalized candidates considered.
- The index supports title resolution and fallback matching; it does not guarantee that every arcade ROM exists in a provider's database.
- Preserve attribution for the upstream MAME data.

## 6. Provider isolation and data organization

A core GMM architecture rule is:

**Each metadata provider must have its own metadata, media, description translations, and gamelist workspace.**

Requirements:

- Switching providers loads that provider's own data and list.
- Metadata is not automatically imported, copied, or synchronized across providers.
- Description translations are not automatically synchronized across providers.
- Media paths are valid only for the target provider's media directory. A path left in a shared in-memory object by another provider must not cause a download to be skipped.
- If the target provider has no gamelist, clear the previous provider's state and show an empty list with no current file.
- A provider workspace covers the full ROM list for the active platform, even when only a subset is selected for scraping; unselected games must not retain stale metadata from another provider.
- Whether a metadata card is displayed must reflect whether that provider actually returned metadata, not merely whether a shared object contains leftover fields.
- Manual XML import populates only the currently selected provider workspace.

PR #59 completed the key provider data and description-translation isolation work.

## 7. Media management and video playback

### 7.1 Filenames

- Downloaded media uses the ROM basename, without category suffixes such as `-image`, `-marquee`, `-video`, or `-titlescreen`.
- When multiple Bezel variants are retained, use stable aspect-ratio/type suffixes to distinguish them and prevent filename collisions.
- Prefer the new naming when checking existing files, while recognizing legacy category-suffixed names to avoid unnecessary downloads.
- Media from different providers must remain in separate directories.

### 7.2 Media presentation

- The Scrape page displays basic game information and available media cards.
- Basic game information and manuals use supplied 100×100 transparent PNG icons, preserving transparency and proportional rendering.
- Media-card backgrounds are slightly darker than the page background.
- A single click on an image opens the local original image.
- Media categories depend on what the provider actually supports.
- The ArcadeDB Bezel option was removed because the provider has no usable Bezel resource.

### 7.3 Video playback

- The current implementation uses WebView2 HTML5 video only.
- Media Foundation MFPlay and VLC/LibVLCSharp have been removed; neither is a fallback player.
- Target playback is compatible H.264/AVC1 video; do not add FFmpeg or unrelated decoder plugins.
- A shared WebView2 player is used instead of initializing one player per video card.
- Clicking the video area toggles play/pause; no extra pause, resume, or stop buttons are shown.
- Switching games stops and clears the current media source; the shared WebView2 instance is disposed when the main window closes.
- Local media is served through a WebView2 virtual HTTPS host with the correct MIME type.
- Initialization, media-request, and unsupported-format failures should have distinct diagnostics rather than all being reported as a missing Runtime.

## 8. Platforms and ROM support

- Platforms are detected from the directory and can be selected from a platform dropdown.
- Accepted extensions are defined per platform; the scanner uses the platform definition.
- Platform aliases have been expanded for common Nintendo, Sega, PlayStation, and other retro systems.
- Nintendo 3DS scanning supports `.zcci`; this change only adds that extension and does not automatically add `.bcci`.
- PSP scanning already includes ISO, CSO, and PBP; CSO support remains unchanged.
- GameTDB identifier reading has been extended to Wii/GameCube WIA/RVZ images.
- New extensions must be added to the explicitly relevant platform definition rather than globally broadening the scanner.

Platform aliases and extension lists may evolve. When adding a platform, validate its display name, provider mappings, ROM extensions, list paths, and local-title dataset coverage.

## 9. Localization

GMM provides three UI languages:

- Simplified Chinese: `简体中文`
- Traditional Chinese: `繁體中文`
- English: `English`

The language selector always uses these native labels, regardless of the active UI language.

### 9.1 Resource rules

- UI text must use shared localization resources; do not hard-code Chinese or English interface text in business code.
- The main application and standalone launcher use a consistent localization strategy.
- Dynamic status, progress, logs, errors, match results, media categories, provider descriptions, and dialog buttons must be localized.
- Use parameterized resource templates. Do not rewrite user-provided game titles, ROM filenames, paths, URLs, or provider response data through substring replacement.
- Every new resource key must be supplied in all three languages.
- Format placeholders must match across the three languages.

### 9.2 Automated validation

The main branch has build-time localization validation:

- All three resource files must have identical key sets.
- Empty resource values are disallowed.
- Parameterized format placeholders must match.
- Application and launcher code are scanned for hard-coded UI strings.
- CI must fail if localization validation fails.

At the time PR #46 was merged, all three language resource files contained 1,384 keys. This is a historical count and may change as new resources are added.

## 10. Settings, credentials, and diagnostics

- Settings are stored in `conf/gui-settings.json`.
- Settings writes must be serialized and use atomic updates so stale in-memory snapshots cannot overwrite the latest ROM directory or platform.
- User API keys, proxy passwords, and personal credentials are protected locally with Windows DPAPI.
- DPAPI credentials are tied to the current Windows user profile and should not be assumed portable to another account.
- Runtime logs should contain useful matching/network diagnostics while avoiding passwords, API keys, complete authenticated URLs, and sensitive query parameters.
- ScreenScraper non-JSON responses should distinguish HTML/Cloudflare challenges, XML errors, malformed JSON, and plain text.
- HTTP status and response classification should help distinguish quotas, proxy/network failures, server errors, and response-format changes instead of reporting only a generic JSON parsing exception.

## 11. Privacy and security boundaries

- GMM contains no advertising, analytics, or telemetry.
- Normal ROM lookup sends identifiers such as filenames, titles, platform IDs, and provider-supported hashes; it does not upload ROM file contents as part of the normal lookup workflow.
- Scraping, media downloads, and online description translation send the information required by the selected third-party service.
- Online description translation sends selected game-description text to the configured Google Gemini or Baidu service.
- Third-party APIs, quotas, terms, and privacy policies may change.
- Users are responsible for their API keys and for reviewing each service's terms.

### 11.1 Sigstore

Official release ZIP files use a Sigstore keyless signing workflow:

- GitHub Actions OIDC identity.
- Fulcio certificate issuance.
- Rekor transparency log.
- Cosign signing and verification.
- SHA-256 checksum and a `.sigstore.json` signing bundle.

**Sigstore is not Windows Authenticode signing and does not automatically establish Windows SmartScreen publisher reputation.** Do not describe Sigstore as a guarantee that Windows security warnings will disappear.

## 12. Build, packaging, and release

- Official builds run through GitHub Actions.
- Target: Windows x64, .NET 8 self-contained.
- The ZIP must include the launcher, main application, configuration-directory placeholder, GameData-directory placeholder, and RomNameCN datasets.
- Packaging validation checks manifest entries, actual ZIP contents, and required files.
- Hidden files must be included in artifact upload and manifest generation; otherwise empty-directory placeholders may be lost during Actions artifact transfer.
- Release assets include the ZIP, SHA-256 checksum, and Sigstore bundle.
- The release workflow must handle an already-existing target Release: upload/replace assets when it exists, and create a Release only when it does not.
- Creating tags, creating Releases, and publishing are separate release actions and must not be triggered implicitly by an ordinary documentation or code PR.

### 12.1 v1.1.1 release validation

The v1.1.1 official release workflow completed successfully on 2026-12-19:

- Windows x64 build and self-contained publish succeeded.
- Package-integrity and SHA-256 validation succeeded.
- Cosign Sigstore signing and verification succeeded (`Verified OK`).
- The v1.1.1 GitHub Release publishes the Windows x64 ZIP, its SHA-256 checksum, and the Sigstore signing bundle.
- The release workflow completed the Windows x64 self-contained build, package-integrity checks, SHA-256 generation, and Sigstore signing and verification.
- The package includes the launcher, main application, configuration and GameData placeholders, and RomNameCN datasets.

### 12.3 v1.3.0 release validation

The v1.3.0 GitHub Release has been published with the Windows x64 self-contained ZIP, its SHA-256 checksum, and a Sigstore keyless signing bundle. See the [v1.3.0 Release](https://github.com/chaosxplay/GameMetadataManager/releases/tag/v1.3.0). The release workflow was also corrected to check out the repository in the publish job and to use the repository's one-day artifact-retention limit for coverage reports.

### 12.2 v1.2.0 release validation

The v1.2.0 GitHub Release has been published with the Windows x64 self-contained ZIP, its SHA-256 checksum, and a Sigstore keyless signing bundle. The release assets are available from the [v1.2.0 Release](https://github.com/chaosxplay/GameMetadataManager/releases/tag/v1.2.0).

## 13. Important design decisions and rejected approaches

| Topic | Current decision |
|---|---|
| Release layout | Keep separate `GMM.exe` launcher and `App/GameMetadataManager.exe` main app; do not convert to .NET single-file |
| Runtime | .NET 8 self-contained; users do not install the .NET Runtime separately |
| UI theme | The attempted global dark-theme PR #15 was abandoned |
| Video backend | Keep WebView2 only; remove VLC and MFPlay |
| Video decoding | Do not add FFmpeg; target H.264/AVC1-compatible playback |
| ArcadeDB Bezel | Remove the option because the provider does not support usable Bezel resources |
| RomNameCN | Bundle local CSV data; do not add online download/update functionality |
| Provider data | Isolate metadata, media, translations, and gamelists per provider |
| Matching | Share normalization/scoring while retaining provider-native IDs, hashes, and exact filename paths |
| UI localization | Three complete resource sets; do not rely on legacy substring replacement for dynamic text |
| Code signing | Sigstore keyless; explicitly not Authenticode/SmartScreen |
| GitHub Packages | Distribute the end-user ZIP through GitHub Releases; no additional Packages registry is currently needed |

## 14. Development history summary

The following groups merged pull requests by topic. Closed but unmerged PRs are not treated as current implementation.

### Early features and media foundations (PRs #1–#14)

- Established video previews, opening original images, and ScreenScraper use without a member account.
- Introduced WebView2 video playback and progressively removed the MFPlay fallback.
- Added custom PNG icons for basic game information and manuals.
- Standardized ROM-basename media filenames while preserving Bezel aspect-ratio distinctions.
- Confirmed that ArcadeDB does not provide Bezel.

### v1.0.0 UI, caching, and MAME data (PRs #16–#24)

- Unified launcher/main-app icons and refined the About page and version display.
- Fixed concurrent LaunchBox metadata-cache initialization and SQLite file-lock issues.
- Built and embedded the MAME 0.289 machine-name index.
- Expanded arcade title fallback, Libretro filename candidates, and region-suffix handling.
- Added shared fuzzy matching and cross-provider candidate fallback.
- Fixed nullable provider-client checks and upgraded GitHub Actions to Node.js 24-compatible versions.

### Matching, provider mappings, and diagnostics (PRs #25–#34)

- Unified ROM title normalization and candidate sequences.
- Expanded LaunchBox alternate-title, alias, and bounded candidate retrieval.
- Centralized provider-specific platform mappings.
- Added matching-method, candidate-score, runner-up, and search diagnostics.
- Extended GameTDB identifier reading to WIA/RVZ images.
- Prevented LaunchBox short-prefix false matches.
- Fixed cross-provider media-cache path confusion.

### Localization system (PRs #35–#46)

- Completed localization for runtime logs, metadata labels, media categories, and dialogs.
- Migrated legacy translation mappings to resource files and semantic keys.
- Unified Simplified Chinese, Traditional Chinese, and English resources across the main application and launcher.
- Covered manual match dialogs, RomNameCN, batch-scraping results, and provider errors.
- Added CI checks for resource keys, placeholders, and hard-coded UI strings.
- PR #46 is a key milestone for the complete localization-resource system.

### Settings reliability, region priority, and playback stability (PRs #47–#56)

- Fixed concurrent stale settings snapshots overwriting the ROM folder and platform.
- Added provider-specific region/version priority; the default order is Mainland China, Taiwan, Japan, World, USA, Other.
- Improved ScreenScraper 404 handling and non-JSON response diagnostics.
- Refined the provider list, About layout, and platform selection.
- Changed WebView2 playback to a startup-initialized shared player and improved local media mapping and diagnostics.
- Improved TheGamesDB search recall and candidate filtering.

### Provider isolation, shared scoring, and release (PRs #58–#62)

- PR #58: completed shared GameNameMatcher scoring and confidence/margin checks for SteamGridDB and GitHub Raw.
- PR #59: isolated provider metadata, media, description translations, and gamelists.
- PR #60: added Nintendo 3DS `.zcci` scanning.
- PR #61: updated README, privacy policy, bilingual v1.0.0 release notes, and release workflow.
- PR #62: fixed hidden placeholder loss in artifacts and added ZIP-content and SHA-256 integrity validation.

### v1.1.1 platform, matching, and arcade fixes (PRs #63–#74)

- PR #63: Fixed GameTDB 3DS artwork identifiers using the required four-character NCCH product-code suffix, extracted from NCSD/NCCH images and CIA boot content.
- PR #64: Added country/region labels to TheGamesDB manual candidates and best-effort language labels inferred from country metadata; unknown values remain blank.
- PR #65: Preserved numeric sequel markers in TheGamesDB candidates to prevent base titles and numbered sequels from being mixed.
- PR #66: Routed SteamGridDB candidates through shared scoring and manual selection.
- PR #67: Applied sequel identity and title-plausibility filtering to external providers and ScreenScraper filename fallback; hash lookups remain unchanged.
- PR #68: Added universal ZIP ROM-container support without extracting entries into the ROM directory.
- PR #69: Ignored Chinese localization markers such as Chinese, CHS, and 汉化 during matching and removed the unused player-count column.
- PR #70: Added the 195-entry ES-DE systems catalogue and runtime union with ScreenScraper systems while preserving provider-specific platform IDs.
- PR #71: Showed the actual scrape report when a provider returned results but no basic metadata, instead of a misleading gamelist-save failure.
- PR #72: Grouped the platform selector into eight localized platform families.
- PR #73: Fixed arcade three-column RomNameCN parsing, consolidated 9,533 mappings in `arcade.csv`, and isolated metadata by arcade ROM-set folder.
- PR #74: Updated application, assembly, and launcher versions to v1.1.1 and prepared bilingual release notes.

### Closed, unmerged, or superseded work

- PR #12 (ArcadeDB Bezel) was not independently merged; its removal decision was carried into later v1.0.0 work.
- PR #15 (global dark theme) was closed unmerged and the theme attempt was abandoned.
- PR #42's language-selector changes were closed unmerged; native language labels were retained.
- PR #44 was superseded by the settings-persistence fix in PR #47.
- PR #45 was superseded by the complete localization work in PR #46.
- PR #57's PSP-specific GitHub Raw fuzzy matching was not merged; PR #58 subsequently generalized GitHub Raw candidate scoring. Do not list PR #57 as merged.

## 15. Current validation focus and follow-up work

These are continuing validation tasks, not commitments to new features:

1. **SteamGridDB regression testing**: the user previously reported a batch of scraping failures, including *Boku no Natsuyasumi 4 - Setouchi Shounen Tantei-dan*. PR #58 added the shared scoring path; retest the original failed ROM set to confirm candidate retrieval, scores, margins, and manual-selection behavior.
3. **ScreenScraper network diagnostics**: continue distinguishing quota limits, HTML/Cloudflare challenges, XML errors, malformed JSON, proxy failures, and ordinary network errors. Test both optional-member-account modes and their request pacing.
4. **GBA and arcade matching**: retain real-ROM regression samples, especially short titles, aliases, MAME parent/clone candidates, and incorrect automatic matches.
5. **Localization regression**: every new UI string, dialog, log, provider error, and media category must pass all three language-resource checks.
6. **Release-package regression**: for every formal release, inspect ZIP entries, hidden directory placeholders, RomNameCN data, SHA-256 manifest, and Sigstore verification.
7. **Third-party API changes**: periodically review provider platform coverage, credential requirements, response formats, and request limits. Keep unverified providers disabled.

When investigating a failure, reproduce it and inspect the GMM runtime log before changing code. Identify whether the problem belongs to a provider, matching layer, or data-isolation layer. Avoid changing global behavior for a provider-specific edge case unless the behavior is genuinely part of the shared matching rules.

## 16. Contribution and change principles

- Treat current main-branch code as authoritative; use historical conversations for requirements and design context.
- Before editing, identify whether the issue belongs to UI, localization, platform mapping, matching, provider API, caching, media, or release infrastructure.
- Keep pull requests narrowly scoped and avoid unrelated provider changes.
- Every new UI string must be added to all three language resources and pass validation.
- A new provider must document API credentials, platform mapping, media categories, request limits, privacy behavior, and test status.
- Matching changes must include exact-match, fuzzy-match, ambiguous-candidate, and no-result samples.
- Release changes must validate the final ZIP, not just a successful compilation.
- Do not confuse “code merged”, “CI build passed”, and “verified in the user's actual environment”.


---

## Automated tests / 自动化测试

### 简体中文

自动化测试项目位于 `tests/GameMetadataManager.Tests`，通过解决方案统一管理，当前包含 59 个 C# 测试源文件。测试项目使用 xUnit，目标框架为 `net8.0-windows`，并引用主程序项目；测试覆盖核心逻辑和服务边界，不启动 Windows Forms 主界面，也不调用真实资料来源 API（网络行为通过模拟 HTTP 响应验证）。

在安装 .NET 8 SDK 的 Windows 环境中运行：

```powershell
dotnet restore GameMetadataManager.sln
dotnet test GameMetadataManager.sln --configuration Release --no-restore
```

当前自动化测试覆盖：

- `GameNameMatcher`：标题规范化、地区/语言发行标记清理、Unicode 兼容处理、续作编号识别、候选合理性、别名匹配及续作保护、无效候选过滤、搜索词生成（回退标题、ROM 文件名、单 ROM ZIP 内部文件名和游戏资料名）、别名去重和评分排序。
- `GameMatchDecisionPolicy`：正常刮削的统一自动匹配决策；仅当合理候选中存在唯一的规范化精确标题匹配时自动选择。无候选、模糊候选或多个精确候选均跳过，不弹出人工选择窗口，也不创建待处理任务。
- `CandidateScreenshotCache`：按标题画面、游戏封面、游戏截图、Logo 的优先级逐个尝试候选图片；下载首张可用图片到单次模糊搜索专属临时目录，并校验 PNG/JPEG/GIF/BMP 文件签名和大小。某一类资源请求失败或不是有效图片时继续尝试下一类；全部失败不会阻断候选选择，操作结束时清理目录。
- `RegionVersionPriority`：地区别名归一化、默认/自定义优先级、重复与无效项目清理，以及不同资料来源之间的优先级隔离。
- `RomArchiveSupport`：ZIP 内 ROM 平台识别、歧义平台拒绝、单 ROM 文件名识别、macOS 元数据排除、文件头读取及取消处理。
- `HashService`：CRC32、MD5、SHA-1 已知值校验；单 ROM ZIP 按内部 ROM 内容计算，多 ROM 压缩包及无受支持 ROM 条目的压缩包按容器计算，并忽略 macOS 元数据和嵌套 ZIP 条目。
- `GamelistXmlStore`：XML 特殊字符往返、所有 XML 读取入口拒绝 DTD/外部实体、独立资料来源工作区中的多层 ROM 子目录相对路径、不同深层子目录同名 ROM 区分、各资料来源导入时游戏资料和媒体路径隔离，以及旧版 gamelist 媒体路径相对于资料来源工作区解析。
- `UnifiedPlatformDatabase`：ES-DE 与 ScreenScraper 平台目录合并、街机系统映射及 ScreenScraper 独有系统保留。
- `RomScanner`：递归扫描、平台扩展名过滤、根目录与 `cps1` 子目录中同名 ROM 的独立保留及完整路径区分、未指定平台时的唯一扩展名自动识别、歧义扩展名保持 unknown、ZIP 内 ROM 平台识别、媒体/缓存目录排除、扫描进度和取消行为。
- `RomNameCnStore`：主机 CSV 与街机三列 CSV 的本地名称匹配。
- `SettingsStore`：设置读写、各资料来源独立的资料/媒体类别与地区优先级持久化、空配置集合恢复、代理地址迁移，以及最新 ROM 目录/平台值的并发保护。
- `AppPaths`：资料来源/平台目录隔离、媒体类别路径、ROM 子目录保留，以及平台/来源目录名的点路径段拒绝和媒体路径穿越防护。
- `MetadataJsonStore`：资料 JSON 持久化、来源 ID/媒体字段保留、缺失 ID 和空字典恢复；保存中断或取消时保留旧文件并清理临时文件。
- `ProviderPlatformMappings`：ScreenScraper、TheGamesDB、MobyGames 独立平台 ID，以及来源别名和 LaunchBox 名称映射。
- `SourceProviderCatalog`：资料来源显示顺序、唯一名称、来源可用状态、分类键唯一性、大小写无关查找，以及本地化资源键完整性。
- `SourceProviderLocalization`: verifies every provider description, unavailable-state message, and supported media-category label exists with a non-empty value and no duplicate key in all three language resource files.
- `ProviderAliasCoverage`：ScreenScraper、TheGamesDB、IGDB、MobyGames、LaunchBox 的来源专属别名及街机 Atomiswave 别名跨来源隔离。
- `ArcadeDbClient`：使用模拟 HTTP 响应验证 MAME ROM-set 查询字段映射、扩展媒体合并、空结果缓存、HTTP 429 错误、无效 JSON 和输入校验；媒体下载覆盖 URL 校验、Content-Type 扩展名回退、文件名清理、HTTP 错误/空响应及请求取消。
- `TheGamesDbClient`：使用模拟 HTTP 响应验证 API Key 额度解析、密钥查询参数编码、API 状态错误、HTTP 429、无效 JSON、来源专属平台 ID 解析与搜索过滤/排序、游戏详情字段及开发商/发行商/类型/地区名称解析、空搜索输入和取消请求，以及游戏图片集合解析、原始图片 URL 拼接和缺失图片集合处理。
- `IgdbClient`：使用模拟 HTTP 响应验证 Twitch 客户端凭据令牌、IGDB 平台解析与别名过滤、游戏字段/发行日期/公司/媒体/备用名称映射、未知平台与空标题校验、令牌端点错误、API 429/500 状态码传播、异常令牌响应处理、请求取消，以及注入 HttpClient 的资源所有权。
- `MobyGamesClient`：使用模拟 HTTP 响应验证 API Key 查询参数、Pac-Man 连接探测请求及可用响应识别、MobyGames 平台 ID 与别名过滤、搜索结果平台字段、详细资料/开发商/发行商/类型/平台发行日期映射、封面与截图平台筛选及 HTTPS 规范化、HTTP 429/500 状态码传播、请求前取消、输入校验，以及注入 HttpClient 的资源所有权。
- `ScreenScraperClient`：使用模拟 HTTP 响应验证无会员账号时的开发者凭据连接、会员账号连接、部分会员凭据提前拒绝、ROM 整包 CRC/MD5/SHA1 哈希查询及文件名回退匹配、游戏字段/多语言名称/媒体映射、系统目录解析、会员配额字段解析与凭据编码、缺少会员凭据时提前拒绝、404 空结果、HTTP 状态码映射、服务端额度错误分类、HTML/无效 JSON 响应诊断与凭据脱敏、媒体文件识别与 NOMEDIA 响应，以及取消请求。
- `LaunchBoxClient`：使用临时 SQLite 数据库验证本地资料字段和评分映射、发行日期回退、媒体类别映射、备用名称匹配、续作编号保护、无匹配结果，以及指定数据库路径时不发起网络请求；缓存初始化测试验证模拟 Metadata.zip 下载、SQLite 索引构建与校验、临时文件清理，以及新客户端复用有效缓存而不重复下载。
- `PcStoreClient`（SteamGridDB）：使用模拟 HTTP 响应验证候选搜索及 ID 去重、Bearer API Key、401/429 错误、缺少 API Key、Grid/Hero/Logo/Icon 媒体映射、媒体缺失与 404、媒体接口 401/429/500 状态传播、媒体请求取消及非 HTTP 图片地址过滤。
- `PcStoreClient`（GOG）：使用模拟 HTTP 响应验证商品搜索参数、候选字段映射及无效项目过滤、商品详情字段/开发商/发行商/类型映射、描述与发行日期解析、封面/背景/截图映射、无标题商品、HTTP 错误及请求取消。
- `PcStoreClient`（Steam）：使用模拟 HTTP 响应验证商店搜索 URL、候选字段映射及无效项目过滤、App Details 成功/失败响应、游戏资料/开发商/发行商/类型/发行日期映射、描述 HTML 清理、封面/背景/截图映射、HTTP 错误及请求取消。
- `NetworkHttpClientFactory`：验证直连/禁用代理、HTTP/HTTPS/SOCKS 代理配置、代理地址和端口校验、未知代理类型拒绝，以及默认/自定义 HTTP 超时。
- `WebView2VideoScript`：验证本地视频文件名中的空格、保留字符和 Unicode URL 编码，以及媒体 URI 通过 JSON 安全嵌入 JavaScript 播放脚本，防止脚本注入。
- `BaiduTranslationClient` 与 `BaiduLlmTranslationClient`：使用模拟 HTTP 响应验证通用翻译和大模型翻译的鉴权、请求构造、长文本分段、响应解析、错误处理及取消行为。
- `GeminiTranslationClient`：使用模拟 HTTP 响应验证 API Key 缺失、成功翻译及文本规范化、非重试型 HTTP 错误、空候选、截断响应、无效 JSON、请求发出前取消、临时 HTTP 错误重试等待期间取消，以及注入 HttpClient 的资源所有权。
- `CredentialProtection`：在 Windows DPAPI 当前用户范围内验证 API 凭据保护/解保护往返，以及损坏密文的异常处理。
- `MameMachineIndex`：验证内嵌 MAME 0.289 索引完整性、ROM basename/大小写解析、clone/parent 搜索候选及未知名称处理。

GitHub Actions 的 `Windows Build` 工作流在 `main` 推送、针对 `main` 的 PR、版本标签和手动触发时运行。Windows 构建 job 会先执行本地化验证，再运行自动化测试与覆盖率采集，随后才进行 Release 构建和打包。覆盖率使用 `dotnet-coverage` 生成 Cobertura 报告，仅包含 `GameMetadataManager.dll`；工作流会汇总行覆盖率和分支覆盖率，并上传原始报告及日志（artifact 保留 1 天）。当前工作流要求报告存在且包含已检测的应用程序代码，但没有设置最低覆盖率百分比门槛。新增测试应使用临时目录和本地数据，不依赖用户真实 ROM 库、真实网络服务或 API Key。

### English

The automated test project is located at `tests/GameMetadataManager.Tests` and is included in the solution. It currently contains 59 C# test source files, uses xUnit, targets `net8.0-windows`, and references the application project. Tests cover core logic and service boundaries without launching the main Windows Forms UI or calling live metadata-provider APIs; network behavior is verified with mocked HTTP responses.

Run the tests on Windows with the .NET 8 SDK:

```powershell
dotnet restore GameMetadataManager.sln
dotnet test GameMetadataManager.sln --configuration Release --no-restore
```

Current automated coverage includes:

- `GameNameMatcher`: title normalization, region/language release-tag cleanup, Unicode compatibility handling, sequel markers, candidate plausibility and alternate-title protection, invalid-candidate filtering, search-term generation (fallback title, ROM filename, single-ROM ZIP entry filename, and metadata name), alias deduplication, and score ranking.
- `GameMatchDecisionPolicy`: shared automatic matching policy for normal scraping; automatically selects only one normalized exact-title candidate. No candidates, fuzzy-only candidates, multiple exact candidates, and otherwise ambiguous results are skipped without opening manual selection or retaining pending work.
- Fuzzy search is an independent manual matching action started from the **Scrape** page by selecting a game and choosing **Fuzzy Search**. It can be used whether or not normal scraping has run. The user can edit the default ROM filename search term, retry after an empty result, inspect candidate name, platform, release date, developer, publisher, and one cached artwork preview, then confirm before metadata is applied. The preview tries title screen, cover, screenshot, and logo in that order and falls back to the next type when an asset is unavailable. Deferred fuzzy-search execution does not write a redundant success/not-found/failure count summary to the run log; meaningful search, matching, download, cancellation, and error messages remain.
- Candidate artwork is downloaded into an operation-scoped temporary directory, validated, and deleted when fuzzy search finishes. ScreenScraper and IGDB reuse search-result screenshots; TheGamesDB, MobyGames, Steam, and GOG fetch candidate artwork on demand through the configured proxy. SteamGridDB candidates use their Grid artwork as the preview image rather than requesting Hero or Logo assets.
- After a candidate is confirmed in fuzzy search, non-empty metadata fields returned by that provider overwrite existing game values, including localized names and descriptions. Fields absent or empty in the new result are preserved. This forced replacement is limited to fuzzy search; normal scraping keeps its existing field-protection behavior.
- Fuzzy-search media downloads do not skip files because a provider-specific destination already contains the same media. Newly downloaded media replaces the destination file and updates the game media path, while retaining provider-isolated folders, ROM-relative paths, and the configured media-category selection. Normal scraping and standalone media-download policies are unchanged.
- `CandidateScreenshotCache`: validates supported image signatures and size limits, tolerates per-candidate network/image failures, and removes the operation cache directory on disposal.
- `RegionVersionPriority`: region alias normalization, default/custom ordering, invalid/duplicate entry cleanup, and provider-specific preference isolation.
- `RomArchiveSupport`: ZIP platform inference, ambiguous-platform rejection, single-ROM filename detection, macOS metadata exclusion, entry-prefix reading, and cancellation.
- `HashService`: known CRC32/MD5/SHA-1 values; single-ROM ZIP payload hashing, multi-ROM or unsupported-entry archive-container hashing, and exclusion of macOS metadata and nested ZIP entries.
- `GamelistXmlStore`: XML special-character round trips, DTD/external-entity rejection across every XML read entry point, multi-level ROM subdirectory paths from separate provider workspaces, disambiguation of same-named ROMs in different nested folders, provider-specific metadata/media isolation during import, and legacy gamelist media paths resolved relative to each provider workspace.
- `UnifiedPlatformDatabase`: ES-DE and ScreenScraper catalogue union, generic arcade mapping, and preservation of ScreenScraper-only systems.
- `RomScanner`: recursive scanning, selected-platform extension filtering, preservation and full-path distinction of same-named ROMs in the root and `cps1` subdirectory, unique-extension auto-detection when no platform is selected, ambiguous extensions remaining unknown, platform detection from ZIP contents, ignored media/cache directories, progress reporting, and cancellation.
- `RomNameCnStore`: local console CSV lookup and the three-column arcade CSV format.
- `SettingsStore`: settings round-tripping; independent per-provider metadata/media category and region-priority persistence; recovery of null optional collections; DPAPI-protected API credential and proxy-password persistence; plaintext API-key migration; invalid encrypted-payload recovery; legacy proxy-address migration; and preservation of the latest ROM folder/platform values.
- `AppPaths`: provider/platform directory isolation, media-category paths, ROM subdirectory preservation, rejection of dot-segment platform/provider names, and rooted-path/traversal protection.
- `MetadataJsonStore`: metadata JSON persistence, provider ID/media preservation, recovery of missing IDs or null dictionaries, and atomic-save failure/cancellation cleanup that preserves the previous file.
- `ProviderPlatformMappings`: provider-specific ScreenScraper, TheGamesDB, and MobyGames IDs, aliases, and LaunchBox platform names.
- `SourceProviderCatalog`: provider display order, unique names, availability state, unique category keys, case-insensitive lookup, and localization resource-key integrity.
- `SourceProviderLocalization`: verifies every provider description, unavailable-state message, and supported media-category label exists with a non-empty value and no duplicate key in all three language resource files.
- `ProviderAliasCoverage`: provider-specific aliases for ScreenScraper, TheGamesDB, IGDB, MobyGames, and LaunchBox, including arcade Atomiswave alias isolation across providers.
- `ArcadeDbClient`: mocked HTTP coverage for MAME ROM-set field mapping, extended-media merging, cached empty results, HTTP 429 handling, malformed JSON, and input validation; media downloads cover URL validation, Content-Type extension fallback, filename sanitization, HTTP errors/empty bodies, and request cancellation.
- `TheGamesDbClient`: mocked HTTP coverage for API-key allowance parsing and query encoding, API-level errors, HTTP 429 and malformed JSON, provider-specific platform ID resolution, platform-filtered natural search and candidate ordering, game-detail fields and developer/publisher/genre/region/country lookup resolution, blank search input and cancellation, plus image collection parsing, original URL construction, and missing image collections.
- `IgdbClient`: mocked HTTP coverage for Twitch client-credential tokens, IGDB platform resolution and alias filtering, game/release-date/company/artwork/alternate-name mapping, unknown-platform and blank-title validation, token-endpoint errors, API 429/500 status propagation, malformed token responses, request cancellation, and ownership of injected HttpClient instances.
- `MobyGamesClient`: mocked HTTP coverage for API-key query parameters, the Pac-Man connection probe and successful-response detection, MobyGames platform IDs and alias filtering, search-result platform fields, detail/developer/publisher/genre/platform-release-date mapping, platform-filtered cover and screenshot selection with HTTPS normalization, HTTP 429/500 status propagation, pre-network cancellation, input validation, and ownership of injected HttpClient instances.
- `ScreenScraperClient`: mocked HTTP coverage for developer-credential connection without a member account, member-account connection, early rejection of partial member credentials, full-ROM CRC/MD5/SHA1 lookup and filename-search fallback, game-field/multilingual-title/media mapping, system-catalog parsing, member quota-counter parsing and credential encoding, early rejection when member credentials are missing, 404 no-result handling, HTTP status mapping, provider quota-error classification, HTML/malformed-JSON diagnostics with credential redaction, media-file detection and NOMEDIA responses, and request cancellation.
- `LaunchBoxClient`: temporary SQLite database coverage for local metadata/rating mapping, release-date fallback, media-category mapping, alternate-title matching, sequel-marker protection, no-result handling, and zero network requests when a database path is configured. Cache-initialization coverage verifies a mocked Metadata.zip download, SQLite index creation and validation, staging-file cleanup, and reuse of a valid cache by a new client without downloading again.
- `PcStoreClient` (SteamGridDB): mocked HTTP coverage for candidate search and ID deduplication, Bearer API-key authentication, search 401/429 errors, missing API keys, Grid/Hero/Logo/Icon media mapping, missing media and 404 responses, media-endpoint 401/429/500 propagation, media-request cancellation, and rejection of non-HTTP artwork URLs.
- `PcStoreClient` (GOG): mocked HTTP coverage for search parameters, candidate mapping and invalid-entry filtering, product-detail fields/developer/publisher/genre mapping, description and release-date parsing, cover/background/screenshot mapping, unnamed products, HTTP errors, and request cancellation.
- `PcStoreClient` (Steam): mocked HTTP coverage for store-search URL construction, candidate mapping and invalid-entry filtering, App Details success/failure responses, game metadata/developer/publisher/genre/release-date mapping, HTML description cleanup, header/background/screenshot mapping, HTTP errors, and request cancellation.
- `NetworkHttpClientFactory`: verifies direct/no-proxy modes, HTTP/HTTPS/SOCKS proxy configuration, proxy address and port validation, rejection of unknown proxy types, default/custom HTTP timeouts, and end-to-end SOCKS5 no-authentication and username/password handshakes against a local test proxy.
- `WebView2VideoScript`: verifies URL escaping for spaces, reserved characters, and Unicode video file names, plus JSON-safe embedding of media URIs in the JavaScript playback script to prevent script injection.
- `BaiduTranslationClient` and `BaiduLlmTranslationClient`: mocked HTTP coverage for authentication, request construction, long-text segmentation, response parsing, error handling, and cancellation for both general text translation and LLM translation.
- `GeminiTranslationClient`: mocked HTTP coverage for missing API keys, successful translation and text normalization, non-retryable HTTP errors, empty candidates, truncated responses, malformed JSON, cancellation before a request, cancellation during a transient HTTP retry delay, and ownership of injected HttpClient instances.
- `CredentialProtection`: Windows current-user DPAPI protection/unprotection round trips for API credentials and handling of corrupted encrypted payloads.

The `Windows Build` GitHub Actions workflow runs on pushes to `main`, pull requests targeting `main`, version tags, and manual dispatch. Its Windows build job validates localization, runs automated tests with coverage, and only then proceeds to the Release build and packaging. `dotnet-coverage` generates a Cobertura report scoped to `GameMetadataManager.dll`; the workflow summarizes line and branch coverage and uploads the report and diagnostic log as a one-day artifact. The workflow requires a non-empty report containing instrumented application code, but does not enforce a minimum coverage percentage. Tests should use temporary directories and local data, without depending on users' ROM libraries, live network services, or API keys.


## ScreenScraper live media validation

The live catalogue and representative-asset check is intentionally separate from the offline Windows Build workflow. See [ScreenScraper Live Media Validation](SCREENSCRAPER-LIVE-VALIDATION.md) for the manual workflow, required developer secrets, sample game, approved 14-type mapping, and downloadable validation artifact.


## 未知平台目录与逐游戏模糊搜索 / Unknown-platform directories and per-game fuzzy search

### 简体中文

- 目录平台只能来自显式平台选择、已识别的目录名称或当前目录对应的已保存手动选择；不得使用单个 ROM 的扩展名、ZIP 内容或文件名猜测结果，将未知/混合目录整体提升为某个平台。
- 未识别平台且用户未手动选择时，扫描不弹出阻塞式平台确认窗口；状态栏和日志说明该目录进入“仅模糊搜索”模式。此目录中的每个游戏都必须通过独立模糊搜索处理，禁止正常自动刮削。
- 用户多选游戏执行“刮削所选游戏”时，按游戏逐个打开模糊搜索；当前游戏完成、跳过、无结果或失败后继续下一个。取消当前游戏不影响其他游戏；全局取消才终止剩余队列。
- 每个游戏独立选择资料源、游戏平台、关键词和候选。默认资料源为当前资料源；若当前资料源不支持模糊搜索，则使用第一个可用的模糊搜索来源。当前 ROM 目录已识别平台时，平台默认选中该平台；目录未识别时保持未选择。平台使用 GMM canonical ID，切换资料源时保留平台选择。
- 所有资料源的模糊搜索都必须先选择 GMM 平台，选择后“搜索”按钮才可用。支持平台筛选的来源使用该平台筛选候选；Steam、GOG 和 SteamGridDB 不提供平台筛选，仍可正常搜索，所选平台仅用于确认游戏的平台归属。界面不再显示平台必选或来源不支持平台筛选的提示。平台选择只影响搜索筛选和游戏归属，不得改变 ROM 目录对应的 GameData 存储位置。
- UI 只使用 GMM 统一平台 ID；ScreenScraper、TheGamesDB、IGDB、MobyGames、LaunchBox 等来源的平台 ID 必须在各自客户端内部映射。来源切换时不得复用另一个来源的 ID。来源支持平台筛选时，所选 GMM 平台转换为该来源的 ID；空平台搜索必须省略平台参数。
- 候选确认后优先按来源游戏 ID 获取详情，不再重新执行关键词搜索。未知目录必须在获得有效 GMM 平台归属后才能保存。
- 模糊搜索采用单游戏来源工作区，不清空其他游戏的资料。结果按“资料源 + GMM 平台 + 本地 GameData 存储目录”分组，写入各来源独立的 \`gamelist.xml\`。保存使用 ROM 完整路径键进行 Upsert：更新目标游戏、保留其他条目、拒绝重复 ROM 路径；不复制其他来源资料或媒体。
- Arcade ROM 仍以统一 \`arcade\` 平台参与来源查询；若未知目录中的 ROM 位于 \`cps1\`、\`mame\`、\`fbneo\` 等识别子目录，则按该 ROM 的实际存储目录写入对应 \`GameData/<folder>/\`。媒体、预览、删除、融合和 Miximage 使用同一套每游戏目录解析，并相对该存储目录保留剩余 ROM 子目录。
- 已识别平台目录或用户手动选择平台的目录继续使用现有不中断正常刮削流程。该机制不是旧的两阶段刮削，不建立后台待处理队列。
- 未识别混合 ROM 根目录使用原始 ROM 根目录名小写后的 `GameData/<lowercase-rom-root>/` 工作区；ScreenScraper 使用该目录作为主工作区，其他来源位于 `Extras/<Provider>/`。单个游戏的 PlatformId 仅用于来源查询和游戏归属，不能改变该存储目录。
- 媒体发现不能仅因单个游戏缺少 PlatformId 就停止扫描。只要能解析共享 storage folder，就必须继续扫描来源媒体目录，并按 ROM 相对目录过滤；只有平台 ID 与 storage folder 均不可解析时，才退回只发现 XML 已记录的媒体路径。
- 翻译页的平台状态独立保存，不得修改刮削页目录平台或游戏 PlatformId。

### English

- A directory platform may come only from an explicit platform selection, a recognized directory name, or a persisted manual selection for the restored directory. Per-ROM extension, ZIP-content, or filename guesses must never promote an unknown/mixed directory to one platform.
- Scanning an unresolved directory is non-blocking: no platform-confirmation modal is shown. The status and log explain that the directory is in fuzzy-search-only mode. Every game in that directory must use an independent fuzzy search; normal automatic scraping is disabled until a platform is explicitly selected.
- When multiple games are selected, fuzzy search is opened sequentially for each game. Completion, skip, no result, or failure advances to the next game. Cancelling one game's dialog does not cancel the remaining queue; the global cancel action does.
- Each game independently selects its provider, GMM platform, search term, and candidate. The current provider is the default; if it does not support fuzzy search, the first available fuzzy-search provider is selected. A recognized ROM-directory platform is preselected; an unrecognized directory starts with no platform selection. The canonical GMM platform selection is preserved when switching providers.
- Every provider's fuzzy search requires a selected GMM platform before Search is enabled. Providers that support platform filtering use it to filter candidates; Steam, GOG, and SteamGridDB still search without a platform filter and use the selected platform only to classify the game. The UI no longer displays platform-required or provider-filter-capability hints. Platform selection must never change the GameData storage namespace, which remains anchored to the ROM directory. SteamGridDB candidate previews use the SteamGrid (Grid) artwork.
- The UI stores only canonical GMM platform IDs. Provider-specific IDs are resolved inside each provider client; IDs must never be reused across providers. When a provider supports platform filtering, the selected GMM platform is mapped to that provider's ID. An empty platform search omits the platform parameter.
- After a candidate is confirmed, details are fetched by the provider's stable game ID rather than repeating keyword search. Unknown-directory results require a valid GMM platform assignment before they can be saved.
- Fuzzy search uses a single-game provider workspace and never clears other games' metadata. Results are grouped by provider, canonical GMM platform, and local GameData storage folder, then written to provider-isolated \`gamelist.xml\` files. Saving uses full ROM paths as Upsert keys: update the target game, preserve unrelated entries, and reject duplicate ROM paths. No metadata or media is copied between providers.
- Arcade ROMs continue to query providers as the unified \`arcade\` platform. If ROMs in an unknown directory reside in recognized subfolders such as \`cps1\`, \`mame\`, or \`fbneo\`, each game is stored under the matching \`GameData/<folder>/\` namespace. Media discovery, download, preview, deletion, fusion, and Miximage generation share the same per-game folder resolver and preserve only the remaining ROM subdirectory below that namespace.
- Recognized-platform directories and directories with an explicit manual platform selection retain the existing uninterrupted normal-scraping flow. This is not the deprecated two-stage scraping proposal and does not create a background pending-review queue.
- An unknown/mixed ROM root uses the lowercase original ROM-root folder as its shared workspace: `GameData/<lowercase-rom-root>/`. ScreenScraper uses that folder as the main workspace; other providers use `Extras/<Provider>/` below it. A per-game PlatformId is used for provider lookup and game classification; it never changes the storage folder.
- Media discovery must not stop merely because an individual game's PlatformId is empty. If the shared storage folder is resolvable, scan the provider media directories and filter candidates by the ROM-relative directory. Fall back to gamelist-recorded paths only when neither the platform ID nor storage folder can be resolved.
- Translation-page platform state is independent and must not mutate the scraping-page directory platform or individual game PlatformIds.


## 2026-12-28 — PR #275 mixed-workspace media-discovery regression

The user confirmed that the previously reported issue—scraped media not appearing in the Scrape page—was resolved by the media-discovery fix in PR #275. The fix allows discovery from a resolvable shared storage folder even when an individual game has no PlatformId, while retaining ROM-relative directory filtering. Regression test: `MediaDiscovery_FindsExistingMediaInUnknownMixedWorkspaceWithoutGamePlatformId`.

PR #275 was squash-merged into `main` as `a6d1a3892f240fb6b2d44f7a6d86f6c02d2db281`. Windows Build #2184 succeeded with 907 passed, 0 failed, 0 skipped; line coverage 47.93%, branch coverage 45.76%; localization, Windows Release/x64 build, launcher, ZIP packaging, and checksum validation all passed.
