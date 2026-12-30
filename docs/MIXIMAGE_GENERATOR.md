# GMM Miximage Generator

**Status:** The compositor, settings UI, selected-game workflow, opt-in post-scrape generation, 3D Box / Physical Media assets, and original ES-DE verification were implemented in v1.4.0. In v1.5.0, Miximage generation is restricted to the ScreenScraper main workspace and writes to the platform-root `miximages/` directory.

## 中文说明

### 目标与素材规则

Miximage 是由游戏现有本地媒体合成的一张展示图。GMM 参考 ES-DE 的素材规则和生成选项，同时保持 ROM 相对目录映射和安全文件写入。

v1.5.0 中，Miximage 只允许使用 ScreenScraper 主资料。生成器不调用网络、不重新刮削，也不修改原始素材；不会读取或借用 `Extras/<Provider>/` 中其他资料来源的媒体。

- **游戏截图（必需）**：没有可读取的游戏截图时，不生成 Miximage。
- **Wheels（可选）**：只从主媒体 `marquees/` 读取 ScreenScraper Wheel，不使用 ScreenScraper Marquee。
- **3D 游戏盒（可选）**：从主媒体 `3dboxes/` 读取。
- **2D 封面（可选回退）**：没有 3D 游戏盒且启用封面回退时，从主媒体 `covers/` 读取。
- **实体介质（可选）**：从主媒体 `physicalmedia/` 读取。
- 其他素材缺失时仍可生成；不会跨来源复制或借用图片。

### 输出与路径

- 默认输出：PNG，1280×960（4:3）。
- 支持的目标分辨率：640×480、1280×960、1920×1440。
- **v1.5.0 输出目录：** `GameData/<platform>/miximages/`。
- 只读取 ScreenScraper 主目录素材；Miximage 不是独立资料来源，不建立 provider 子目录。
- 保留 ROM 相对目录。例如 ROM 位于 `cps1/GameB.zip`，输出位于 `miximages/cps1/GameB.png`。
- 输出文件使用 ROM basename，不添加媒体类别后缀。
- 不提供向 ES-DE `downloaded_media` 自动导出或复制的功能。
- 写入采用同目录临时文件再原子替换；默认不覆盖已有 Miximage。
- v1.4.0 及更早版本曾将 Miximage 放在各资料来源独立工作区；v1.5.0 不兼容或迁移旧版 Miximage 路径。

### 合成选项

| 选项 | 默认值 | 说明 |
|---|---|---|
| 横向截图适配 | Crop | 可选 Crop、Contain、Stretch |
| 纵向截图适配 | Contain | 可选 Crop、Contain、Stretch |
| 宽高比阈值 | High | 超出容差后才应用 Crop / Contain |
| 空白区域颜色 | Frame | 使用截图取样得到的边框色，也可选黑色 |
| 截图缩放 | Sharp | 最近邻或平滑插值 |
| 盒子大小 | Medium | Small、Medium、Large |
| 实体介质大小 | Medium | Small、Medium、Large |
| 包含 Wheels | 是 | 可关闭 |
| 包含盒子 | 是 | 可关闭 |
| 缺少 3D 盒时使用封面 | 是 | 可关闭 |
| 包含实体介质 | 是 | 可关闭 |
| 移除上下黑边 | 否 | 可选 |
| 移除左右黑边 | 否 | 可选 |
| 旋转横向盒图 | 否 | 可选 |
| 覆盖已有 Miximage | 否 | 默认跳过已有文件 |
| 刮削后自动生成 | 否 | 默认关闭；失败不会影响已完成的资料刮削 |

当前实现包括本地素材查找、截图必需规则、3D Box 与 Physical Media 素材支持、封面回退、截图适配、边框颜色取样、透明边缘裁剪、阴影、横向盒图旋转、原子 PNG 输出；画布采用透明背景，截图框、盒图、实体介质和 Wheels 的尺寸比例及 Wheels 动态缩放按 ES-DE Miximage 布局校准。设置界面、勾选游戏的离线批量生成、进度显示、取消和结果统计均已接入。手动生成只处理游戏列表中勾选的游戏；刮削后自动生成只处理本次刮削的游戏。相关布局与 Wheels 尺寸算法参考 ES-DE 的 MIT 授权实现，见 `licenses/ES-DE-MiximageGenerator-MIT.txt`。自动生成默认关闭，失败不会影响刮削结果。

