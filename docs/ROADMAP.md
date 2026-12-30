# Game Metadata Manager — Development Roadmap

**Project:** Game Metadata Manager (GMM)  
**Status:** Planning document; listed features are not implemented unless explicitly stated.

This is the single roadmap for GMM. It separates the next planned release from the longer-term major-version goals. The existing v1.x behavior remains ES-DE-oriented.

Project status: [PROJECT_STATUS.md](PROJECT_STATUS.md) · Automated test guide: [TESTING.md](TESTING.md) · Miximage implementation: [MIXIMAGE_GENERATOR.md](MIXIMAGE_GENERATOR.md).

---

# 简体中文

## 版本路线图

| 版本 | 核心目标 | 状态 |
|---|---|---|
| v1.4.0 | 上一稳定版本 | 已正式发布 |
| **v1.5.0** | **ScreenScraper 主资料体系与跨来源选择性融合** | **已于 2026-12-30 正式发布** |
| **2.0** | **多游戏前端 / 系统支持** | 长期规划 |

## v1.4.0 — 混合图像（Miximages）

GMM v1.4.0 的核心目标是实现**混合图像（Miximages）功能**，现已完成并正式发布。

核心合成服务、设置界面、勾选游戏的离线批量生成及可选的刮削后自动生成均已实现并合并。自动生成功能默认关闭，生成失败不会影响已完成的资料刮削。3D Box 与 Physical Media 已纳入素材体系；对应来源素材目录使用 ES-DE 一致的 `wheels`、`3dboxes` 和 `physicalmedia`。来源地区版本优先级新增“欧洲”，默认位于“美国”之后、“其他”之前，并兼容旧配置。用户已完成真实 ES-DE 实机验证并反馈没有问题。v1.4.0 已正式发布，Windows x64 发行包、SHA-256 校验文件及 Sigstore keyless 签名证明均已上传。详细设计见 [GMM Miximage Generator](MIXIMAGE_GENERATOR.md)。

## v1.5.0 — ScreenScraper 主资料体系与跨来源选择性融合

### 目标

以 ScreenScraper 作为各游戏平台的主资料来源。其他已启用资料来源保持独立，用户可以明确选择将有价值的媒体、基本资料或简介融合到主资料集。

### 已完成范围

- ScreenScraper 的 `gamelist.xml` 和标准媒体目录位于 `GameData/<platform>/` 根目录；ScreenScraper 专属扩展媒体位于 `Extras/ScreenScraper/<category>/`。
- 其他来源的媒体和 `gamelist.xml` 位于 `GameData/<platform>/Extras/<Provider>/`，目录名称与主媒体语义映射分离。
- 来源媒体类别到 ScreenScraper 主媒体类别的映射集中定义；下载、媒体发现、预览、融合和 Miximage 使用一致的路径规则。
- 其他来源媒体支持“更新到主媒体”；基本资料支持“更新到主资料”；简介支持“更新到主列表”。操作按 ROM 完整路径匹配，保留来源文件并保护主列表。
- ROM 列表在主列表没有对应游戏资料时提示主资料缺失。
- Miximage 只使用 ScreenScraper 主目录素材并输出到 `GameData/<platform>/miximages/`。
- 未知平台目录在未手动选择平台时不执行正常自动刮削；多选游戏后逐个进入模糊搜索。选择的平台只用于查询和游戏归属，不改变未知 ROM 根目录的小写 GameData 存储目录。
- 模糊搜索默认使用当前识别的平台；未知目录不预选平台。选择平台后才允许搜索，切换资料来源不改变已选 GMM 平台。SteamGridDB 候选预览使用 Grid 图片。
- 正常刮削和模糊搜索统一移除 ROM 文件名/搜索标题中的圆括号、方括号及括号内全部内容。
- 街机 SteamGridDB 查询使用内置 MAME 索引将 ROM-set 短名称转换为规范标题；clone 优先使用 parent 标题。
- 模糊搜索日志不再显示“成功/未找到/失败”冗余汇总；正常批量刮削统计保持不变。

### 当前资料来源顺序

