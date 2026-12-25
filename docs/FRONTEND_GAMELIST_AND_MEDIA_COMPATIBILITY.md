# 前端 Gamelist 与媒体兼容方案 / Frontend Gamelist and Media Compatibility

**项目 / Project：** Game Metadata Manager (GMM)  
**文档性质 / Document status：** 设计方案与后续开发参考（尚未实现） / Design proposal and future implementation reference (not implemented)

本文整理 GMM 面向非 ES-DE 前端的 `gamelist.xml` 与媒体存储兼容方案。它记录已讨论的设计方向，不代表当前版本已经支持这些功能。实际开发前仍需以目标前端的官方文档、对应版本源码和实测结果核对具体规则。

This document consolidates the proposed GMM design for supporting non-ES-DE frontends through `gamelist.xml` and media storage. It is a design proposal, not a description of implemented functionality. Before implementation, exact behavior must be verified against each target frontend's documentation, version-specific source code, and tests.

**快速导航 / Quick links:** [简体中文](#中文方案) · [English](#english)

---

## 中文方案

## 1. 目标与范围

GMM 当前以 ES-DE 的 gamelist 与媒体布局为默认工作方式。本方案的目标是在不破坏现有 ES-DE 用户体验和数据布局的前提下，让使用其他 EmulationStation 系列前端或兼容系统的用户，也能通过 GMM 管理游戏资料、媒体和 `gamelist.xml`。

建议将媒体存储抽象为两种模式，而不是为 Batocera、Recalbox、RetroPie、RetroBat 等分别建立互不相同的媒体存储模式：

1. **ES-DE 模式（默认）**：保持 GMM 当前采用的 ES-DE 独立媒体目录及同名文件组织方式。
2. **自定义模式**：由用户配置媒体目录、媒体文件后缀及 XML 媒体路径输出规则，以适配传统 EmulationStation 布局和不同前端的目录习惯。

这两种模式是 GMM 的存储策略，不是对所有前端兼容性的无条件保证。不同前端对 XML 字段、路径基准、媒体标签和扩展字段的支持仍需逐项核实。

### 1.1 设计原则

- 保持现有 ES-DE 模式的行为、路径和文件命名兼容，不因新增模式改变现有用户数据。
- 游戏基本资料使用统一内部模型，不因媒体存储模式或资料来源而重复维护。
- 媒体下载、媒体类别和资料来源逻辑与媒体存储策略分离。
- XML 中写入的媒体路径必须指向实际保存的文件。
- 保留 ROM 相对目录结构，正确区分根目录和不同子目录中的同名 ROM。
- 不把某个前端的私有标签或文件命名规则误认为所有前端的通用标准。
- 对已有 XML 和媒体文件采取保守处理，避免静默丢失用户数据。

## 2. Gamelist 基础资料字段

讨论中选定以下标签作为 GMM 的通用游戏基本资料字段：

| XML 标签 | 内部含义 | 需要规范化的内容 |
|---|---|---|
| `<game>` | 游戏条目容器 | 条目结构 |
| `<path>` | ROM 路径 | 相对于 ROM 根目录的路径及分隔符 |
| `<name>` | 游戏名称 | 文本 |
| `<desc>` | 游戏简介 | 文本、换行及转义 |
| `<developer>` | 开发商 | 文本 |
| `<publisher>` | 发行商 | 文本 |
| `<releasedate>` | 发行日期 | 日期格式及未知日期处理 |
| `<genre>` | 游戏类型 | 单值/多值表示及分隔方式 |
| `<players>` | 玩家人数 | 数字、范围或文本表达 |
| `<rating>` | 游戏评分 | 评分范围、精度及换算 |

这些标签可作为共同基础字段集合，但“标签名称相同”不等于所有前端对内容格式、取值范围和语义的要求完全相同。实现时应建立统一内部值，并针对有明确证据的前端要求执行必要的序列化转换。

基本资料输出不应与媒体存储模式绑定。两种媒体模式都使用同一套基本资料生成逻辑。

## 3. 两种媒体存储模式

### 3.1 模式 A：ES-DE 模式（默认）

保持当前 GMM 的 ES-DE 目录约定：

- 媒体位于独立的 `downloaded_media/<system>/<media-type>/` 目录树。
- 以 ROM 相对路径为基础组织媒体文件；ROM 位于子目录时，媒体目录中也保留对应的相对层级。
- 媒体文件使用与 ROM 对应的文件名，不添加传统模式的类别后缀。
- 媒体类型由目录名区分。
- 正常导出的 `gamelist.xml` 不依赖 `<image>`、`<video>` 等媒体路径标签，由 ES-DE 按其媒体规则查找文件。

示意：

```text
ES-DE/
├── ROMs/
│   └── arcade/
│       └── cps1/
│           └── captcomm.zip
└── downloaded_media/
    └── arcade/
        ├── covers/
        │   └── cps1/
        │       └── captcomm.png
        ├── screenshots/
        │   └── cps1/
        │       └── captcomm.png
        ├── titlescreens/
        │   └── cps1/
        │       └── captcomm.png
        └── videos/
            └── cps1/
                └── captcomm.mp4
```

具体媒体类别目录名称应遵循 GMM 已验证的 ES-DE 规则；不得仅凭示意目录推断所有 ES-DE 版本或系统都接受相同类别。

### 3.2 模式 B：自定义模式

用于希望将媒体保存在 ROM 目录附近，并通过 XML 媒体标签引用媒体文件的用户。

建议能力：

- 用户指定媒体根目录或各媒体类别的保存目录。
- 图片、视频、手册等媒体类别可以分别设置目录。
- 每种媒体类别可以单独设置文件名后缀。
- 后缀允许自定义，也允许为空。
- 以 ROM 文件名为基础生成媒体文件名。
- 可以选择媒体目录是否保留 ROM 子目录结构。
- GMM 根据最终文件路径生成对应 XML 媒体标签。
- XML 引用必须使用相对于目标 ROM 根目录或目标 gamelist 规则计算出的有效路径；具体基准需按目标前端验证。

示意：

```text
ROMs/
└── arcade/
    ├── captcomm.zip
    ├── images/
    │   ├── captcomm-image.png
    │   ├── captcomm-marquee.png
    │   └── captcomm-boxart.png
    └── videos/
        └── captcomm-video.mp4
```

对应 XML 示意：

```xml
<game>
    <path>./captcomm.zip</path>
    <name>Captain Commando</name>
    <image>./images/captcomm-image.png</image>
    <video>./videos/captcomm-video.mp4</video>
</game>
```

上例中的 `images`、`videos` 目录名及 `-image`、`-marquee`、`-boxart`、`-video` 后缀只是配置示例，不是所有前端的强制标准。ARRM 的价值参考在于它允许用户按媒体类别自定义目录和文件名后缀；GMM 不应把某一组默认后缀写死为通用规范。

## 4. 自定义模式配置项

建议将用户配置分为基础设置和高级设置，避免普通用户面对过多选项。

### 4.1 基础设置

- 媒体根目录或默认媒体目录。
- 常用媒体类别的目录。
- 各媒体类别的默认后缀。
- 是否在媒体目录中保留 ROM 子目录结构。

可以提供一套传统 ROM 目录媒体布局作为初始预设，但预设仅是方便用户开始配置，不代表对某个前端的完整认证。

### 4.2 高级设置

- 每种媒体类别独立设置保存目录。
- 每种媒体类别独立设置文件名后缀，允许空后缀。
- 允许不同媒体类别指向同一目录。
- 配置 XML 中各媒体类别对应的标签名称及是否输出。
- 配置相对路径的计算基准（仅在目标前端规则已经核实的情况下开放）。
- 预览最终文件名、文件路径和 XML 路径。

建议至少覆盖 GMM 实际管理的图片、视频、手册等类别；具体媒体类型和 XML 标签的对应关系应以目标前端验证结果为准。

## 5. 文件命名、目录与冲突处理

### 5.1 文件名生成

自定义模式建议采用以下概念规则：

`<ROM basename><configured suffix><extension>`

例如：

- ROM：`captcomm.zip`
- 图片后缀：`-image`
- 生成媒体：`captcomm-image.png`

后缀为空时生成 `captcomm.png`。扩展名由实际媒体文件类型决定，不应从用户输入的后缀推断。

### 5.2 同名 ROM 与子目录

GMM 已需要区分根目录和子目录中同名 ROM。自定义媒体模式必须延续这一能力：

- 默认优先保留 ROM 相对目录层级，避免不同子目录下的同名 ROM 产生文件覆盖。
- 如果用户选择将所有媒体平铺到同一目录，必须在写入前检测冲突。
- 不允许静默覆盖另一 ROM 的媒体文件。
- 冲突处理应提供可预测的结果；具体交互策略在 UI 设计阶段确定。

### 5.3 XML 路径一致性

- 媒体下载成功并确认最终文件路径后，才生成相应 XML 标签。
- XML 路径必须对应最终文件，而不是临时下载文件或推算出的不存在路径。
- 媒体文件不存在时，不应输出无效引用。
- 修改目录或后缀配置后，必须同步更新 XML 中的路径。
- 路径分隔符、相对路径基准和特殊字符转义应通过自动化测试验证。

## 6. XML 导入、未知标签与数据保护

GMM 应区分自己负责维护的通用字段、媒体字段和前端专有扩展字段。

建议：

1. 导入现有 gamelist 时，识别 GMM 支持的基本字段及媒体标签。
2. 对无法识别的 XML 标签采取保留策略，避免保存时静默删除前端扩展数据。
3. 对同名但语义或格式不同的字段，不应在未验证前自动改写。
4. 写回 XML 时只更新 GMM 明确负责的字段；未知字段的保留方式需要设计并测试。
5. 继续使用安全 XML 解析、临时文件写入和备份机制。
6. 对 `<folder>` 等非普通游戏条目结构，单独核实各前端支持情况，不应直接按普通 `<game>` 处理。

未知标签保留是建议的兼容能力，当前不能据此认定 GMM 已经完整支持任意 XML 扩展。

## 7. 资料来源与媒体存储解耦

媒体存储模式不应与刮削资料来源绑定。

- ScreenScraper、TheGamesDB、LaunchBox、ArcadeDB、GitHub Raw、SteamGridDB、Steam、GOG 等来源继续按 GMM 现有来源隔离规则工作。
- 选择某个资料来源，不应强制用户使用该来源专属的媒体目录布局。
- 媒体下载成功后，由统一媒体存储策略决定文件位置和命名。
- 每个来源仍应保持自己的 gamelist 与媒体工作区隔离；本方案不引入跨来源媒体复制或共享翻译结果。

## 8. 前端兼容策略

不为每个前端建立一套完全独立的刮削和媒体下载流程。建议以两种媒体存储模式为基础，再按经核实的前端差异配置 XML 输出行为。

第一批核对目标：

- 原版 EmulationStation
- RetroPie
- Batocera
- Recalbox
- RetroBat
- ES-DE

KNULLI、ROCKNIX、ArkOS、AmberELEC、RetroDECK 等衍生系统或整合环境，可在后续核对其实际使用的 EmulationStation 分支、版本和差异。不能仅因它们属于同一生态，就假定 XML 扩展和路径行为完全一致。

兼容性核对至少应记录：

| 核对项目 | 需要确认的内容 |
|---|---|
| 基本字段 | 标签支持、字段值格式、评分范围、日期格式 |
| 媒体标签 | 支持的标签名称及含义 |
| 路径规则 | 相对路径基准、绝对路径支持、子目录处理 |
| 文件命名 | 是否由 XML 指定，是否存在自动同名查找规则 |
| 媒体目录 | 默认目录、是否支持自定义目录 |
| 扩展字段 | 未知标签是否保留、前端是否会重写 gamelist |
| 运行时数据 | 游玩次数、最后游玩时间等字段是否由前端维护 |

## 9. 设置切换与既有文件迁移

切换 ES-DE 模式与自定义模式不能只修改设置值。需要考虑已有媒体文件和 XML 引用：

- 模式切换默认不自动移动或删除已有文件。
- 在迁移功能实现前，应明确提示用户：切换存储模式不会自动转换历史媒体布局。
- 后续迁移功能应先生成迁移计划，检查源文件、目标路径、重名冲突及磁盘空间。
- 迁移完成后再更新 XML，并保留失败回滚或恢复能力。
- 不应在没有用户明确操作的情况下删除旧媒体文件。

媒体迁移和配置导入/导出可安排在基础自定义模式完成后的后续阶段。

## 10. 自动化测试要求

至少建立以下测试：

1. ES-DE 模式输出与现有行为保持一致。
2. 自定义模式按媒体类别生成目录和文件名。
3. 每种媒体类别的后缀可独立设置，空后缀有效。
4. 不同媒体类别使用相同目录时，冲突检测正确。
5. 根目录和子目录中同名 ROM 不会错误覆盖媒体。
6. XML 中的媒体路径与最终文件路径一致。
7. 不存在的媒体文件不会产生无效 XML 引用。
8. 路径包含空格、Unicode 字符及特殊字符时可以正确读写。
9. 导入和保存时未知 XML 标签按设计保留。
10. 两种媒体模式切换时不会意外删除或移动文件。
11. 不同资料来源的 gamelist 和媒体仍保持隔离。
12. 失败写入不会破坏原 gamelist，备份与原子替换机制继续有效。

测试应使用临时 ROM 目录和模拟媒体文件，不依赖真实资料来源 API 或用户收藏目录。

## 11. 建议开发阶段

### 阶段 1：基础自定义模式

- 建立媒体存储配置模型。
- 提供媒体目录和后缀配置。
- 根据实际媒体路径生成 XML 标签。
- 保持 ES-DE 模式完全兼容。
- 完成基础路径、命名和 XML 自动化测试。

### 阶段 2：健壮性与兼容性

- 完善 ROM 子目录和同名文件冲突处理。
- 完善已有媒体识别。
- 核实第一批目标前端的 XML 字段及路径差异。
- 实现未知标签保留并补齐回归测试。

### 阶段 3：迁移与配置管理

- 实现模式切换辅助。
- 实现可预览、可验证的媒体迁移。
- 增加自定义配置导入和导出。
- 完成迁移失败恢复及回归测试。

## 12. 当前实现边界

截至本文编写时，GMM 当前架构文档记录的实现状态是：

- 当前默认媒体组织方式面向 ES-DE。
- 当前正常 gamelist 导出包含基本游戏资料及 GMM 标记，不输出媒体路径标签。
- 导入流程能够读取传统媒体标签以兼容既有 XML。
- 当前媒体文件按资料来源独立目录保存，普通媒体类别使用 ROM basename，不添加 `-image`、`-marquee`、`-video` 等类别后缀；Bezel 使用宽高比区分后缀。
- 本文所述自定义媒体存储模式、完整媒体 XML 输出配置、未知标签通用保留、媒体迁移等均属于后续设计，不应描述为当前已实现功能。

实现状态变化时，应同步更新本文档及 [ARCHITECTURE.md](ARCHITECTURE.md)。

## 13. 参考资料

正式实现前应优先核对目标前端的官方文档和对应版本源码：

- [ES-DE Documentation](https://gitlab.com/es-de/emulationstation-de/-/tree/master/USERGUIDE.md)
- [EmulationStation](https://github.com/RetroPie/EmulationStation)
- [Batocera Wiki](https://wiki.batocera.org/)
- [Recalbox Wiki](https://wiki.recalbox.com/)
- [RetroBat Documentation](https://www.retrobat.org/)
- [ARRM Wiki](https://www.jujuvincebros.fr/wiki/arrm/doku.php)

第三方工具的默认目录和后缀只能作为设计参考，不能替代目标前端本身的兼容性验证。

---

## English

## 1. Goal and scope

GMM currently uses ES-DE-compatible gamelist and media conventions by default. This proposal describes how GMM could support users of other EmulationStation-family frontends and systems without changing the existing ES-DE workflow or relocating existing user data.

The proposed design has two media storage modes rather than a separate storage mode for every frontend:

1. **ES-DE mode (default):** preserve GMM's current ES-DE-oriented independent media directory layout and ROM-matched filenames.
2. **Custom mode:** let users configure media directories, per-category filename suffixes, and XML media-path output rules for traditional EmulationStation layouts and other frontend conventions.

These are GMM storage strategies, not a blanket guarantee of compatibility with every frontend. XML fields, path bases, media tags, and extension behavior must still be verified for each target.

### 1.1 Design principles

- Preserve the current ES-DE mode's behavior, paths, and naming.
- Use one internal model for common game metadata.
- Separate scraping providers and media downloading from storage policy.
- Every media path written to XML must point to the actual stored file.
- Preserve ROM-relative subdirectories and distinguish duplicate ROM basenames.
- Do not treat one frontend's private tags or filename conventions as universal standards.
- Handle existing XML and media conservatively; never silently discard user data.

## 2. Common game metadata fields

The following tags are proposed as GMM's common metadata field set:

| XML tag | Meaning | Values requiring normalization |
|---|---|---|
| `<game>` | Game entry container | Entry structure |
| `<path>` | ROM path | ROM-root-relative path and separators |
| `<name>` | Game title | Text |
| `<desc>` | Description | Text, line breaks, escaping |
| `<developer>` | Developer | Text |
| `<publisher>` | Publisher | Text |
| `<releasedate>` | Release date | Date format and unknown-date handling |
| `<genre>` | Genre | Single/multiple values and separators |
| `<players>` | Player count | Numeric, range, or textual representation |
| `<rating>` | Rating | Scale, precision, and conversion |

This is a common baseline, not proof that every frontend uses identical value formats or semantics. GMM should maintain normalized internal values and serialize them according to verified frontend requirements.

Basic metadata output must be independent of the media storage mode.

## 3. The two media storage modes

### 3.1 Mode A: ES-DE mode (default)

Preserve GMM's current ES-DE-oriented conventions:

- Store media under an independent `downloaded_media/<system>/<media-type>/` directory tree.
- Use the ROM-relative path to organize media; mirror ROM subdirectory levels below the media category.
- Use ROM-matched filenames without traditional category suffixes.
- Identify media categories by directory names.
- Do not rely on `<image>`, `<video>`, or other media-path tags in normal gamelist export; ES-DE resolves media according to its own conventions.

Example:

```text
ES-DE/
├── ROMs/
│   └── arcade/
│       └── cps1/
│           └── captcomm.zip
└── downloaded_media/
    └── arcade/
        ├── covers/cps1/captcomm.png
        ├── screenshots/cps1/captcomm.png
        ├── titlescreens/cps1/captcomm.png
        └── videos/cps1/captcomm.mp4
```

Exact media category directory names must follow verified ES-DE rules; this illustration is not a claim that every ES-DE version or system uses every category.

### 3.2 Mode B: Custom mode

Custom mode is intended for users who store media near ROM directories and reference media through XML tags.

Proposed capabilities:

- Configure a media root or separate directories per media category.
- Configure filename suffixes independently for each media category.
- Allow custom suffixes and empty suffixes.
- Generate filenames from the ROM basename.
- Optionally mirror ROM-relative subdirectories within media directories.
- Generate XML media tags from the final stored paths.
- Calculate paths relative to the verified ROM root or gamelist path convention required by the target frontend.

Example layout:

```text
ROMs/
└── arcade/
    ├── captcomm.zip
    ├── images/
    │   ├── captcomm-image.png
    │   ├── captcomm-marquee.png
    │   └── captcomm-boxart.png
    └── videos/
        └── captcomm-video.mp4
```

Example XML:

```xml
<game>
    <path>./captcomm.zip</path>
    <name>Captain Commando</name>
    <image>./images/captcomm-image.png</image>
    <video>./videos/captcomm-video.mp4</video>
</game>
```

The directory names and suffixes in this example are configurable examples, not universal frontend requirements. ARRM is a useful design reference because it allows users to configure directories and filename suffixes per media category. GMM should not hard-code one set of suffixes as a universal standard.

## 4. Custom-mode settings

Use basic and advanced settings so ordinary users are not overwhelmed.

### 4.1 Basic settings

- Media root or default media directory.
- Directories for common media categories.
- Default suffixes for each category.
- Whether ROM subdirectory structure is mirrored.

A traditional ROM-directory layout may be offered as a starting preset, but a preset is not certification of full compatibility with a specific frontend.

### 4.2 Advanced settings

- Independent directory per media category.
- Independent suffix per media category, including an empty suffix.
- Allow multiple categories to share a directory.
- Configure the XML tag for each category and whether it is emitted.
- Configure the relative-path base only when the target frontend's rule has been verified.
- Preview the resulting filename, file path, and XML path.

The exact media categories and XML tag mappings must be verified against target frontends.

## 5. Filename, directory, and collision handling

### 5.1 Filename generation

The conceptual custom-mode rule is:

`<ROM basename><configured suffix><extension>`

For example, `captcomm.zip` with the `-image` suffix becomes `captcomm-image.png`. An empty suffix produces `captcomm.png`. The extension comes from the actual media file type and must not be inferred from the suffix.

### 5.2 Duplicate ROM basenames and subdirectories

- Preserve ROM-relative subdirectories by default to prevent collisions between ROMs with the same basename.
- If the user chooses a flat media directory, detect collisions before writing.
- Never silently overwrite another ROM's media.
- Define predictable collision handling during UI design.

### 5.3 XML path consistency

- Emit a media tag only after the download succeeds and the final file path is known.
- XML must reference the final file, not a temporary download or a guessed path.
- Do not emit references to missing files.
- Directory or suffix changes must be reflected in XML.
- Test separators, relative path bases, and special-character escaping.

## 6. XML import, unknown tags, and data protection

GMM should distinguish common metadata fields, media fields, and frontend-specific extension fields.

Proposed behavior:

1. Read supported metadata and media tags when importing an existing gamelist.
2. Preserve unrecognized XML elements rather than silently deleting frontend-specific data.
3. Do not rewrite fields with potentially different semantics or formats before verification.
4. Update only fields explicitly owned by GMM; design and test how unknown elements are preserved.
5. Retain secure XML parsing, temporary-file writes, and backups.
6. Verify structures such as `<folder>` separately; do not automatically treat them as ordinary `<game>` entries.

Unknown-tag preservation is a proposed capability, not a claim that current GMM fully preserves arbitrary XML extensions.

## 7. Decouple providers from media storage

Media storage mode must not be tied to the scraping provider.

- Existing provider isolation remains in place for ScreenScraper, TheGamesDB, LaunchBox, ArcadeDB, GitHub Raw, SteamGridDB, Steam, GOG, and other enabled sources.
- Selecting a provider must not force a provider-specific media layout.
- The shared storage policy determines the final path and filename after a media download.
- Each provider retains its own gamelist and media workspace. This proposal does not introduce cross-provider media copying or shared translation results.

## 8. Frontend compatibility strategy

Do not create separate scraping and media-download pipelines for every frontend. Use the two storage modes as the base, then configure XML output according to verified frontend differences.

First verification targets:

- Original EmulationStation
- RetroPie
- Batocera
- Recalbox
- RetroBat
- ES-DE

Derived systems and environments such as KNULLI, ROCKNIX, ArkOS, AmberELEC, and RetroDECK can be checked later against their actual EmulationStation fork, version, and differences. Membership in the same ecosystem does not prove identical XML extensions or path behavior.

For each target, verify common fields, media tags, path rules, filename conventions, media directories, unknown-tag handling, and runtime-owned fields such as play count and last-played time.

## 9. Switching modes and migrating existing files

Switching modes must not merely change a setting while leaving XML and media references inconsistent.

- Do not automatically move or delete existing files when changing modes.
- Until migration is implemented, clearly state that changing the mode does not convert historical media layouts.
- A future migration tool should preview source files, target paths, collisions, and required disk space.
- Update XML only after migration succeeds, with rollback or recovery for failures.
- Never delete old media without an explicit user action.

Migration and configuration import/export can follow completion of the basic custom mode.

## 10. Automated test requirements

At minimum, test:

1. ES-DE output remains compatible with current behavior.
2. Custom mode generates configured directories and filenames.
3. Per-category suffixes work independently, including empty suffixes.
4. Collision detection works when categories share a directory.
5. Duplicate ROM basenames in root and nested directories do not overwrite one another.
6. XML media paths match final file paths.
7. Missing media files do not produce invalid XML references.
8. Paths containing spaces, Unicode, and special characters round-trip correctly.
9. Unknown XML elements are preserved according to the designed policy.
10. Switching modes does not unexpectedly move or delete files.
11. Provider gamelists and media remain isolated.
12. Failed writes do not corrupt the original gamelist; backup and atomic replacement remain effective.

Use temporary ROM directories and simulated media files. Tests must not depend on live provider APIs or user libraries.

## 11. Suggested implementation phases

### Phase 1: Basic custom mode

- Add the media storage configuration model.
- Add directory and suffix settings.
- Generate XML tags from actual media paths.
- Preserve ES-DE behavior.
- Add basic path, filename, and XML tests.

### Phase 2: Robustness and compatibility

- Complete subdirectory and duplicate-name handling.
- Improve existing-media detection.
- Verify XML and path differences for the first target frontends.
- Implement unknown-tag preservation and regression tests.

### Phase 3: Migration and configuration management

- Add mode-switching assistance.
- Add previewable and verifiable media migration.
- Add custom configuration import/export.
- Test migration recovery and regression scenarios.

## 12. Current implementation boundary

At the time of writing, GMM's architecture documentation records the following implementation state:

- The current default media layout targets ES-DE.
- Normal gamelist export writes basic game metadata and the GMM marker, but does not emit media-path tags.
- The import path can read legacy media tags for compatibility.
- Media is stored in provider-specific directories. Ordinary media categories use the ROM basename without suffixes such as `-image`, `-marquee`, or `-video`; Bezel files use aspect-ratio-specific suffixes.
- The custom media mode, configurable media XML output, general unknown-tag preservation, and media migration described here are future proposals, not implemented features.

When implementation changes, update this document and [ARCHITECTURE.md](ARCHITECTURE.md).

## 13. References

Before implementation, prioritize official documentation and version-specific source code:

- [ES-DE Documentation](https://gitlab.com/es-de/emulationstation-de/-/tree/master/USERGUIDE.md)
- [EmulationStation](https://github.com/RetroPie/EmulationStation)
- [Batocera Wiki](https://wiki.batocera.org/)
- [Recalbox Wiki](https://wiki.recalbox.com/)
- [RetroBat Documentation](https://www.retrobat.org/)
- [ARRM Wiki](https://www.jujuvincebros.fr/wiki/arrm/doku.php)

Defaults from third-party tools are design references only; they do not replace compatibility verification against the target frontend.
