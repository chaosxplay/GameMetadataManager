# GMM Miximage Generator

**Status:** Miximage generation, settings UI, selected-game workflow, opt-in post-scrape generation, 3D Box / Physical Media assets, and real ES-DE verification completed. GMM v1.4.0 is in release preparation.

## 中文说明

### 目标

Miximage 是由游戏现有本地媒体合成的一张展示图。GMM 参考 ES-DE 的素材规则和生成选项，但保留 GMM 自身的资料来源隔离、ROM 子目录映射和安全文件写入机制。

第一阶段不调用网络、不重新刮削，也不修改来源原始素材。合成器只读取一个指定资料来源目录中的媒体。

### 素材规则

- **游戏截图（必需）**：没有可读取的游戏截图时，不生成 Miximage。
- **Wheels（可选）**：只从 `wheels` 目录读取，不再读取 `marquees`。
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
- GMM 不提供向 ES-DE `downloaded_media` 自动导出或复制的功能。生成结果只保留在当前资料来源自己的 `GameData/<platform>/<provider>/miximages/` 目录。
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
| 包含 Wheels | 是 | 可关闭 |
| 包含盒子 | 是 | 可关闭 |
| 缺少 3D 盒时使用封面 | 是 | 可关闭 |
| 包含实体介质 | 是 | 可关闭 |
| 移除上下黑边 | 否 | 可选 |
| 移除左右黑边 | 否 | 可选 |
| 旋转横向盒图 | 否 | 可选 |
| 覆盖已有 Miximage | 否 | 默认跳过已有文件 |
| 刮削后自动生成 | 否 | 默认关闭；失败不会影响已完成的资料刮削 |

当前已实现本地素材查找、截图必需规则、3D Box 与 Physical Media 素材支持、封面回退、截图适配、边框颜色取样、透明边缘裁剪、阴影、横向盒图旋转、原子 PNG 输出和来源隔离；画布采用透明背景，截图框、盒图、实体介质和 Wheels 的尺寸比例及 Wheels 动态缩放已按 ES-DE 的 Miximage 布局校准。设置界面、勾选游戏的离线批量生成、进度显示、取消和结果统计也已接入。手动生成只处理游戏列表中勾选的游戏；刮削后自动生成仍只处理本次刮削的游戏。相关布局与 Wheels 尺寸算法参考 ES-DE 的 MIT 授权实现，见 `licenses/ES-DE-MiximageGenerator-MIT.txt`。刮削完成后可选择自动生成（默认关闭）；自动生成失败不会影响刮削结果。用户已完成 ES-DE 实机验证，反馈显示正常、没有发现问题。

### 发布前最终检查

1. 执行完整自动化测试，重点覆盖来源隔离、缺失素材、同名 ROM 子目录、覆盖策略和刮削失败隔离。
2. 执行 Windows x64 Release 构建，检查 ZIP 内容、SHA-256 和 Sigstore 签名流程。
3. 用户已完成 ES-DE 实机验证；自动化测试不能替代用户设备上的实际显示体验，但本次实机验收已反馈通过。
4. GMM 不提供 `downloaded_media` 自动导出；不得在代码、设置或文档中重新引入该功能。

## English

### Goal

A Miximage is a composite image generated from a game's existing local artwork. GMM follows ES-DE's asset requirements and configuration concepts while retaining provider isolation, ROM-relative directory mapping, and safe file writes.

The first phase is fully offline. It does not scrape, make network requests, modify original assets, or borrow assets from another provider.

### Asset rules

- **Gameplay screenshot (required):** no Miximage is generated if a readable screenshot is unavailable.
- **Wheels (optional):** read only from `wheels`; the `marquees` directory is not used.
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
- GMM does not export or copy Miximages automatically to ES-DE's `downloaded_media` directory. Generated files remain only in the current provider's isolated `GameData/<platform>/<provider>/miximages/` directory.
- Files are written to a temporary sibling file and atomically replaced. Existing Miximages are skipped by default.

### Final release checks

1. Run the full automated test suite, focusing on provider isolation, missing assets, same-named ROMs in subdirectories, overwrite policy, and failure isolation from scraping.
2. Run the Windows x64 Release build and validate ZIP contents, SHA-256, and the Sigstore signing workflow.
3. The user has completed real ES-DE verification and reported no display or compatibility issues. Automated tests do not replace hands-on frontend validation, but this release's ES-DE acceptance has been reported as successful.
4. GMM does not automatically export Miximages to `downloaded_media`; do not reintroduce this feature in code, settings, or documentation.