ScreenScraper、LaunchBox、ArcadeDB、SteamGridDB、TheGamesDB、Steam、GOG、IGDB（未验证/禁用）、MobyGames（未验证/禁用）、HFSDB（不可用）。

GitHub Raw 和 GameTDB 已从当前版本移除。**TheGamesDB 是与 GameTDB 不同的资料来源，仍然保留**，继续使用用户自己的 API Key。TheGamesDB 月度额度较紧；维护者检查的账号页面显示每月 1,000 次请求，实际额度以用户自己的账号为准。

### 兼容性与升级边界

- **不考虑 GMM v1.4.0 及更早版本的媒体目录兼容或自动迁移。**
- 升级前应备份旧版本的 `conf`、`GameData` 和个人自定义文件；旧版 GameData 应独立保留。
- 来源数据仍然独立保存；只有用户主动执行融合操作才改变主资料。
- 媒体映射以 ScreenScraper API 媒体目录和实际返回资产为依据，API 列出的类型不代表每个游戏均有对应素材。

### 完成与验证

PR #265–#280 已合并到 `main`，v1.5.0 已正式发布。正式发行 Windows Build #2248：889 项测试通过，0 失败、0 跳过；行覆盖率 47%，分支覆盖率 45.22%；本地化验证通过（1,532 个共享键）；Windows Release/x64、Launcher、ZIP 和 checksum 校验成功（331 个文件、70 个 RomNameCN CSV），Sigstore 签名和 GitHub Release 发布成功。街机 SteamGridDB 自动化回归使用模拟 API；真实账号查询行为仍需结合服务端目录和账号环境单独验证。

详细规则见 [v1.5.0 主资料与媒体目录设计](V1.5.0_MAIN_METADATA_DESIGN.md) 和 [项目状态](PROJECT_STATUS.md)。

## GMM 2.0 — 多游戏前端与系统支持

### 目标

将**多游戏前端与游戏系统支持**列为 GMM 2.0 的正式开发目标，使 GMM 不再局限于 ES-DE 的游戏列表和媒体组织方式。

GMM 2.0 应在保留现有资料刮削、统一匹配、来源隔离、列表编辑和媒体管理能力的基础上，增加面向不同前端/系统的适配能力。目标是复用同一套游戏资料和刮削流程，根据用户选择的目标前端生成符合其规范的游戏列表和媒体布局。

当前 v1.x 仍以 ES-DE 为目标；本路线图不代表多前端支持已经实现，也不启动该功能的提前开发。

### 兼容目标与优先级

**第一批目标**

1. **ES-DE**：继续作为默认目标，保持现有行为和数据兼容。
2. **RetroBat**：优先验证 XML 媒体路径、媒体类型后缀和 ROM 目录内媒体布局。
3. **Batocera**
4. **RetroPie**
5. **Recalbox**

RetroBat、Batocera、RetroPie 和 Recalbox 虽然共享 EmulationStation 相关历史和格式，但其版本、扩展字段、媒体目录约定及路径解析行为可能不同，必须逐一核实，不能仅凭“支持 gamelist.xml”就宣称完全兼容。

**后续评估**

根据用户需求、规范开放程度和实现成本，再评估 LaunchBox、Pegasus、Daijisho，以及其他桌面、Android、Linux 和掌机前端。是否支持某个前端，应以其实际数据格式和可验证的导入/显示行为为依据。

### 总体设计原则

- **保留统一内部资料模型**：刮削结果、游戏基本资料、来源独立性和媒体元数据不因目标前端而重复实现。
- **前端适配层**：将内部模型转换为目标前端要求的 XML/其他列表格式、字段和路径。
- **存储策略与前端格式分离**：媒体存储布局由可配置策略管理；前端适配器负责输出该前端需要的引用方式。
- **ES-DE 向后兼容**：现有用户不应因升级而被强制迁移媒体目录或重写 gamelist。
- **来源隔离继续有效**：不同资料来源的 metadata、media、translation 和 gamelist 仍然独立；前端支持不能成为跨来源复制资料的理由。
- **按规范和实测支持**：每个前端的字段、媒体类别、相对路径基准和扩展行为均须有文档或实测依据；未知行为不得猜测。

### 需要支持的差异

#### 游戏列表格式

