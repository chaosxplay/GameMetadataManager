# Game Metadata Manager (GMM)

**Game Metadata Manager (GMM)** is a free, open-source, portable Windows application for managing video game ROM metadata and media. It retrieves game information from supported metadata providers, manages provider-specific artwork, and maintains game lists for ES-DE.

<escape>**Current release: v1.5.0**</escape>

- **Download:** [Windows x64 portable package](https://github.com/chaosxplay/GameMetadataManager/releases/download/v1.5.0/GameMetadataManager-win-x64.zip)
- **All releases:** https://github.com/chaosxplay/GameMetadataManager/releases
- **License:** GNU GPL-3.0

## 简体中文

GMM 是一款面向 Windows x64 的免费开源便携式游戏资料管理软件，用于扫描 ROM、获取和管理游戏资料及媒体，并维护 ES-DE 使用的 `gamelist.xml`。

**当前版本：v1.5.0**

### 主界面

软件包含六个页面：

1. **资料刮削**：选择 ROM 目录、游戏平台和资料来源，执行单个或批量刮削；需要人工确认时使用模糊搜索。
2. **资料编辑**：查看、编辑当前资料来源的游戏资料并保存游戏列表。
3. **资料翻译**：应用本地游戏名称数据，或翻译游戏简介。
4. **来源设置**：配置各资料来源及其凭据。
5. **其他设置**：配置界面语言和全局网络选项。
6. **关于**：查看软件版本、许可和致谢信息。

### 资料存储

ScreenScraper 是主资料来源。主游戏列表和标准媒体保存在 `GameData/<platform>/`；ScreenScraper 扩展媒体及其他资料来源的数据保存在各自的 `Extras/<Provider>/` 工作区。不同来源的数据保持独立，只有用户明确执行融合操作时才更新主资料。

### 下载与升级

1. 下载上方的 Windows x64 ZIP。
2. 解压到合适目录。
3. 运行 `GMM.exe`。

发行包为 self-contained 便携版，包含所需 .NET 运行时，无需单独安装 .NET Runtime。

升级前请退出 GMM，并备份 `conf`、`GameData` 和个人自定义文件。**v1.5.0 不会自动兼容或迁移 v1.4.0 及更早版本的媒体目录结构**；旧版 `GameData` 应单独备份保留。

### 发行包验证

发行包提供 SHA-256 校验文件和 Sigstore keyless 签名证明。Sigstore 用于验证发行包完整性及 GitHub Actions 工作流身份，不等同于 Windows Authenticode 签名，也不代表 Windows SmartScreen 发布者信誉。

验证方法见[代码签名与发行包验证政策](docs/CODE_SIGNING_POLICY.md)。

### 项目文档

- [项目状态](docs/PROJECT_STATUS.md)
- [开发指南](docs/DEVELOPMENT.md)
- [开发路线图](docs/ROADMAP.md)
- [软件架构](docs/ARCHITECTURE.md)
- [主资料与媒体目录设计](docs/V1.5.0_MAIN_METADATA_DESIGN.md)
- [Miximage 生成器](docs/MIXIMAGE_GENERATOR.md)
- [自动化测试指南](docs/TESTING.md)
- [前端 Gamelist 与媒体兼容方案](docs/FRONTEND_GAMELIST_AND_MEDIA_COMPATIBILITY.md)
- [平台映射](docs/PLATFORM_MAPPING.md)
- [隐私政策](docs/PRIVACY.md)
- [本地化](docs/LOCALIZATION.md)
- [代码签名政策](docs/CODE_SIGNING_POLICY.md)

## English

GMM is a free, open-source, portable Windows x64 application for scanning ROM collections, retrieving and managing game metadata and artwork, and maintaining ES-DE-compatible `gamelist.xml` files.

**Current release: v1.5.0**

### Main sections

The application has six sections:

1. **Metadata Scraping** — Select a ROM directory, platform, and metadata provider; run single-game or batch scraping, or use Fuzzy Search when manual matching is needed.
2. **Metadata Editor** — Review and edit game metadata for the selected provider and save its game list.
3. **Metadata Translation** — Apply local game-title data or translate game descriptions.
4. **Source Settings** — Configure metadata providers and their credentials.
5. **Settings** — Configure the interface language and global network options.
6. **About** — View version, license, and acknowledgements.

### Data storage

ScreenScraper is the main metadata provider. The main game list and standard media are stored under `GameData/<platform>/`. ScreenScraper extra media and data from other providers are kept in their respective `Extras/<Provider>/` workspaces. Provider data remains isolated unless the user explicitly integrates selected content into the main dataset.

### Download and upgrade

1. Download the Windows x64 ZIP package.
2. Extract it to a suitable directory.
3. Run `GMM.exe`.

The package is self-contained and includes the required .NET runtime.

Before upgrading, exit GMM and back up `conf`, `GameData`, and personal custom files. **v1.5.0 does not automatically support or migrate the v1.4.0-and-earlier media directory layout**; keep the old `GameData` separately.

### Package verification

The release includes a SHA-256 checksum file and a Sigstore keyless signing bundle. Sigstore verifies archive integrity and GitHub Actions workflow identity. It is not Windows Authenticode signing and does not establish Windows SmartScreen publisher reputation.

See the [Code Signing and Release Verification Policy](docs/CODE_SIGNING_POLICY.md).

### Project documentation

- [Project Status](docs/PROJECT_STATUS.md)
- [Development Guide](docs/DEVELOPMENT.md)
- [Roadmap](docs/ROADMAP.md)
- [Architecture](docs/ARCHITECTURE.md)
- [Main Metadata and Media Layout](docs/V1.5.0_MAIN_METADATA_DESIGN.md)
- [Miximage Generator](docs/MIXIMAGE_GENERATOR.md)
- [Automated Testing Guide](docs/TESTING.md)
- [Frontend Gamelist and Media Compatibility](docs/FRONTEND_GAMELIST_AND_MEDIA_COMPATIBILITY.md)
- [Platform Mapping](docs/PLATFORM_MAPPING.md)
- [Privacy Policy](docs/PRIVACY.md)
- [Localization](docs/LOCALIZATION.md)
- [Code Signing Policy](docs/CODE_SIGNING_POLICY.md)

**Repository:** https://github.com/chaosxplay/GameMetadataManager  
**License:** GNU GPL-3.0
