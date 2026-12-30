# GMM Project Status

**Project:** Game Metadata Manager (GMM)  
**Repository:** https://github.com/chaosxplay/GameMetadataManager  
**Snapshot date:** 2026-12-30  
**Latest stable release:** [v1.5.0](https://github.com/chaosxplay/GameMetadataManager/releases/tag/v1.5.0)  
**Release commit / tag:** `4ab55f9fef9aa6245080f3a4c04c8d61d33e3c90`

## 简体中文

### 1. 当前状态

| 项目 | 状态 |
|---|---|
| 最新正式版本 | v1.5.0，已于 2026-12-30 发布 |
| 主分支 | 已包含 v1.5.0 发布代码 |
| Tag | `v1.5.0` |
| Windows Release / x64 | 成功 |
| 自动化测试 | 889 通过，0 失败，0 跳过 |
| 签名与发布 | Sigstore 验证及 GitHub Release 发布成功 |
| 当前主要前端 | ES-DE |
| GMM 2.0 | 多前端支持，长期规划 |

v1.5.0 Release 使用的 tag 指向当前 main 提交。正式发行工作流完成构建、测试、打包、校验、Sigstore 签名和 GitHub Release 发布。发行资产包括 Windows x64 ZIP、SHA-256 校验文件和 Sigstore 签名证明。

### 2. 当前产品结构

#### 主资料与跨来源融合

- ScreenScraper 是每个平台的主资料来源：主 `gamelist.xml` 和标准媒体目录位于 `GameData/<platform>/` 根目录。
- ScreenScraper 专属扩展媒体位于 `Extras/ScreenScraper/<category>/`；其他来源的媒体和 gamelist 位于 `Extras/<Provider>/`。
- 各来源的 metadata、media、translation 和 gamelist 保持独立，不自动互相复制。
- 用户可显式执行“更新到主媒体”“更新到主资料”“更新到主列表”；按 ROM 完整路径匹配，更新前保护主列表，来源原始数据保留。
- ROM 列表仅在主列表中没有对应游戏资料时显示主资料缺失提示。
- Miximage 只使用平台根目录的 ScreenScraper 主媒体，统一输出到 `GameData/<platform>/miximages/`。
- 不支持 GMM v1.4.0 及更早版本旧媒体目录的自动兼容或迁移。升级前应单独备份旧版 GameData。

详细目录和媒体类别映射见 [v1.5.0 主资料与媒体目录设计](V1.5.0_MAIN_METADATA_DESIGN.md)。

#### 资料来源

当前资料来源显示顺序：

1. ScreenScraper
2. LaunchBox
3. ArcadeDB
4. SteamGridDB
5. TheGamesDB
6. Steam
7. GOG
8. IGDB（未验证，禁用）
9. MobyGames（未验证，禁用）
10. HFSDB（不可用）

GitHub Raw 已从当前版本移除；用户已有的 `Extras/GitHub Raw/` 文件不会自动删除，但 GMM 不再加载或管理。GameTDB 已移除；**TheGamesDB 是另一个独立资料源，仍然保留并需要用户自己的 API Key**。TheGamesDB 月度额度较紧；维护者检查的账号页面显示每月 1,000 次请求，实际额度以用户自己的账号为准。

#### 刮削与模糊搜索

- 正常单个/批量刮削不中断；没有唯一可信匹配时跳过，不等待人工选择。
- 未识别且未手动指定平台的 ROM 根目录不执行正常自动刮削；所选游戏逐个进入独立模糊搜索。
- 未知目录的 GameData 工作区使用原始 ROM 根目录名称的小写形式，例如 `NextGen` → `GameData/nextgen/`。模糊搜索中选择的平台只用于查询和游戏归属，不改变存储位置。
- 模糊搜索默认使用当前识别的平台；未知目录不预选平台。选择平台后才启用搜索；切换来源不改变已选 GMM 平台。
- SteamGridDB 候选预览使用 Grid 图片。
- 正常刮削和模糊搜索统一删除 ROM 文件名/搜索标题中的圆括号 `()`、方括号 `[]` 及其内部全部内容；不保留括号内容作为备用搜索词。
- 街机 SteamGridDB 查询先通过内置 MAME 索引将 ROM-set 短名称解析为规范游戏标题；clone 优先采用 parent 标题，多个语言/别名标题作为独立完整标题处理。
- 模糊搜索日志保留搜索、候选缓存、刮削和匹配结果等有用过程信息，不再显示“成功/未找到/失败”冗余汇总；正常批量刮削的结果统计保持不变。

### 3. 发行验证

**正式发行工作流：** [Windows Build #2248](https://github.com/chaosxplay/GameMetadataManager/actions/runs/52651844118)

- 自动化测试：889 通过，0 失败，0 跳过。
- 行覆盖率：47%；分支覆盖率：45.22%。
- 本地化验证：三种语言共 1,532 个共享键，无硬编码中文 C# 字符串。
- Windows Release / x64 publish、Launcher 构建成功。
- ZIP 打包及校验成功：331 个文件，其中包含 70 个 RomNameCN CSV 文件；所有 checksum 验证通过。
- Sigstore 签名和验证成功，GitHub Release 发布成功。
- 仍存在非致命 WindowsBase reference-conflict warnings 和 Launcher CS1717 warning；无构建错误。

ScreenScraper 媒体目录此前已完成真实 API 验证：14 类均能在 API 目录中定位，代表性 GBA 样本实际提供的 13/13 类媒体下载成功；该结果不表示所有游戏均拥有全部媒体。SteamGridDB 自动化回归使用模拟 API；真实 API 的结果仍受服务端目录、地区、网络和账号状态影响。

### 4. 已合并实现

PR #265–#284 已合并到 `main`，包含主媒体体系、来源映射、主资料融合、模糊搜索工作流、资料来源调整、日志精简、GameTDB/GitHub Raw 移除，以及 v1.5.0 版本号、发行文档和发布流程。发布后 PR #281–#283 完成版本文档、导航名称和 README 对齐；PR #284 修复 RomNameCN 平台重复日志并清理街机中文名称括号备注。

### 4.1 发布后主分支验证

最新主分支提交：`4c267e7cae75c620f830bc7f864ae9d2d364919b`（PR #284）。[Windows Build #2277](https://github.com/chaosxplay/GameMetadataManager/actions/runs/52746637275) 成功：889 项测试通过，0 失败、0 跳过；行覆盖率 47%，分支覆盖率 45.19%；本地化验证、Windows x64 构建、Launcher、ZIP 打包和 checksum 校验通过。该工作流的发布与签名步骤已跳过，没有产生新版本发行包；最新稳定版本仍为 v1.5.0。

### 5. 当前刮削工作流原则

- 正常批量或单个刮削全程不中断，不暂停等待用户人工选择。
- 没有唯一可信自动匹配结果时跳过该游戏；未匹配或结果不满意的游戏由独立“模糊搜索”处理。
- 旧的“两阶段刮削”方案已废弃，不得重新纳入路线图或实现目标。
- 不同资料来源的数据、媒体、翻译和 gamelist 保持独立。
- 未知/混合平台目录不通过单个 ROM 扩展名或 ZIP 内部内容推断整个目录的平台。

### 6. GMM 2.0 — 多前端支持

GMM 2.0 是长期目标，首批计划评估 ES-DE、RetroBat、Batocera、RetroPie 和 Recalbox。v1.x 仍以 ES-DE 为当前目标；每个前端必须依据正式规范和实机验证，不得仅因支持 `gamelist.xml` 就宣称兼容。

### 7. 文档维护原则

历史聊天用于追溯需求；当前代码、自动化测试、已合并 PR、正式发行说明和用户最新决定优先。旧方案如已废弃，只保留历史背景，不得作为当前实现依据。

## English

### Current status

- Latest stable release: **v1.5.0**, published on 2026-12-30.
- Release tag: `v1.5.0`, pointing to `4ab55f9fef9aa6245080f3a4c04c8d61d33e3c90`.
- Official Windows x64 build, automated tests, packaging, checksum validation, Sigstore signing, and GitHub Release publishing all succeeded.
- Automated tests: 889 passed, 0 failed, 0 skipped.
- Current frontend focus: ES-DE. GMM 2.0 multi-frontend support remains a long-term goal.

### Product and data model

ScreenScraper is the main metadata provider. Its main gamelist and standard media live directly under `GameData/<platform>/`. ScreenScraper-specific extra media lives under `Extras/ScreenScraper/<category>/`; other providers' media and gamelists live under `Extras/<Provider>/`.

Provider metadata, media, translations, and gamelists remain isolated unless the user explicitly invokes Update to Main Media, Update to Main Metadata, or Update to Main List. Miximages read only platform-root ScreenScraper main media and are written to `GameData/<platform>/miximages/`.

The v1.5.0 release does not provide automatic compatibility or migration for the v1.4.0-and-earlier media layout. Back up old GameData separately before upgrading.

Current provider order: ScreenScraper, LaunchBox, ArcadeDB, SteamGridDB, TheGamesDB, Steam, GOG, IGDB (unverified/disabled), MobyGames (unverified/disabled), and HFSDB (unavailable). GitHub Raw and GameTDB have been removed. TheGamesDB is a distinct provider that remains supported and requires the user's API key; its monthly quota is restrictive.

Normal scraping remains uninterrupted and accepts only a unique trustworthy match. Unknown ROM roots without a manually selected platform use per-game fuzzy search and a lowercase ROM-root storage folder. Fuzzy-search platform selection affects provider lookup and game classification, never the storage namespace. Normal scraping and fuzzy search both remove all parenthesized and square-bracketed content from search titles. Arcade SteamGridDB searches resolve MAME short names to canonical titles, preferring parent titles for clone sets. SteamGridDB candidate previews use Grid artwork. The redundant fuzzy-search end-of-run count summary is removed; normal batch-scrape statistics remain unchanged.

### Release validation

[Windows Build #2248](https://github.com/chaosxplay/GameMetadataManager/actions/runs/52651844118) completed successfully:

- 889 tests passed, 0 failed, 0 skipped.
- Line coverage: 47%; branch coverage: 45.22%.
- Localization validation passed with 1,532 shared keys across three languages.
- Windows Release/x64 publish and launcher build succeeded.
- ZIP packaging and checksum validation succeeded: 331 files, including 70 RomNameCN CSV files.
- Sigstore signing and verification succeeded; the GitHub Release was published.
- Non-fatal WindowsBase reference-conflict warnings and Launcher CS1717 warning remain.

The ScreenScraper live media catalogue check previously confirmed 14 approved API categories and successful downloads for all 13 categories available for the representative GBA sample. SteamGridDB automated regression tests use mocked API responses; live results still depend on the provider catalogue, region, network, and account state.

### Latest post-release main-branch validation

Latest main commit: `4c267e7cae75c620f830bc7f864ae9d2d364919b` (PR #284). [Windows Build #2277](https://github.com/chaosxplay/GameMetadataManager/actions/runs/52746637275) succeeded: 889 tests passed, 0 failed, 0 skipped; line coverage was 47% and branch coverage was 45.19%. Localization validation, Windows x64 build, launcher, ZIP packaging, and checksum validation passed. Publish and signing steps were skipped, so no new release package was produced; v1.5.0 remains the latest stable release.

### Development principles

Normal scraping must not pause for user selection. Unmatched or unsatisfactory results are handled through the separate Fuzzy Search workflow. The abandoned two-stage scraping proposal must not be reintroduced. Provider data remains isolated, and unknown/mixed ROM roots must not be assigned a platform based on an individual ROM extension or ZIP contents.

GMM 2.0 multi-frontend support is a long-term goal. ES-DE remains the current v1.x target; RetroBat, Batocera, RetroPie, and Recalbox require separate specification and real-device validation before compatibility is claimed.