建立前端能力定义和序列化适配，处理：

- 必需与可选的基本资料字段，例如 path、name、desc、developer、publisher、releasedate、genre、players、rating。
- 各前端独有的扩展字段、字段类型、日期格式、评分范围和枚举值。
- 媒体路径标签，例如 image、thumbnail、video、marquee、fanart、manual 等，以及目标前端实际支持的名称。
- XML 编码、相对路径基准、路径分隔符和大小写规则。
- 导入后编辑再保存时，尽可能保留未知但未被修改的扩展字段，避免破坏目标前端自己的数据。

字段名称相同不代表语义、取值格式或解析行为完全相同；必须逐前端验证。

#### 媒体存储策略

至少支持两类可配置策略：

**ES-DE 式目录匹配**

- 媒体按系统和媒体类别分目录。
- 使用 ROM 相对路径及 basename 对应媒体。
- 不要求在 gamelist 中写入媒体路径标签。
- 保持当前 ES-DE 工作流的目录和命名兼容。

**自定义 / 显式路径引用**

- 可配置媒体根目录及各媒体类别子目录。
- 可按媒体类别配置文件名后缀；允许空后缀。
- 可选择保留 ROM 子目录结构。
- XML 中写入媒体实际文件路径，路径基准按目标前端定义。
- 支持媒体类别目录合并或分离，但不预设所有前端都采用相同目录名。

媒体命名、类别和存储位置必须由配置与目标前端能力共同决定，不为每个前端复制一套刮削引擎。

#### 路径、安全与冲突

- ROM 根目录、ROM 相对路径、媒体根目录和 gamelist 所在目录之间的相对路径计算必须明确且可测试。
- 对根路径、父目录跳转、非法字符和路径分隔符进行安全处理。
- 同名 ROM 位于不同子目录时，媒体必须能保持唯一对应，不能互相覆盖或串用。
- 对目标媒体文件已存在、媒体缺失、扩展名变化和文件重命名制定一致规则。
- 不为不存在的媒体生成 XML 引用；删除或迁移媒体时同步处理对应引用。
- 任何迁移操作都必须有预览、冲突检测和可恢复机制。

### 用户体验与配置

- 提供目标前端/系统选择，并显示该目标支持的列表字段和媒体类别。
- ES-DE 继续使用简洁的默认设置，不要求普通用户配置每个目录和后缀。
- 自定义模式提供基础设置和高级设置；高级配置允许调整媒体根目录、类别目录、后缀、子目录保留规则和 XML 路径策略。
- 设置应可保存、校验，并能解释无效路径或不兼容配置。
- 切换目标前端时，不应自动移动或覆盖用户现有文件。
- 未来可增加配置导入/导出、布局迁移辅助和迁移前后差异预览；这些操作应是显式、可撤销的用户操作。

### 自动化测试与兼容性验证

每个正式支持的前端至少需要：

- 带有代表性字段和扩展标签的 XML fixture。
- 导入、解析、编辑、保存和再次读取的往返测试。
- 相对路径和绝对路径测试，包括不同 ROM 根目录及媒体根目录。
- 媒体类别、文件后缀、扩展名和缺失媒体测试。
- 同名 ROM、子目录、路径遍历和冲突处理测试。
- 未知 XML 字段保留测试。
- 对目标前端实际版本的导入/启动验证；仅通过 XML 单元测试不足以宣称完整兼容。

测试不得依赖用户真实 ROM 收藏或在线资料来源 API。能使用本地 fixture 验证的逻辑应通过自动化测试覆盖。

### 分阶段实施建议

1. **阶段一：适配架构与首批目标** — 定义内部模型、前端能力描述、序列化接口和媒体存储策略；保持 ES-DE 行为不变，优先实现并验证 RetroBat 的基本列表和媒体路径输出。
2. **阶段二：EmulationStation 系列扩展** — 根据各自规范和实测结果逐一支持 Batocera、RetroPie、Recalbox；补齐扩展字段、路径差异和媒体类别。
3. **阶段三：迁移与高级管理** — 增加配置导入/导出、现有媒体识别、布局迁移预览、冲突恢复和更完整的未知字段保留。
4. **阶段四：其他前端评估** — 依据实际需求和技术可行性评估 LaunchBox、Pegasus、Daijisho 等，不承诺在同一版本中全部实现。

