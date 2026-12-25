# GMM Miximage Generator

**Status:** Core compositor, settings UI, offline batch workflow, opt-in post-scrape generation, 3D Box / Physical Media assets, and ES-DE media-root export implemented and merged; real ES-DE verification remains.

## 中文说明

### 目标

Miximage 是由游戏现有本地媒体合成的一张展示图。GMM 参考 ES-DE 的素材规则和生成选项，但保留 GMM 自身的资料来源隔离、ROM 子目录映射和安全文件写入机制。

第一阶段不调用网络、不重新刮削，也不修改来源原始素材。合成器只读取一个指定资料来源目录中的媒体。

### 素材规则

- **游戏截图（必需）**：没有可读取的游戏截图时，不生成 Miximage。
- **Marquee（可选）**：优先从 `marquees` 目录读取，兼容 `wheels`。
- **3D 游戏盒（可选）**：从 `3dboxes` 读取。
- **2D 封面（可选回退）**：没有 3D 游戏盒且启用封面回退时，从 `covers` 读取。
- **实体介质（可选）**：从 `physicalmedia` 读取。
- 其他素材缺失时仍可生成；不会为了凑齐素材而跨来源复制或借用图片。

### 输出与路径

- 默认输出：PNG，1280×960（4:3）。
- 支持的目标分辨率：640×480、1280×960、1920×1440。
- 输出目录：每个平台、每个资料来源独立的 `GameData/<platform>/<provider>/miximages/`。
- 保留 ROM 相对目录。例如 ROM 位于 `cps1/GameB.zip`，输出位于 `miximages/cps1/GameB.png`。
- 输出文件使用 ROM basename，不添加媒体类别后缀。
- GMM 为保持资料来源隔离，将输出保存在对应来源的 `GameData/<platform>/<provider>/miximages/`。
- ES-DE 本身使用 `<mediaRoot>/<system>/miximages/`。可在设置中选择 ES-DE 的 `downloaded_media` 根目录并启用自动导出；GMM 会按平台和 ROM 相对目录复制到正确位置。也可手动复制来源目录内容，ROM 子目录结构保持一致。
- 写入采用同目录临时文件再原子替换；默认不覆盖已有 Miximage。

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
| 包含 Marquee | 是 | 可关闭 |
| 包含盒子 | 是 | 可关闭 |
| 缺少 3D 盒时使用封面 | 是 | 可关闭 |
| 包含实体介质 | 是 | 可关闭 |
| 移除上下黑边 | 否 | 可选 |
| 移除左右黑边 | 否 | 可选 |
| 旋转横向盒图 | 否 | 可选 |
| 覆盖已有 Miximage | 否 | 默认跳过已有文件 |
| 刮削后自动生成 | 否 | 默认关闭；失败不会影响已完成的资料刮削 |

当前已实现本地素材查找、截图必需规则、3D Box 与 Physical Media 素材支持、封面回退、截图适配、边框颜色取样、透明边缘裁剪、阴影、横向盒图旋转、原子 PNG 输出和来源隔离；画布采用透明背景，截图框、盒图、实体介质和 Marquee 的尺寸比例及 Marquee 动态缩放已按 ES-DE 的 Miximage 布局校准。设置界面、当前 ROM 目录离线批量生成、进度显示、取消和结果统计也已接入。相关布局与 Marquee 尺寸算法参考 ES-DE 的 MIT 授权实现，见 `licenses/ES-DE-MiximageGenerator-MIT.txt`。刮削完成后可选择自动生成（默认关闭）；自动生成失败不会影响刮削结果。ES-DE 实机验证仍待完成。

### 后续阶段

1. 在真实 ES-DE 环境中验证生成图像、ROM 子目录映射及 `downloaded_media/<system>/miximages/` 导出结果。
2. 持续回归自动化测试，特别关注来源隔离、缺失素材、同名 ROM 子目录、覆盖策略和刮削失败隔离。
3. 不得因 Miximage 生成或导出失败而中断或回滚已成功的资料刮削。

## English

### Goal

A Miximage is a composite image generated from a game's existing local artwork. GMM follows ES-DE's asset requirements and configuration concepts while retaining provider isolation, ROM-relative directory mapping, and safe file writes.

The first phase is fully offline. It does not scrape, make network requests, modify original assets, or borrow assets from another provider.

### Asset rules

- **Gameplay screenshot (required):** no Miximage is generated if a readable screenshot is unavailable.
- **Marquee (optional):** read from `marquees`, with compatibility lookup in `wheels`.
- **3D box (optional):** read from `3dboxes`.
- **2D cover (optional fallback):** read from `covers` when no 3D box is available and fallback is enabled.
- **Physical media (optional):** read from `physicalmedia`.
- Missing optional assets do not prevent generation. Assets are never copied or borrowed across providers.

### Output and paths

- Default output: PNG, 1280×960 (4:3).
- Supported resolutions: 640×480, 1280×960, and 1920×1440.
- Output is isolated under `GameData/<platform>/<provider>/miximages/`.
- ROM-relative subdirectories are preserved.
- The output filename uses the ROM basename without a media-category suffix.
- To preserve provider isolation, GMM stores output under `GameData/<platform>/<provider>/miximages/`.
- ES-DE expects `<mediaRoot>/<system>/miximages/`. Select the ES-DE `downloaded_media` root in GMM and enable export to copy each generated file to the matching system and ROM-relative path automatically. Manual copying of a provider's `miximages` directory contents is also supported.
- Files are written to a temporary sibling file and atomically replaced. Existing Miximages are skipped by default.

### Follow-up phases

1. Verify generated images, ROM-subdirectory mapping, and export into `downloaded_media/<system>/miximages/` in a real ES-DE environment.
2. Continue regression testing, especially provider isolation, missing assets, same-named ROMs in subdirectories, overwrite policy, and failure isolation from scraping.
3. Miximage generation or export failures must never interrupt or roll back successful metadata scraping.