### v1.5.0 发布前检查

1. 执行完整自动化测试，重点覆盖主媒体素材查找、缺失素材、同名 ROM 子目录、覆盖策略和刮削失败隔离。
2. 执行 Windows x64 Release 构建，检查 ZIP 内容和 SHA-256。
3. 在真实 ES-DE 环境确认 v1.5.0 平台根目录 `miximages/` 输出仍能正确显示；v1.4.0 的 ES-DE 验证不自动代表新目录布局已完成实机验收。
4. GMM 不提供 `downloaded_media` 自动导出；不得在代码、设置或文档中重新引入该功能。

## English

### Goal and asset rules

A Miximage is a composite image generated from a game's existing local artwork. GMM follows ES-DE's asset requirements and configuration concepts while retaining ROM-relative directory mapping and safe file writes.

In v1.5.0, Miximage generation is restricted to the ScreenScraper main workspace. It is offline, does not scrape or modify original assets, and never reads or borrows media from other providers under `Extras/<Provider>/`.

- **Gameplay screenshot (required):** no Miximage is generated if a readable screenshot is unavailable.
- **Wheels (optional):** read the ScreenScraper Wheel from the main `marquees/` folder; the ScreenScraper Marquee type is not used.
- **3D box (optional):** read from main `3dboxes/`.
- **2D cover (optional fallback):** read from main `covers/` when no 3D box is available and fallback is enabled.
- **Physical media (optional):** read from main `physicalmedia/`.
- Missing optional assets do not prevent generation. Assets are never copied or borrowed across providers.

### Output and paths

- Default output: PNG, 1280×960 (4:3).
- Supported resolutions: 640×480, 1280×960, and 1920×1440.
- **v1.5.0 output:** `GameData/<platform>/miximages/`.
- Only ScreenScraper main-workspace assets are read. Miximages are not a separate provider and do not have a provider subfolder.
- ROM-relative subdirectories are preserved.
- The output filename uses the ROM basename without a media-category suffix.
- Automatic export or copying to ES-DE's `downloaded_media` directory is not supported.
- Files are written to a temporary sibling file and atomically replaced. Existing Miximages are skipped by default.
- v1.4.0 and earlier stored Miximages in provider-isolated workspaces; v1.5.0 does not support or migrate those old Miximage paths.

### Options

The settings UI supports independent landscape/portrait screenshot fitting (Crop, Contain, Stretch), aspect-ratio threshold, sampled frame or black fill, nearest-neighbour or smooth scaling, box and physical-media size, Wheels/box/cover-fallback/physical-media toggles, black-bar removal, horizontal box rotation, overwrite policy, and opt-in post-scrape generation. Automatic generation is disabled by default; failures do not interrupt or roll back completed scraping.

The compositor uses local media, a required screenshot, optional 3D Box and Physical Media, cover fallback, screenshot fitting, sampled frame color, transparent-edge trimming, shadows, horizontal box rotation, and atomic PNG writes. The transparent canvas and the relative sizing of the screenshot frame, box, physical media, and dynamically scaled Wheels follow the ES-DE Miximage layout. Manual generation processes only checked games; post-scrape generation processes only games from the current scrape. Layout and Wheels sizing algorithms reference the MIT-licensed ES-DE implementation; see `licenses/ES-DE-MiximageGenerator-MIT.txt`.

### v1.5.0 pre-release checks

1. Run the full automated suite, focusing on main-workspace asset discovery, missing assets, same-named ROMs in subdirectories, overwrite policy, and failure isolation from scraping.
2. Run the Windows x64 Release build and validate ZIP contents and SHA-256.
3. Verify on a real ES-DE installation that v1.5.0's platform-root `miximages/` output is displayed correctly. The v1.4.0 ES-DE test does not by itself validate the changed v1.5.0 directory layout.
4. GMM does not automatically export Miximages to `downloaded_media`; do not reintroduce this feature in code, settings, or documentation.