阶段顺序可根据调研结果调整，但不得以牺牲现有 ES-DE 用户的数据兼容性为代价。

### 当前实现边界

以下内容属于 GMM 2.0 规划，当前 v1.x 不应被描述为已支持：

- 多前端配置及前端适配器。
- RetroBat/Batocera/RetroPie/Recalbox 专用 gamelist 输出保证。
- 可配置媒体根目录、类别目录和文件名后缀。
- 通用 XML 媒体路径生成。
- 完整未知 XML 扩展字段保留。
- 前端间媒体布局迁移及配置导入/导出。

现有设计分析见[前端 Gamelist 与媒体兼容方案](FRONTEND_GAMELIST_AND_MEDIA_COMPATIBILITY.md)。该文档是设计参考，不表示功能已经实现。

---

# English

## Release Roadmap

| Version | Primary goal | Status |
|---|---|---|
| v1.4.0 | Previous stable release | Released |
| **v1.5.0** | **ScreenScraper main metadata and selective cross-provider integration** | **Officially released on 2026-12-30** |
| **2.0** | **Multi-frontend and system support** | Long-term plan |

## v1.4.0 — Miximages

The primary goal of **GMM v1.4.0** was to implement **Miximages**, and the feature has been completed and officially released.

The local compositor, settings UI, generation for checked games, and opt-in post-scrape generation are implemented and merged. Automatic generation is disabled by default and its failures are isolated from completed scraping. 3D Box and Physical Media assets are supported; their provider folders use the ES-DE-compatible names `wheels`, `3dboxes`, and `physicalmedia`. The region/version priority list adds Europe after USA and before Other, while preserving compatibility with older settings. The user completed real ES-DE verification and reported no issues. v1.4.0 has been published with the Windows x64 package, SHA-256 checksum, and Sigstore keyless signing bundle. See [GMM Miximage Generator](MIXIMAGE_GENERATOR.md) for details.

## v1.5.0 — ScreenScraper Main Metadata and Selective Cross-Provider Integration

### Goal

Use ScreenScraper as the main metadata source for each platform. Other enabled providers remain independent; users can explicitly integrate selected media, basic metadata, or descriptions into the main dataset.

### Completed scope

- The ScreenScraper `gamelist.xml` and standard media folders live directly under `GameData/<platform>/`; ScreenScraper-specific extra media lives under `Extras/ScreenScraper/<category>/`.
- Other providers' media and `gamelist.xml` files live under `GameData/<platform>/Extras/<Provider>/`. Provider folder names are separate from semantic main-media mappings.
- Provider media-to-main-media mappings are centralized. Downloads, discovery, previews, integration, and Miximage generation use consistent path rules.
- Other-provider media supports Update to Main Media; basic metadata supports Update to Main Metadata; descriptions support Update to Main List. Operations match the complete ROM path, preserve provider files, and protect the main gamelist.
- The ROM list indicates missing main metadata when no corresponding entry exists in the main gamelist.
- Miximages use only ScreenScraper main-workspace media and are saved under `GameData/<platform>/miximages/`.
- Unknown-platform roots without a manually selected platform do not run normal automatic scraping; selected games are routed to per-game fuzzy search. The selected platform affects lookup and game classification, never the lowercase ROM-root GameData storage folder.
- Fuzzy Search defaults to the recognized ROM-directory platform and leaves it blank for unknown roots. Search is enabled only after a platform is selected; switching providers does not change the selected GMM platform. SteamGridDB candidate previews use Grid artwork.
- Normal scraping and Fuzzy Search both remove all parenthesized and square-bracketed content from ROM filenames and search titles.
- Arcade SteamGridDB lookups use the bundled MAME index to resolve ROM-set short names to canonical titles, preferring parent titles for clone sets.
- The redundant success/not-found/failure summary is removed from fuzzy-search logs; normal batch-scrape statistics remain unchanged.

### Current provider order

