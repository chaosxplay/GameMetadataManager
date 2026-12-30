# GMM Automated Testing Guide

**Project:** Game Metadata Manager (GMM)  
**Test framework:** xUnit 2.9.3 / Microsoft.NET.Test.Sdk 17.12.0  
**Target framework:** .NET 8 Windows  
**Last reviewed:** 2026-12-30

## 简体中文

### 1. 测试项目

自动化测试位于：

`tests/GameMetadataManager.Tests/GameMetadataManager.Tests.csproj`

测试项目使用 xUnit，并作为 `GameMetadataManager.sln` 的组成项目参与本地和 CI 测试。测试以本地 fixture、临时目录和可控依赖为主，不应依赖用户真实 ROM 收藏或在线资料来源 API。

### 2. 本地运行

在仓库根目录执行：

```powershell
dotnet restore GameMetadataManager.sln
dotnet test GameMetadataManager.sln --configuration Release
```

如需只运行测试项目：

```powershell
dotnet test tests/GameMetadataManager.Tests/GameMetadataManager.Tests.csproj --configuration Release
```

测试目标为 `net8.0-windows`。在非 Windows 环境运行时，需要安装支持 Windows targeting 的 .NET 8 SDK；涉及 WinForms 或 Windows 专属行为的测试仍应在 Windows CI / Windows 环境验证。

### 3. CI 测试流程

工作流：`.github/workflows/windows-build.yml`

当前 Windows CI 流程依次执行：

1. 检出主仓库及构建所需的 MAME / RomNameCN 数据集。
2. 运行 `scripts/Validate-Localization.ps1`。
3. 安装 .NET 8 并恢复解决方案。
4. 使用 `dotnet-coverage` 收集覆盖率，并运行 `dotnet test GameMetadataManager.sln --configuration Release --no-restore`。
5. 汇总行覆盖率和分支覆盖率，并上传 Cobertura 报告。
6. 执行 Release 构建及 Windows x64 发布流程。

CI 当前会检查覆盖率报告是否生成且包含有效源码行；本文不设定未经项目确认的固定覆盖率百分比门槛。

### 4. 主要自动化覆盖范围

现有测试按服务和回归问题组织，覆盖范围包括：

- **游戏匹配：** 标题规范化、Unicode、地区/语言标记、圆括号/方括号内容完全移除、续作识别、候选合理性、别名、评分和自动匹配决策；覆盖正常刮削和模糊搜索共享标题清理。
- **ROM 扫描与平台：** 递归扫描、平台映射、ZIP ROM 识别、同名 ROM 子目录区分、路径排序和取消行为；平台扩展名清单回归验证；PNG 只作为 PICO-8 / TIC-80 卡带格式，不在跨平台扫描时全局放行，并验证普通图片 PNG 排除、平台目录识别，以及 ARRM 的 `downloaded_images` 媒体目录（含大小写变体）排除。另覆盖未知/混合目录不使用单 ROM 猜测平台、已保存手动选择优先级和 Arcade 目录别名的手动覆盖。
- **gamelist XML：** 安全解析、DTD / 外部实体防护、导入导出、往返持久化、备份、ROM 根目录边界和来源隔离；覆盖按 ROM 完整路径 Upsert、保留无关条目、重复路径拒绝和混合平台存储目录覆盖。
- **路径与工作区：** 平台/来源目录映射、路径穿越防护、媒体工作区隔离、同名文件冲突；覆盖单游戏来源工作区、每游戏存储目录、未知/混合 ROM 根目录共享存储命名空间、Arcade 子目录媒体路径裁剪，以及主资料缺失检查使用显式存储目录。
- **设置与地区优先级：** 设置读写、旧配置恢复、并发保护、来源独立的地区/版本优先级。
- **刮削来源：** ScreenScraper、LaunchBox、ArcadeDB、SteamGridDB、TheGamesDB、Steam、GOG 客户端及工作流回归；GitHub Raw 和 GameTDB 已从当前版本移除，TheGamesDB 与 GameTDB 是不同服务。
- **媒体：** 媒体下载、候选截图缓存、素材发现、缺失资源和下载异常处理；街机 SteamGridDB 测试覆盖 MAME ROM-set 短名称到规范标题的转换、clone parent 标题和别名拆分；回归测试 `MediaDiscovery_FindsExistingMediaInUnknownMixedWorkspaceWithoutGamePlatformId` 验证单个游戏 PlatformId 为空时，只要共享 storage folder 可解析，仍能按 ROM 相对目录发现已有来源媒体。
- **Miximages：** 本地合成、素材选择、批量生成、来源隔离输出路径及路径安全；不包含 ES-DE `downloaded_media` 导出功能。
- **翻译与本地化：** Gemini、百度翻译、RomNameCN、资源文件及本地化验证。
- **视频与界面辅助逻辑：** WebView2 播放脚本、预览布局及相关生命周期回归。

具体测试文件以 `tests/GameMetadataManager.Tests` 当前主分支为准；测试名称和覆盖范围会随实现持续变化。

### 5. 自动化测试不能替代的验证

以下事项仍需在真实 Windows / ES-DE 环境中进行代表性验证：

- GMM 实际启动、设置界面和媒体预览体验。
- Miximage 在 ES-DE 中的最终显示效果，以及导出目录和 ROM 子目录对应关系。
- 真实资料来源 API 的凭据、配额、服务端变更和网络异常。
- 用户机器上的代理、WebView2 运行环境、视频编码和实际 ROM 收藏差异。

