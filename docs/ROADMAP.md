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
| v1.4.0 | 当前稳定版本 | 已正式发布 |
| **v1.5.0** | **ScreenScraper 主资料体系与跨来源选择性融合** | 已确认范围已实现并通过 CI；待最终回归与发行准备 |
| **2.0** | **多游戏前端 / 系统支持** | 长期规划 |

## v1.4.0 — 混合图像（Miximages）

GMM v1.4.0 的核心目标是实现**混合图像（Miximages）功能**，现已完成并正式发布。

核心合成服务、设置界面、勾选游戏的离线批量生成及可选的刮削后自动生成均已实现并合并。自动生成功能默认关闭，生成失败不会影响已完成的资料刮削。3D Box 与 Physical Media 已纳入素材体系；对应来源素材目录使用 ES-DE 一致的 `wheels`、`3dboxes` 和 `physicalmedia`。来源地区版本优先级新增“欧洲”，默认位于“美国”之后、“其他”之前，并兼容旧配置。用户已完成真实 ES-DE 实机验证并反馈没有问题。v1.4.0 已正式发布，Windows x64 发行包、SHA-256 校验文件及 Sigstore keyless 签名证明均已上传。详细设计见 [GMM Miximage Generator](MIXIMAGE_GENERATOR.md)。

## v1.5.0 — ScreenScraper 主资料体系与跨来源选择性融合

### 目标

以 ScreenScraper 作为各游戏平台的主资料源，其他已启用资料来源作为补充来源。用户可将其他来源中有价值的媒体和简介明确融合到 ScreenScraper 主资料集，最终形成每个平台一套完整、可由 ES-DE 使用的主资料。

### 已确定范围

1. 核查 ScreenScraper 支持的游戏媒体类型，以及 TheGamesDB、LaunchBox、ArcadeDB、GitHub Raw、SteamGridDB、Steam、GOG、GameTDB 等来源的特色媒体；制定媒体类型映射和主媒体目录。
2. ScreenScraper 的 `gamelist.xml` 和主媒体目录位于 `GameData/<platform>/`；其他来源保留在 `GameData/<platform>/Extras/<Provider>/` 独立工作区。
3. 资料刮削媒体展示区将 ScreenScraper 标识为“主媒体（ScreenScraper）”。
4. 其他来源媒体卡片提供“更新到主媒体”，按媒体类型复制到主媒体目录；同名文件安全替换，不同名文件补充，原来源文件保留。
5. 资料编辑页提供“更新到主列表”，将当前简介写入主 `gamelist.xml` 对应游戏的 `<desc>`。
6. ROM 列表在该 ROM 未被 ScreenScraper 匹配且主列表没有对应游戏资料时，以黄色背景提示缺少主资料。

### 实施约束

- 来源数据仍然独立保存；只有用户主动执行融合操作才改变主资料。
- 媒体类型映射必须以 ScreenScraper API 的媒体目录和游戏实际返回资产为依据，不能把 API 全部类型误认为每个平台/游戏均有资源。
- v1.5.0 不考虑 GMM v1.4.0 及之前版本的目录兼容和数据迁移；只验证新的 ScreenScraper 主目录与其他来源独立工作区。
- 媒体融合、简介更新和目录恢复都必须有可重复的路径/XML/文件安全回归测试。

来源类别目录和主类别映射已集中定义在 `SourceProviderCatalog`；`AppPaths`、媒体下载、媒体发现、预览和 Miximage 共用该映射。“更新到主媒体”“更新到主列表”和“更新到主资料”均已实现并有自动化测试。ROM 列表主资料缺失提示已实现；ScreenScraper 14 类媒体映射和代表性游戏真实 API 资源验证已完成。模糊搜索候选确认后按候选 ID 获取详情/媒体的修复已覆盖 9 个来源；ArcadeDB 街机平台来源选择问题已修复。相关 PR #265–#269 均已合并。详细规则见 [v1.5.0 主资料与媒体目录设计](V1.5.0_MAIN_METADATA_DESIGN.md)。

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
| v1.4.0 | Current stable release | Released |
| **v1.5.0** | **ScreenScraper main metadata and selective cross-provider integration** | Confirmed scope implemented and CI-validated; final regression and release preparation remain |
| **2.0** | **Multi-frontend and system support** | Long-term plan |

## v1.4.0 — Miximages

The primary goal of **GMM v1.4.0** was to implement **Miximages**, and the feature has been completed and officially released.

The local compositor, settings UI, generation for checked games, and opt-in post-scrape generation are implemented and merged. Automatic generation is disabled by default and its failures are isolated from completed scraping. 3D Box and Physical Media assets are supported; their provider folders use the ES-DE-compatible names `wheels`, `3dboxes`, and `physicalmedia`. The region/version priority list adds Europe after USA and before Other, while preserving compatibility with older settings. The user completed real ES-DE verification and reported no issues. v1.4.0 has been published with the Windows x64 package, SHA-256 checksum, and Sigstore keyless signing bundle. See [GMM Miximage Generator](MIXIMAGE_GENERATOR.md) for details.

## v1.5.0 — ScreenScraper Main Metadata and Selective Cross-Provider Integration

### Goal

Use ScreenScraper as the primary metadata source for each platform. Other enabled providers remain independent supplemental sources. Users can explicitly integrate selected media and descriptions from those providers into the ScreenScraper main dataset.

### Confirmed scope

1. Audit ScreenScraper game media types and distinctive media from TheGamesDB, LaunchBox, ArcadeDB, GitHub Raw, SteamGridDB, Steam, GOG, and GameTDB; define media mappings and the main media directory layout.
2. Restore the ScreenScraper `gamelist.xml` and media folders directly under `GameData/<platform>/`; keep all other providers under their existing isolated `GameData/<platform>/<provider>/` workspaces.
3. Label ScreenScraper in the scraping media preview as “主媒体（ScreenScraper）”.
4. Add “Update to Main Media” to non-ScreenScraper media cards. Copy by mapped media type, safely replace same-name files, add new files, and retain the source-provider file.
5. Add “Update to Main List” to the description editor, writing the current description to the matching game's `<desc>` in the main `gamelist.xml`.
6. Highlight a ROM row in yellow only when it has no ScreenScraper match and no corresponding game entry in the main list.

### Constraints

- Provider data remains isolated. Only explicit user-triggered integration changes the main dataset.
- Media mapping must be based on the ScreenScraper API media catalogue and assets actually returned for games; a listed type does not imply availability for every platform or game.
- Restore the main workspace without silently overwriting or deleting existing v1.4.0 `<platform>/ScreenScraper/` data.
- Add repeatable path, XML, and file-safety regression tests for workspace restoration and integration actions.

The provider directory and main-category mapping is implemented in `SourceProviderCatalog`. Update to Main Media, Update to Main List, and Update to Main Metadata are implemented with automated coverage. The ROM-list missing-main-metadata warning and live ScreenScraper API validation are complete. Manual candidate confirmation fetches details and media by the selected candidate ID across nine providers. ArcadeDB is available for the canonical `arcade` platform and remains filtered from non-arcade platforms. PRs #265–#269 are merged. See [v1.5.0 Main Metadata and Media Layout Design](V1.5.0_MAIN_METADATA_DESIGN.md).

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