ScreenScraper, LaunchBox, ArcadeDB, SteamGridDB, TheGamesDB, Steam, GOG, IGDB (unverified/disabled), MobyGames (unverified/disabled), and HFSDB (unavailable).

GitHub Raw and GameTDB have been removed. **TheGamesDB is a different provider from GameTDB and remains supported**, requiring the user's own API key. Its monthly quota is restrictive; the account checked by the maintainer showed 1,000 requests per month, while actual limits depend on the user's account.

### Compatibility and upgrade boundaries

- **No automatic compatibility or migration is provided for the v1.4.0-and-earlier media directory layout.**
- Back up the old `conf`, `GameData`, and personal custom files before upgrading; keep the old GameData separately.
- Provider data remains isolated. Only explicit user-triggered integration changes the main dataset.
- Media mappings are based on the ScreenScraper API catalogue and assets actually returned; a listed API type does not mean every game has that asset.

### Completion and validation

PRs #265–#280 are merged into `main`, and v1.5.0 has been officially released. Official Windows Build #2248 passed: 889 tests passed, 0 failed, 0 skipped; line coverage 47%, branch coverage 45.22%; localization validation passed with 1,532 shared keys; Windows Release/x64, launcher, ZIP packaging, and checksum validation succeeded (331 files, including 70 RomNameCN CSV files). Sigstore signing and GitHub Release publishing also succeeded. Arcade SteamGridDB automated regression tests use mocked API responses; live-account behavior still depends on the provider catalogue and account environment.

See [v1.5.0 Main Metadata and Media Layout Design](V1.5.0_MAIN_METADATA_DESIGN.md) and [Project Status](PROJECT_STATUS.md).

## GMM 2.0 — Multi-Frontend and System Support

### Goal

Make **multi-frontend and multi-system support** an official GMM 2.0 development goal, expanding beyond the current ES-DE-specific game-list and media organization.

GMM 2.0 should retain the existing scraping, unified matching, provider isolation, list editing, and media-management capabilities while adding adapters for different frontend formats and storage conventions. The same internal game data and scraping workflows should be reusable across supported targets.

The current v1.x releases remain ES-DE-oriented. This roadmap records a future goal; it does not claim that multi-frontend support is implemented or authorize starting this work ahead of the planned GMM 2.0 development.

### Target frontends and priority

**Initial targets**

1. **ES-DE** — remain the default target and preserve existing behavior and data compatibility.
2. **RetroBat** — first priority for validating XML media references, media-type filename suffixes, and media stored alongside ROM directories.
3. **Batocera**
4. **RetroPie**
5. **Recalbox**

These projects share EmulationStation-related history and conventions, but their versions, extension fields, media layouts, and path-resolution behavior may differ. Each target must be verified individually; support for `gamelist.xml` alone does not prove full compatibility.

**Further evaluation**

Evaluate LaunchBox, Pegasus, Daijisho, and other desktop, Android, Linux, and handheld frontends based on user demand, available specifications, and implementation cost. A frontend should only be declared supported after its data format and actual import/display behavior have been verified.

### Architectural principles

- **One internal metadata model:** Do not duplicate scraping, game metadata, provider isolation, or media metadata for every frontend.
- **Frontend adapter layer:** Convert the internal model into each target's list format, fields, and path conventions.
- **Separate storage strategy from frontend serialization:** Configurable policies manage media layout; frontend adapters emit the references required by each target.
- **Preserve ES-DE compatibility:** Existing users must not be forced to move media or rewrite their game lists after upgrading.
- **Retain provider isolation:** Metadata, media, translations, and game lists remain independent per provider. Frontend support must not introduce cross-provider copying.
- **Verify before claiming support:** Fields, media categories, relative-path bases, and extension behavior require documentation or hands-on verification. Unknown behavior must not be guessed.

### Differences to support

#### Game-list formats

Define frontend capabilities and serialization adapters for:

- Required and optional metadata fields such as path, name, desc, developer, publisher, releasedate, genre, players, and rating.
- Frontend-specific extension fields, types, date formats, rating scales, and enumerations.
- Media path tags such as image, thumbnail, video, marquee, fanart, and manual, using only names actually supported by the target.
- XML encoding, relative-path base, path separators, and case sensitivity.
- Preserving unknown extension fields during import/edit/save whenever they have not been intentionally changed.