自动化测试通过不等于所有第三方 API、设备环境和前端显示行为均已验证。

### 6. 修改代码时的要求

1. 优先为修复的缺陷增加可重复的回归测试。
2. 路径、XML、来源隔离、设置迁移和媒体写入等高风险逻辑必须覆盖边界条件。
3. 测试应使用临时目录和本地数据，避免修改用户数据。
4. 运行失败时先定位失败测试和根因，再修复并重跑相关测试及完整解决方案测试。
5. 不得将仅完成构建、尚未完成测试的变更报告为测试通过。

## English

### 1. Test project

Automated tests are located in `tests/GameMetadataManager.Tests/GameMetadataManager.Tests.csproj`. The project uses xUnit and is included in `GameMetadataManager.sln`. Tests should primarily use local fixtures, temporary directories, and controlled dependencies rather than users' ROM collections or live metadata APIs.

### 2. Run locally

From the repository root:

```powershell
dotnet restore GameMetadataManager.sln
dotnet test GameMetadataManager.sln --configuration Release
```

To run only the test project:

```powershell
dotnet test tests/GameMetadataManager.Tests/GameMetadataManager.Tests.csproj --configuration Release
```

The target framework is `net8.0-windows`. Non-Windows environments require a .NET 8 SDK with Windows targeting support; WinForms and Windows-specific behavior must still be verified on Windows.

### 3. CI workflow

The workflow at `.github/workflows/windows-build.yml` validates localization, restores the solution, runs the full test suite with `dotnet-coverage`, summarizes line and branch coverage, uploads Cobertura reports, and then builds and publishes the Windows x64 application.

CI verifies that a non-empty coverage report is produced. This document does not invent a fixed coverage percentage threshold.

### 4. Main coverage areas

Current test files cover matching and candidate decisions; ROM scanning, ZIP support, platform mapping, unknown/mixed-directory no-guess behavior, persisted/manual platform precedence, and platform-specific PNG cartridge filtering for PICO-8/TIC-80; secure gamelist XML import/export, path-keyed Upsert, preservation of unrelated entries, and duplicate-path rejection; single-game provider workspaces, shared storage namespaces for unknown/mixed ROM roots, per-game storage namespaces, arcade media-subdirectory resolution, and metadata-coverage folder overrides; path boundaries and provider isolation; provider platform requirements and filter capabilities; settings and region/version priorities; provider clients and scraping workflows; media discovery with empty per-game PlatformId but a resolvable shared storage folder, ROM-relative media filtering, and download behavior; Miximage generation, ScreenScraper main-workspace output paths, and path safety; translation and localization; and WebView2-related playback logic.

The exact test inventory is defined by the current contents of `tests/GameMetadataManager.Tests`.

### 5. Manual verification boundaries

Automated tests do not replace real Windows checks, live third-party API and quota behavior, or actual WebView2 codec/runtime behavior. The v1.4.0 Miximage layout was verified on a real ES-DE installation; the v1.5.0 platform-root `miximages/` path is a separate layout and should be checked on ES-DE independently.

### 6. Change requirements

Add reproducible regression tests for bug fixes. Cover boundary conditions for paths, XML, provider isolation, settings migration, and media writes. Use temporary directories and local fixtures. Report test success only after the relevant tests have completed successfully.


## Latest verified CI snapshot

**Post-release main-branch CI:** [Windows Build #2277](https://github.com/chaosxplay/GameMetadataManager/actions/runs/52746637275), for commit `4c267e7cae75c620f830bc7f864ae9d2d364919b` (PR #284), completed successfully on 2026-12-30. It passed 889 tests with 0 failures and 0 skipped tests; line coverage was 47% and branch coverage was 45.19%. Localization validation (1,532 shared keys), Windows x64 build, launcher build, ZIP packaging (331 files), and checksum validation passed. Publish and signing jobs were skipped; this was a main-branch validation build, not a new release.

## Latest verified CI snapshot

截至 2026-12-30，GMM v1.5.0 正式发行工作流 [Windows Build #2248](https://github.com/chaosxplay/GameMetadataManager/actions/runs/52651844118) 成功完成：889 项测试通过，0 失败、0 跳过；行覆盖率 47%，分支覆盖率 45.22%；本地化验证通过（1,532 个共享键、三种语言）；Windows Release / x64 发布、Launcher、ZIP 打包及文件校验通过（331 个文件、70 个 RomNameCN CSV，所有 checksum 验证成功）。Sigstore 签名与验证成功，GitHub Release 发布成功。

街机 SteamGridDB 自动化回归测试使用模拟 API 响应，不代表实时服务端目录和用户账号行为。自动化测试不能替代真实 API、配额、网络、代理和 Windows 用户环境检查。

The official GMM v1.5.0 release workflow [Windows Build #2248](https://github.com/chaosxplay/GameMetadataManager/actions/runs/52651844118) succeeded: 889 tests passed, 0 failed, 0 skipped; line coverage was 47%, branch coverage was 45.22%; localization validation passed (1,532 shared keys across three languages); Windows Release/x64 publish, launcher build, ZIP packaging, and checksum validation passed (331 files, including 70 RomNameCN CSV files). Sigstore signing and verification succeeded, and the GitHub Release was published.

Arcade SteamGridDB automated regression tests use mocked API responses and do not represent the live provider catalogue or an individual user's account behavior. Automated tests do not replace checks against live APIs, quotas, networking, proxies, or the actual Windows user environment.
