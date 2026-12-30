# GMM Project Status

**Project:** Game Metadata Manager (GMM)  
**Repository:** https://github.com/chaosxplay/GameMetadataManager  
**Snapshot date:** 2026-12-30  
**Latest stable release:** [v1.4.0](https://github.com/chaosxplay/GameMetadataManager/releases/tag/v1.4.0)  
**Release in preparation:** v1.5.0

## 简体中文

### 1. 当前状态

| 项目 | 状态 |
|---|---|
| 最新正式版本 | v1.4.0 |
| 当前发行准备版本 | v1.5.0 |
| v1.5.0 代码范围 | 已实现并合并到 main |
| 自动化测试 / Windows 构建 | Windows Build #2238 成功 |
| 正式发布 | 尚未创建 v1.5.0 Tag / Release |
| 当前主要前端 | ES-DE |
| GMM 2.0 | 多前端支持，长期规划 |

本快照以 2026-12-30 的 main、合并 PR、Windows CI 和当前文档为依据。自动化测试通过不代表最新第三方 API 查询已完成真实账号实测；发行前仍需完成代表性 Windows 实机检查。

### 2. v1.4.0 — Miximages

v1.4.0 已正式发布。该版本提供本地 Miximage 合成、设置、勾选游戏批量生成和可选的刮削后自动生成。自动生成默认关闭；生成失败不影响已完成的资料刮削。用户已在 ES-DE 实机验证显示效果。v1.4.0 的 Miximage 输出位于当前资料来源独立工作区的 `miximages/`，不自动导出到 ES-DE `downloaded_media`。v1.5.0 将其调整为只使用 ScreenScraper 主媒体并输出到平台根目录 `GameData/<platform>/miximages/`。

### 3. v1.5.0 — 发行范围与完成情况

**v1.5.0 的已确认代码范围已完成并合并到 main；当前处于发行准备阶段。**

#### 主资料与跨来源融合

- ScreenScraper 是每个平台的主资料来源：主 `gamelist.xml` 和标准媒体目录位于 `GameData/<platform>/` 根目录。
- ScreenScraper 专属扩展媒体位于 `Extras/ScreenScraper/<category>/`；其他来源的媒体和 gamelist 位于 `Extras/<Provider>/`。
- 各来源的 metadata、media、translation 和 gamelist 保持独立，不自动互相复制。
- 用户可显式执行“更新到主媒体”“更新到主资料”“更新到主列表”；按 ROM 完整路径匹配，更新前保护主列表，来源原始数据保留。
- ROM 列表仅在主列表中没有对应游戏资料时显示主资料缺失提示。
- Miximage 只使用平台根目录的 ScreenScraper 主媒体，不使用 Extras 中其他来源的媒体。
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

GitHub Raw 已从当前版本移除；用户已有的 `Extras/GitHub Raw/` 文件不会自动删除，但 GMM 不再加载或管理。GameTDB 已移除；**TheGamesDB 是另一个独立资料源，仍然保留并需要用户自己的 API Key**。TheGamesDB 月度额度较紧，维护者检查的账号页面显示每月 1,000 次请求，实际额度以用户自己的账号为准。

#### 刮削与模糊搜索

- 正常单个/批量刮削不中断；没有唯一可信匹配时跳过，不等待人工选择。
- 未识别且未手动指定平台的 ROM 根目录不执行正常自动刮削；所选游戏逐个进入独立模糊搜索。
- 未知目录的 GameData 工作区使用原始 ROM 根目录名称的小写形式，例如 `NextGen` → `GameData/nextgen/`。模糊搜索中选择的平台只用于查询和游戏归属，不改变存储位置。
- 模糊搜索默认使用当前识别的平台；未知目录不预选平台。选择平台后才启用搜索；切换来源不改变已选 GMM 平台。
- SteamGridDB 候选预览使用 Grid 图片。
- 正常刮削和模糊搜索统一删除 ROM 文件名/搜索标题中的圆括号 `()`、方括号 `[]` 及其内部全部内容；不保留括号内容作为备用搜索词。
- 街机 SteamGridDB 查询先通过内置 MAME 索引将 ROM-set 短名称解析为规范游戏标题；clone 优先采用 parent 标题，多个语言/别名标题作为独立完整标题处理。
- 模糊搜索日志保留搜索、候选缓存、刮削和匹配结果等有用过程信息，不再显示“成功/未找到/失败”冗余汇总；正常批量刮削的结果统计保持不变。

#### 已合并实现

| PR | 内容 | 合并提交 |
|---|---|---|
| #265–#275 | 主媒体体系、来源映射、主资料融合、模糊搜索和未知平台工作流 | 已合并 |
| #276 | 统一 ROM 搜索标题括号清理、匹配日志精简、移除 GameTDB | `0c026550` |
| #277 | 调整资料来源顺序、移除 GitHub Raw | `ca8efbe1` |
| #278 | 修正模糊搜索平台行为及 SteamGridDB 候选预览 | `27764853` |
| #279 | 精简模糊搜索结束日志、修复街机 SteamGridDB 标题解析 | `f2a3c89a` |

### 4. 最新 CI 与已知验证边界

- PR #279 对应 Windows Build #2237：889 项测试通过，0 失败、0 跳过；行覆盖率 47%，分支覆盖率 45.22%；本地化验证通过（1,532 个共享键）；Windows Release、x64 publish、Launcher、ZIP 和 checksum 校验成功（331 个文件、70 个 RomNameCN CSV）。
- 合并到 main 后 Windows Build #2238 成功，构建、打包和校验通过；由于该次是普通 main push，签名和发布 job 按工作流条件跳过，这是预期行为。
- CI 中仍有非致命 WindowsBase reference-conflict warnings 和 Launcher CS1717 warning；没有构建错误。
- ScreenScraper 媒体目录此前已完成真实 API 验证：14 类均能在 API 目录中定位，代表性 GBA 样本实际提供的 13/13 类媒体下载成功；该结果不表示所有游戏均拥有全部媒体。
- 最新街机 SteamGridDB 修复已通过模拟 API 的自动化回归测试；`aof2.zip`、`altbeastj.zip` 尚需发行前使用真实 SteamGridDB API 做代表性实机确认。

CI 记录：
- [Windows Build #2237](https://github.com/chaosxplay/GameMetadataManager/actions/runs/52544900695)
- [Windows Build #2238](https://github.com/chaosxplay/GameMetadataManager/actions/runs/52545506477)

### 4.1 v1.5.0 发布前检查清单

- [ ] 审核并合并 v1.5.0 发行准备 PR。
- [ ] 在真实 Windows 环境检查启动、三种界面语言、ROM 扫描、资料来源切换、主资料显示、媒体预览及列表编辑。
- [ ] 使用真实 SteamGridDB API 测试街机 `aof2.zip`、`altbeastj.zip` 的正常刮削与模糊搜索。
- [ ] 确认旧版 GameData 已独立备份，并确认用户理解 v1.5.0 不提供旧目录自动迁移。
- [ ] 在发行准备 PR 合并后创建 `v1.5.0` tag，监控 Windows Build、签名验证和 GitHub Release 发布工作流。
- [ ] 发布后检查 ZIP、SHA-256 和 Sigstore bundle 三项发行资产可下载且验证通过。
- [ ] 正式发布后将 README、项目状态和开发文档中的最新稳定版本及下载链接更新为 v1.5.0。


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

### Current snapshot

- Latest stable release: v1.4.0.
- Release being prepared: v1.5.0; its confirmed implementation scope is merged into main, but no v1.5.0 tag or GitHub Release has been created.
- Latest main-branch Windows Build #2238 succeeded.
- v1.x remains ES-DE-oriented. GMM 2.0 multi-frontend support is a long-term goal.

### v1.5.0 scope

ScreenScraper is the main metadata source. Its main gamelist and standard media folders live directly under `GameData/<platform>/`. ScreenScraper-specific extra media and all other providers' media/gamelists live under `Extras/<Provider>/`. Provider metadata, media, translations, and gamelists remain isolated unless the user explicitly invokes Update to Main Media, Update to Main Metadata, or Update to Main List.

The v1.5.0 release does not provide automatic compatibility or migration for the v1.4.0-and-earlier media layout. Back up old GameData separately before upgrading.

Current provider order: ScreenScraper, LaunchBox, ArcadeDB, SteamGridDB, TheGamesDB, Steam, GOG, IGDB (unverified/disabled), MobyGames (unverified/disabled), HFSDB (unavailable). GitHub Raw has been removed. GameTDB has been removed, while TheGamesDB is a distinct provider that remains supported and requires the user's API key. Its monthly quota is restrictive; the account checked by the maintainer showed 1,000 requests per month, while actual limits depend on the user's account.

Normal scraping remains uninterrupted and accepts only a unique trustworthy match. Unknown ROM roots without a manually selected platform use per-game fuzzy search and a lowercase ROM-root storage folder. Fuzzy-search platform selection affects provider lookup and game classification, never the storage namespace. Normal scraping and fuzzy search both remove all parenthesized and square-bracketed content from search titles. Arcade SteamGridDB searches resolve MAME short names to canonical titles, preferring parent titles for clone sets. SteamGridDB candidate previews use Grid artwork. The redundant fuzzy-search end-of-run count summary is removed; normal batch-scrape statistics remain unchanged.

### Latest CI

- Windows Build #2237 for PR #279: 889 tests passed, 0 failed, 0 skipped; line coverage 47%, branch coverage 45.22%; localization validation passed with 1,532 shared keys; Windows Release/x64, launcher, ZIP packaging, and checksum validation succeeded (331 files, including 70 RomNameCN CSV files).
- Windows Build #2238 on merged main succeeded. Release-only signing and publishing jobs were correctly skipped for the ordinary main push.
- Non-fatal WindowsBase reference-conflict warnings and Launcher CS1717 warning remain.
- ScreenScraper's live media catalogue validation previously confirmed 14 API categories and successful downloads for all 13 categories available for the representative GBA sample.
- The arcade SteamGridDB regression tests use mocked API responses. Real-account smoke testing of `aof2.zip` and `altbeastj.zip` remains a release-preparation check.

See [the v1.5.0 design](V1.5.0_MAIN_METADATA_DESIGN.md), [roadmap](ROADMAP.md), [development guide](DEVELOPMENT.md), and [testing guide](TESTING.md).