Identical field names do not guarantee identical semantics, value formats, or parser behavior. Verify each frontend separately.

#### Media storage strategies

Support at least two configurable strategies:

**ES-DE-style directory lookup**

- Store media in directories organized by system and media category.
- Match media using the ROM-relative path and basename.
- Do not require media path tags in game-list files.
- Preserve compatibility with the current ES-DE workflow.

**Custom / explicit path references**

- Configure a media root and per-category subdirectories.
- Configure filename suffixes per media category, including an empty suffix.
- Optionally preserve ROM subdirectory structure.
- Write actual media file paths into XML using the path base defined by the target frontend.
- Allow categories to share or use separate directories without assuming a universal directory naming convention.

Naming, category, and storage location must be determined by configuration and frontend capabilities. Do not create a separate scraping engine for every frontend.

#### Paths, safety, and collisions

- Define and test relative-path calculations between ROM roots, ROM-relative paths, media roots, and game-list locations.
- Handle rooted paths, parent-directory traversal, invalid characters, and path separators safely.
- Keep same-named ROMs in different subdirectories distinct; their media must not overwrite or reference one another.
- Define consistent behavior for existing media, missing files, extension changes, and renamed files.
- Never emit references to nonexistent media; keep references consistent when media is removed or migrated.
- Migration operations require previews, collision detection, and recovery.

### User experience and configuration

- Allow users to select a target frontend/system and show the fields and media categories supported by that target.
- Keep ES-DE's default configuration simple; ordinary users should not need to configure every directory and suffix.
- Provide basic and advanced custom settings. Advanced options may include media root, category directories, suffixes, subdirectory preservation, and XML path policy.
- Persist and validate settings and explain invalid paths or incompatible combinations.
- Switching frontend targets must not silently move or overwrite existing files.
- Configuration import/export, layout migration assistance, and before/after previews may be added later as explicit, reversible user operations.

### Automated testing and compatibility verification

Each officially supported frontend requires at least:

- Representative XML fixtures with common fields and extension tags.
- Import/parse/edit/save/reload round-trip tests.
- Relative and absolute path tests across different ROM and media roots.
- Media category, suffix, extension, and missing-file tests.
- Same-name ROM, subdirectory, path-traversal, and collision tests.
- Unknown XML field preservation tests.
- Import/startup validation against an actual supported frontend version. XML unit tests alone are insufficient to claim full compatibility.

Tests must not depend on users' real ROM collections or live metadata APIs. Logic that can be verified with local fixtures should be covered by automated tests.

### Suggested implementation phases

1. **Phase 1 — Adapter architecture and first targets:** Define the internal model, frontend capability descriptions, serialization interfaces, and media storage strategies. Preserve ES-DE behavior and prioritize basic RetroBat game-list and media-path output.
2. **Phase 2 — EmulationStation-family expansion:** Add Batocera, RetroPie, and Recalbox individually based on their specifications and hands-on verification; cover extension fields, path differences, and media categories.
3. **Phase 3 — Migration and advanced management:** Add configuration import/export, existing-media discovery, migration previews, collision recovery, and more complete unknown-field preservation.
4. **Phase 4 — Other frontend evaluation:** Evaluate LaunchBox, Pegasus, Daijisho, and others based on demand and feasibility; do not promise that every target will ship in the same release.

The phase order may change as research progresses, but not at the expense of existing ES-DE users' data compatibility.

### Current implementation boundary

The following are GMM 2.0 plans and must not be described as implemented in current v1.x releases:

- Multi-frontend configuration and frontend adapters.
- Guaranteed target-specific game-list output for RetroBat, Batocera, RetroPie, or Recalbox.
- Configurable media roots, category directories, and filename suffixes.
- Generic XML media-path generation.
- Complete preservation of unknown XML extension fields.
- Cross-frontend media-layout migration and configuration import/export.

See [Frontend Gamelist and Media Compatibility](FRONTEND_GAMELIST_AND_MEDIA_COMPATIBILITY.md) for the existing design analysis. That document is a design reference, not evidence of implementation.
