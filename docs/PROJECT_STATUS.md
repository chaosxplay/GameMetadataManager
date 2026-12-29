# GMM Project Status

**Project:** Game Metadata Manager (GMM)  
**Repository:** https://github.com/chaosxplay/GameMetadataManager  
**Snapshot date:** 2026-12-29  
**Stable release:** [v1.4.0](https://github.com/chaosxplay/GameMetadataManager/releases/tag/v1.4.0)

## 简体中文

### 1. 当前状态

| 项目 | 当前状态 |
|---|---|
| 最新稳定版本 | v1.4.0，已正式发布 |
| 当前开发版本 | v1.5.0 核心范围已实现并通过 Windows CI，进入最终回归与发行准备 |
| v1.4.0 核心目标 | Miximages |
| GMM 2.0 | 多游戏前端 / 系统支持，长期规划，暂不提前开发 |
| 当前默认前端 | ES-DE |
| 自动化测试 | 已集成到解决方案和 Windows CI |

本状态快照以 2026-12-29 的 GitHub 主分支、发行记录、已合并 PR、自动化测试结果及用户实机验证反馈为依据。后续状态变化应同步更新本文件和相关专题文档。

### 2. v1.4.0 稳定版本

v1.4.0 已正式发布。该版本引入 Miximage 生成功能，支持使用当前资料来源已有的本地媒体合成 ES-DE 展示图，同时保持不同资料来源的数据隔离。发行包为 Windows x64 self-contained ZIP，附带 SHA-256 校验文件和 Sigstore keyless 签名证明。

### 3. v1.4.0 — Miximages

**已实现并合并：**

- 本地 Miximage 合成服务和设置界面。
- 以游戏截图为必需素材；没有可读取截图时不生成。
- 支持 Wheels、3D Box、2D 封面回退和 Physical Media 等可选素材。
- ScreenScraper 与 LaunchBox 已增加 3D Box / Physical Media 素材支持（具体可用类别以来源实际提供为准）。
- 素材目录名与 ES-DE 保持一致：`wheels`、`3dboxes`、`physicalmedia`。
- 仅对勾选游戏进行离线批量生成，并提供进度、取消和结果统计。
- 用户可选在正常刮削后自动生成；该选项默认关闭。
- 自动生成失败不得中断、回滚或覆盖已成功完成的资料刮削结果。
- 输出默认 PNG 1280×960；支持 640×480、1280×960、1920×1440。
- 默认不覆盖已存在的 Miximage；使用安全的临时文件和原子替换策略。
- 各资料来源的素材和输出保持隔离，不跨来源借用素材。

**完成情况：**

- 用户已在真实 ES-DE 环境完成实机验证，反馈显示效果及兼容性没有问题。
- 自动化测试已纳入 Windows CI；v1.4.0 发布工作流及后续 main 分支 Windows Build（最新 Build #1811）均已成功。
- Miximage 输出仅保存在各来源独立的 `GameData/<platform>/<provider>/miximages/`，不提供向 ES-DE `downloaded_media` 自动导出的功能。

**发布完成：**

- v1.4.0 版本号、双语发行说明及 GitHub Tag / Release 已发布。
- Windows CI 发布工作流成功，自动化测试、Windows x64 发布构建、ZIP 内容与 SHA-256 校验均通过。
- Sigstore 签名与验证步骤成功，GitHub Release 已上传 ZIP、SHA-256 校验文件和 Sigstore 签名证明。
- 当前稳定版本及下载链接以 README 中的 v1.4.0 为准。

详细规则见 [MIXIMAGE_GENERATOR.md](MIXIMAGE_GENERATOR.md)。

### 4. v1.5.0 — ScreenScraper 主资料体系与跨来源选择性融合

**当前状态：v1.5.0 已确认范围的功能均已实现，自动化测试、Windows 构建和打包验证通过；尚未发布 v1.5.0。**

- ScreenScraper 成为每个平台的主资料源；其他来源仍独立保存，只允许用户显式选择媒体和资料融合。
- 核查 ScreenScraper 全部媒体类型及其他来源特色媒体，制定统一类型映射和主媒体目录。
- ScreenScraper 的 `gamelist.xml` 和媒体目录恢复到 `GameData/<platform>/` 根目录；其他来源目录布局不变。
- 媒体展示区将 ScreenScraper 标记为“主媒体（ScreenScraper）”；其他来源媒体卡片增加“更新到主媒体”。
- 资料编辑页提供“更新到主列表”，将当前简介写入主 XML 对应游戏的 `<desc>`；基本资料卡片提供“更新到主资料”，按完整 ROM 路径更新允许融合的非空字段。
- ROM 列表仅在 ScreenScraper 未匹配且主列表无对应游戏资料时显示黄色缺失提示。

来源媒体目录与主媒体映射已实现，详见 [v1.5.0 主资料与媒体目录设计](V1.5.0_MAIN_METADATA_DESIGN.md)：
- ScreenScraper 保留 14 个媒体类别，Overlay 和 Flyer 已从 GMM 内部类别及 ScreenScraper 媒体定义中移除；ScreenScraper 媒体严格写入平台根目录的主目录，不建立来源子目录。
- 其他来源在各自工作区使用独立目录名称；`SourceProviderCatalog` 为每个来源类别显式维护 `DirectoryName`、`MainMediaKey` 和必要的分类条件，目录名称不再用于猜测主类别。
- `AppPaths`、媒体下载、媒体发现、预览和 Miximage 已统一使用来源目录映射。旧目录和旧类别别名不再兼容。
- 不考虑 GMM v1.4.0 及以前版本的目录兼容或数据迁移。
- 其他来源媒体卡片已加入“更新到主媒体”右键操作；`MainMediaUpdateService` 根据主类别映射异步复制文件，校验复制结果，同名替换、不同名补充，并保留来源原文件。无对应类别或需进一步分类的媒体不提供融合操作。
- 资料编辑页已增加“更新到主列表”按钮：只更新主 `gamelist.xml` 中完整 ROM 路径精确匹配项的 `<desc>`，保留其他字段，更新前备份 XML；不使用同名文件模糊回退。
- PR #265～#269 均已合并到 `main`。PR #269 修复街机目录自动选择 `arcade` 后未刷新来源列表的问题，并将来源/平台兼容性判断集中到 `SourceProviderPlatformSupport`；回归测试覆盖 ArcadeDB 街机可用性。
- GameTDB 已从当前资料源列表、查询实现、设置页和 About 致谢中移除；不会自动删除用户已有的 `Extras/GameTDB/` 文件，但 GMM 不再加载或管理该来源数据。
- GitHub Raw 已从当前资料源目录、查询实现、平台支持规则、设置界面、About 致谢及自动化测试中移除；用户已有的 `Extras/GitHub Raw/` 文件不会自动删除，但 GMM 不再加载或管理该来源数据。
- 当前资料来源显示顺序：ScreenScraper、LaunchBox、ArcadeDB、SteamGridDB、TheGamesDB、Steam、GOG、IGDB（未验证）、MobyGames（未验证）、HFSDB（不可用）。
- Windows Build #2076（run `52076121758`，提交 `c1e3e797`）的自动化测试、覆盖率汇总、主程序编译、Windows x64 发布、Launcher、ZIP 打包、文件清单和 SHA-256 校验全部成功。

**v1.5.0 已确认范围的完成情况：**
- ROM 列表主资料缺失提示已实现：仅在主 `gamelist.xml` 不存在对应游戏时标黄；主列表损坏或无法读取时状态未知，不误标黄。按完整 ROM 路径区分不同子目录中的同名 ROM。
- ScreenScraper 14 类媒体映射已通过自动化测试；真实 API 验证确认 14 类均能在 API 媒体目录中定位，代表性 GBA 游戏实际提供的 13/13 类媒体均成功下载。`bezel-16-9` 在 API 中受支持，但该样本没有对应素材，属于游戏资源缺失而非下载失败。
- 手动模糊搜索候选确认后，9 个资料来源统一使用已选候选 ID 获取详情和媒体，避免重新按关键词搜索导致候选错位。
- ArcadeDB 已恢复在 `arcade` 平台的来源选择；非街机平台仍按既定平台规则过滤。

ROM 扫描平台扩展名已核查：内置平台定义及 195 个 ES-DE 系统条目中，`.png` 仅由 PICO-8 和 TIC-80 作为卡带格式使用；JPG/JPEG、GIF、BMP、WebP 等常见图片扩展名不属于 ROM。跨平台扫描已从全局扩展名集合排除 `.png`，仅在明确选择或识别到 PICO-8/TIC-80 平台目录时接纳，并保留 `images/` 等媒体目录排除规则；新增 ARRM 常见默认媒体目录 `downloaded_images`（不区分大小写）排除。ARRM 允许自定义媒体目录名称，因此不把任意子目录一律当作媒体目录。

### 5. 已确认的地区版本优先级规则

来源设置中的地区/版本优先级保持来源独立。新增“欧洲”选项，默认插入“美国”之后、“其他”之前。读取旧版设置时必须兼容，不得因新增地区选项而重置用户已有配置。

### 6. 当前刮削工作流原则

- 正常批量或单个刮削全程不中断，不暂停等待用户人工选择。
- 没有唯一可信自动匹配结果时跳过该游戏，不创建待处理任务，也不弹出人工候选窗口。
- 未刮削到或对结果不满意的游戏，由用户通过独立的“模糊搜索”功能手工处理。
- 旧的“两阶段刮削”方案已废弃，不得重新作为当前路线图或实现目标。
- 不同资料来源的 metadata、media、translation 和 gamelist 保持独立。

### 6.1 未知 / 混合平台目录的逐游戏模糊搜索

**已实现并合并：PR #274**（2026-12-27，squash merge：`5e498980455b25de4d2476477a69c8ee0afdaf16`）。

- 目录平台仅由显式手动选择、已识别目录名称或同一目录已保存的手动选择决定；不会使用单个 ROM 的扩展名或 ZIP 内容猜测整个目录的平台。
- 未识别且未手动选择平台时，扫描不弹出阻塞式确认窗口；该目录禁用正常自动刮削，多选游戏后逐个进入模糊搜索。
- 每个游戏独立选择资料源和 GMM 平台；模糊搜索默认使用当前已识别的 ROM 目录平台，未知目录不预选平台；切换来源时保留 canonical GMM 平台选择。所有来源选择平台后才能搜索；不支持平台筛选的来源仍可搜索，平台只用于游戏归属，不显示能力提示。SteamGridDB 候选预览使用 SteamGrid（Grid）图片。
- 各来源的平台 ID 在来源客户端内部映射，不跨来源复用。候选确认后按来源游戏 ID 获取详情。
- 单游戏模糊搜索使用独立来源工作区；结果按来源、GMM 平台和实际 GameData 存储目录分组，使用完整 ROM 路径 Upsert，保留其他游戏条目。
- Arcade ROM 仍以 `arcade` 查询；位于 `cps1`、`mame`、`fbneo` 等子目录时，按实际存储目录组织资料和媒体。媒体下载、发现、预览、删除、融合、游戏信息发现和 Miximage 共用每游戏路径解析。
- 已识别平台目录及用户手动选择平台的目录继续使用现有不中断正常刮削流程。该功能不采用已废弃的两阶段刮削方案。
- PR #274 最终验证：897 项自动化测试通过，0 失败、0 跳过；Windows 主程序、Launcher、ZIP 安装包、校验和及本地化验证成功。

### 6.2 混合目录工作区与媒体发现修复（PR #275）

**状态：用户已确认资料刮削页面媒体显示问题解决；PR #275 已合并到 main。**

- 未识别/混合 ROM 根目录继续使用一个共享 `GameData/<lowercase-rom-root>/<provider>/` 存储命名空间；单个游戏独立识别的平台只用于资料源查询和游戏归属，不得将共享工作区拆分到各个平台目录。模糊搜索中用户选择的平台同样不得改变 GameData 存储位置；所有来源的模糊搜索平台选择只用于支持的候选筛选及游戏归属。
- 资料来源切换、未识别平台选择和扫描刷新必须保留共享工作区；翻译页的平台选择独立于资料刮削页，不得修改刮削页的平台状态或游戏 PlatformId。
- `MediaDiscoveryService` 在游戏没有可解析 `PlatformId` 时，只要仍能解析共享 storage folder，就继续扫描来源媒体目录；通过 ROM 相对目录限定候选路径，避免不同子目录中的同名 ROM 串用媒体。只有平台 ID 和 storage folder 均不可用时，才退回仅发现 gamelist.xml 已记录的媒体路径。
- 新增回归测试 `MediaDiscovery_FindsExistingMediaInUnknownMixedWorkspaceWithoutGamePlatformId`，覆盖无 PlatformId 的游戏从共享工作区发现已有 ScreenScraper 媒体。
- PR #275：[`fix: mixed-platform scraping and fuzzy-search workflows`](https://github.com/chaosxplay/GameMetadataManager/pull/275)，分支 `fix/mixed-rom-platform-detection`，最新提交 `cbb24d1945a29d53c69ade82ba61cb08d2933b61`。CI Windows Build #2182（run `52121271532`）成功：907 项测试通过，0 失败、0 跳过；行覆盖率 47.93%，分支覆盖率 45.76%；本地化验证、Release/Windows x64、Launcher、ZIP 打包及 331 个文件/70 个 RomNameCN CSV 的校验全部通过。PR 构建中的签名和发布 job 按条件跳过，不代表创建了正式发行资产。

### 7. GMM 2.0 — 多前端支持

GMM 2.0 已确认为长期目标，但当前 v1.x 仍以 ES-DE 为目标，暂不提前启动多前端适配开发。

规划中的首批目标为 ES-DE（持续兼容）、RetroBat、Batocera、RetroPie、Recalbox。后续再评估 LaunchBox、Pegasus、Daijisho 等。每个前端必须依据正式规范和实机验证，不得仅因支持 `gamelist.xml` 就宣称兼容。

### 8. 自动化测试

自动化测试项目位于 `tests/GameMetadataManager.Tests`，使用 xUnit，目标框架为 .NET 8 Windows，并纳入 `GameMetadataManager.sln`。Windows CI 在构建前执行本地化验证、自动化测试和覆盖率收集。

测试运行方法、覆盖范围和手工验证边界见 [TESTING.md](TESTING.md)。

### 9. 历史聊天的使用原则

GMM 项目内的 GMM1～GMM23，以及“GMM开发”“制作GMM启动画面”“推进两阶段刮削”“两段刮削机制”“MAME文件作用解释”“了解hfsdb”“SteamGridDB API申请”等专题聊天用于追溯需求来源和设计过程。

历史内容必须按以下优先级解释：

1. 当前代码、自动化测试和实际运行结果。
2. 最新合并的 PR、正式发行说明和项目文档。
3. 用户最近明确确认的产品规则。
4. 较早的聊天讨论和未实施提案。

旧方案若已被明确废弃，只保留历史背景，不得作为当前实现依据。

## English

### Current snapshot

- Stable release: v1.4.0, published; v1.5.0 has not yet been released.
- v1.5.0 confirmed scope is implemented and has passed automated tests and Windows CI. This includes the ScreenScraper main workspace, explicit provider-to-main media mappings, safe media and metadata integration, missing-main-metadata warnings, and live ScreenScraper media validation. PR #265–#269 are merged. See [the v1.5.0 design](V1.5.0_MAIN_METADATA_DESIGN.md).
- v1.4.0 Miximages is complete and released.
- GMM 2.0 multi-frontend support is a long-term goal; v1.x remains ES-DE-oriented.
- Automated tests are part of the solution and Windows CI.

### Miximages

The compositor, settings UI, selected-game generation, opt-in post-scrape generation, Wheels, 3D Box, and Physical Media assets are implemented and merged. Asset folders use ES-DE-compatible names `wheels`, `3dboxes`, and `physicalmedia`. The user has completed real ES-DE verification and reported no issues. Miximages remain provider-isolated under `GameData/<platform>/<provider>/miximages/`; automatic export to ES-DE `downloaded_media` is not supported.

### Confirmed product rules

- Europe is inserted after USA and before Other in the region/version priority defaults. Existing user settings must remain compatible.
- Normal scraping is uninterrupted. Ambiguous or unmatched games are skipped and can be handled separately through fuzzy search.
- The former two-stage scraping proposal is deprecated.
- Metadata, media, translations, and game lists remain isolated by provider.
- Unknown/mixed-platform directories without a manual platform selection use sequential per-game fuzzy search; normal automatic scraping is disabled for those directories.
- Per-game provider and GMM platform selections remain isolated. Fuzzy search defaults to the recognized ROM-directory platform and leaves the platform blank for an unrecognized directory; changing providers preserves the canonical GMM platform. Every provider requires a platform selection before Search is enabled, while providers without platform filtering use it only for game classification. The selected fuzzy-search platform never changes the ROM directory's GameData storage namespace. SteamGridDB candidate previews use Grid artwork. Provider-specific platform IDs are resolved inside each provider client, and results are upserted into provider/platform/storage-folder-specific gamelists.
- Recognized directories and directories with an explicit manual platform selection retain the uninterrupted normal-scraping workflow.
- PR #274 was squash-merged as `5e498980455b25de4d2476477a69c8ee0afdaf16`. Its final CI completed with 897 passing tests and successful Windows build/package and localization validation.
- PR #275 was squash-merged into `main` as `a6d1a3892f240fb6b2d44f7a6d86f6c02d2db281`. Windows Build #2184 passed: 907 tests passed, 0 failed, 0 skipped; line coverage 47.93%, branch coverage 45.76%; localization, Release/Windows x64, Launcher, ZIP packaging, and checksum validation succeeded. Signing and publish jobs were skipped by their release-only conditions.
- Unknown/mixed ROM roots retain one shared provider workspace based on the lowercase ROM-root folder. Per-game platform identity is used for provider lookup/classification, not to split the shared storage namespace. Media discovery continues when a game's PlatformId is empty if its shared storage folder can be resolved, and filters by the ROM-relative directory to avoid same-name collisions.
- Miximage failures must not interrupt or roll back successful scraping.
- Current provider display order: ScreenScraper, LaunchBox, ArcadeDB, SteamGridDB, TheGamesDB, Steam, GOG, IGDB (unverified), MobyGames (unverified), HFSDB (unavailable). GitHub Raw has been removed from the current provider catalogue, lookup implementation, settings, About acknowledgements, and automated tests; existing `Extras/GitHub Raw/` files are not deleted automatically and are no longer loaded or managed by GMM.

See [ROADMAP.md](ROADMAP.md), [DEVELOPMENT.md](DEVELOPMENT.md), [MIXIMAGE_GENERATOR.md](MIXIMAGE_GENERATOR.md), and [TESTING.md](TESTING.md) for detailed requirements and implementation notes.
