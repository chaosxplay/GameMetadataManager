# Game Metadata Manager (GMM)

**简体中文** | [English](#english)

---

# 简体中文

**游戏资料管理器（Game Metadata Manager，简称 GMM）** 是一款面向 Windows x64 的免费开源桌面应用，帮助复古游戏玩家扫描和识别 ROM、获取及整理游戏资料与媒体，并维护兼容 ES-DE 的游戏列表。项目注重易用性、透明开发和用户隐私。

- **当前版本：** [v0.2.0](https://github.com/chaosxplay/GameMetadataManager/releases/tag/v0.2.0)
- **运行平台：** Windows x64
- **开发技术：** C# / .NET 8 / Windows Forms
- **开源协议：** [GPL-3.0](LICENSE)
- **当前已接入资料源：** ScreenScraper

## 下载

前往 [GitHub Releases](https://github.com/chaosxplay/GameMetadataManager/releases) 下载最新 Windows x64 压缩包。GMM 为便携式应用，无需安装；解压后运行根目录中的 `GMM.exe` 即可。

## 功能特性

- **ROM 扫描与识别：** 扫描游戏目录，自动识别或手动指定游戏平台；支持单个游戏和批量处理。
- **游戏资料刮削：** 通过 ScreenScraper 查询游戏资料，使用 CRC32、MD5、SHA-1 等哈希进行匹配；哈希无结果时可按 ROM 文件名搜索，并由用户确认候选游戏。
- **媒体下载与管理：** 下载封面、截图、标题画面、Logo、视频、Fanart 和 PDF 手册；支持单个或批量下载、跳过已有文件、覆盖和取消任务。
- **ES-DE 游戏列表：** 查看、编辑和保存 `gamelist.xml`，管理游戏资料及媒体路径。
- **中文化：** 使用 RomNameCN 数据匹配中文游戏名称，并可通过用户自己的 Gemini API Key 翻译游戏简介。
- **网络与安全：** 支持 HTTP、HTTPS 和 SOCKS5 代理；用户凭据使用 Windows DPAPI 保护；提供运行日志和 XML 保存前备份。

> **资料源状态：** 当前版本已完成 ScreenScraper 的账号配置、资料查询和媒体下载接入。其他资料源尚未在当前版本中提供，后续将逐步扩展。实际查询和下载能力取决于 ScreenScraper 服务状态、账号权限及 API 配额。

## 使用流程

主界面采用左侧导航和底部运行日志布局，包含 **游戏刮削、游戏列表、中文化、资料来源、网络设置** 五个页面。

1. 在 **游戏刮削** 页面选择 ROM 目录，识别或指定游戏平台，然后查询单个或多个游戏。
2. 匹配成功后，选择需要的媒体类别并下载游戏图片、视频或手册。
3. 在 **游戏列表** 页面检查和编辑游戏资料，并保存为 ES-DE 使用的 `gamelist.xml`。
4. 在 **中文化** 页面应用 RomNameCN 中文名称，或配置 Gemini API Key 翻译游戏简介。
5. 在 **资料来源** 页面配置 ScreenScraper 个人账号，在 **网络设置** 页面配置网络代理。

正在执行的刮削、下载或翻译任务可以取消；已经完成的结果会保留。

## ScreenScraper 配置

在 **资料来源 → 账号与凭据设置** 中填写个人 ScreenScraper 用户名和密码：

- `ScreenScraper.UserName`
- `ScreenScraper.UserPassword`

GMM 会下载 ScreenScraper 系统目录并自动解析对应的平台 ID，不要求用户自行维护平台 ID 对照表。查询会优先使用 ROM 哈希；没有匹配结果时，再使用清理后的 ROM 文件名搜索，并让用户确认候选结果。批量查询按账号配额控制请求节奏，避免不受限制的并发请求。

ScreenScraper 的应用开发者 ID 和密码用于标识 GMM 应用本身，不是个人账号凭据。正式构建可通过 GitHub Actions Secrets 提供以下配置：

- `GMM_SCREENSCRAPER_DEVELOPER_ID`
- `GMM_SCREENSCRAPER_DEVELOPER_PASSWORD`

维护者可在仓库 **Settings → Secrets and variables → Actions** 中配置这些值。请勿将凭据提交到源代码。需要注意，嵌入桌面程序的开发者凭据仍有可能被有意分析程序的用户提取；构建时注入可以避免将其直接放在公开源码中，但不能替代服务器端凭据代理服务。

个人账号凭据使用 Windows DPAPI 加密，并绑定当前 Windows 用户配置文件。不要通过复制设置文件的方式，将凭据转移给其他 Windows 用户。

## 网络代理

在左侧导航打开 **网络设置**，可选择直连、HTTP、HTTPS 或 SOCKS5 代理。代理服务器地址和端口分别填写，也可填写用户名和密码。代理密码使用 Windows DPAPI 保护，不会以明文写入设置 JSON。相同代理配置用于 ScreenScraper 账号测试、系统目录下载、资料查询和媒体下载。

## 中文化与 RomNameCN

中文化页面支持选择或指定游戏平台，以便选择对应的 RomNameCN 平台数据并执行 Gemini 简介翻译。首次使用时，GMM 可从上游 RomNameCN 仓库下载支持的平台 CSV 数据；也可以手动更新本地数据。

中文化处理先尝试匹配本地中文名称，再按顺序翻译尚未中文化的游戏简介。翻译需要用户自行提供 Gemini API Key 和模型名称；API Key 使用 Windows DPAPI 保存。翻译结果在保存到当前 `gamelist.xml` 前保留在内存中。保存时仅更新游戏名称和简介，保留原有媒体路径及其他资料。

## 数据目录

GMM 将工作数据保存在顶层 `GMM.exe` 所在目录：

```text
GMM/
├── GMM.exe
├── App/
│   └── GameMetadataManager.exe
├── conf/
│   ├── gui-settings.json
│   └── Logs/
├── GameData/
│   └── <platform>/
│       ├── covers/
│       ├── screenshots/
│       ├── titlescreens/
│       ├── wheels/
│       ├── marquees/
│       ├── fanart/
│       ├── videos/
│       ├── manuals/
│       └── gamelist.xml
└── RomNameCN/
    └── <platform>.csv
```

- `conf/gui-settings.json` 保存应用设置和经过 DPAPI 保护的凭据；运行日志保存在 `conf/Logs/`。
- `GameData/` 是默认媒体输出目录，资料和媒体按平台分类。
- `RomNameCN/` 保存本地 ROM 中文名称对照表。CSV 使用 UTF-8 编码并包含表头，例如 `rom,chinese_name`。

## 隐私

GMM 不包含广告、分析或遥测功能。ScreenScraper、Gemini 和 RomNameCN 的网络请求由用户操作触发。个人凭据和代理密码在本机使用 Windows DPAPI 保护。

详情请参阅 [隐私政策](docs/PRIVACY.md)。

## 构建

使用安装了 .NET 桌面开发工作负载的 Visual Studio 2022 打开 `GameMetadataManager.sln`，或执行：

```powershell
dotnet build GameMetadataManager.sln -c Release
```

Windows x64 发布包由 GitHub Actions 自动构建。项目使用 C#、.NET 8 和 Windows Forms。

## 卸载

GMM 以便携式 ZIP 压缩包分发，不使用系统级安装程序。退出程序后，删除解压目录即可卸载。删除前请备份希望保留的游戏资料、媒体和配置。

## 代码签名状态

GMM 已提交 SignPath Foundation 免费开源代码签名服务申请，**目前尚未获批，也尚未启用 SignPath 签名**。在获得批准并完成签名集成之前，请勿将当前发布版本描述为 SignPath 签名版本。

项目的签名角色、发布控制和签名范围说明见 [代码签名政策](docs/CODE_SIGNING_POLICY.md)。

## 许可证

GMM 使用 **GNU General Public License v3.0（GPL-3.0）** 发布。详见 [LICENSE](LICENSE)。

---

# English

**Game Metadata Manager (GMM)** is a free and open-source Windows x64 desktop application for retro gaming enthusiasts. It helps users scan and identify ROMs, retrieve and organize game metadata and media, and maintain game lists compatible with ES-DE. The project focuses on usability, transparent development, and user privacy.

- **Current version:** [v0.2.0](https://github.com/chaosxplay/GameMetadataManager/releases/tag/v0.2.0)
- **Platform:** Windows x64
- **Technology:** C# / .NET 8 / Windows Forms
- **License:** [GPL-3.0](LICENSE)
- **Currently integrated metadata source:** ScreenScraper

## Download

Visit [GitHub Releases](https://github.com/chaosxplay/GameMetadataManager/releases) to download the latest Windows x64 package. GMM is portable and does not require installation. Extract the ZIP archive and run `GMM.exe` from the package root.

## Features

- **ROM scanning and identification:** Scan ROM directories and identify platforms automatically or select them manually. Supports individual and batch processing.
- **Metadata scraping:** Retrieve game information from ScreenScraper. Match games using CRC32, MD5, and SHA-1 hashes; if no hash match is found, search by ROM filename and let the user choose the correct candidate.
- **Media downloading and management:** Download box art, screenshots, title screens, logos, videos, fan art, and PDF manuals. Supports individual or batch downloads, skipping existing files, overwriting, and cancellation.
- **ES-DE game lists:** View, edit, and save `gamelist.xml` files, including game information and media paths.
- **Localization:** Match Chinese game titles using RomNameCN datasets and translate game descriptions with the user's own Gemini API key.
- **Networking and security:** Supports HTTP, HTTPS, and SOCKS5 proxies. User credentials are protected with Windows DPAPI. Includes runtime logs and automatic backups before saving XML files.

> **Metadata source status:** ScreenScraper account configuration, metadata lookup, and media downloading are integrated in the current release. Other metadata providers are not yet available and may be added in future versions. Actual availability depends on ScreenScraper service status, account permissions, and API quotas.

## Workflow

The main window uses a left-side navigation panel and a runtime log area at the bottom. It contains five sections: **Game Scraping, Game List, Localization, Metadata Sources, and Network Settings**.

1. In **Game Scraping**, select a ROM directory, identify or specify the platform, and look up one or multiple games.
2. After a match is found, select media categories and download artwork, videos, or manuals.
3. In **Game List**, review and edit metadata, then save an ES-DE-compatible `gamelist.xml`.
4. In **Localization**, apply Chinese titles from RomNameCN or configure a Gemini API key to translate game descriptions.
5. Configure your ScreenScraper account in **Metadata Sources** and your proxy in **Network Settings**.

Scraping, downloading, and translation tasks can be cancelled. Results completed before cancellation are retained.

## ScreenScraper configuration

Enter your personal ScreenScraper username and password under **Metadata Sources → Account and Credentials**:

- `ScreenScraper.UserName`
- `ScreenScraper.UserPassword`

GMM downloads the ScreenScraper system catalogue and resolves platform IDs automatically, so users do not need to maintain their own platform-ID mapping table. Lookups use ROM hashes first. If no hash match is found, GMM searches using a normalized ROM filename and asks the user to confirm the candidate. Batch lookups are paced according to account quotas rather than sent as unrestricted parallel requests.

The ScreenScraper application developer ID and password identify GMM itself; they are not the user's personal account credentials. Official builds can receive these values through GitHub Actions Secrets:

- `GMM_SCREENSCRAPER_DEVELOPER_ID`
- `GMM_SCREENSCRAPER_DEVELOPER_PASSWORD`

Maintainers can configure these values under the repository's **Settings → Secrets and variables → Actions**. Never commit credentials to source code. Please note that developer credentials embedded in a distributed desktop application may still be extracted by a determined user. Injecting them at build time keeps them out of the public source repository, but does not provide the confidentiality of a server-side credential relay.

Personal account credentials are encrypted with Windows DPAPI and bound to the current Windows user profile. Do not copy the settings file to transfer credentials to another Windows account.

## Network proxy

Open **Network Settings** in the left navigation to configure a direct connection or an HTTP, HTTPS, or SOCKS5 proxy. Enter the proxy address and port separately, with optional username and password. Proxy passwords are protected with Windows DPAPI and are not stored in plaintext in the settings JSON. The same proxy configuration is used for ScreenScraper account tests, system catalogue downloads, metadata lookups, and media downloads.

## Localization and RomNameCN

The Localization section lets users select or specify a platform so GMM can choose the matching RomNameCN dataset and perform Gemini description translation. On first use, GMM can download supported platform CSV datasets from the upstream RomNameCN repository. Local datasets can also be refreshed manually.

Localization first attempts to match Chinese titles locally, then translates game descriptions that are not yet in Chinese, sequentially. Translation requires the user's own Gemini API key and model name; the API key is protected with Windows DPAPI. Translation results remain in memory until saved to the active `gamelist.xml`. Saving localization changes updates only game names and descriptions while preserving existing media paths and other metadata.

## Data directories

GMM stores its working data beside the top-level `GMM.exe`:

```text
GMM/
├── GMM.exe
├── App/
│   └── GameMetadataManager.exe
├── conf/
│   ├── gui-settings.json
│   └── Logs/
├── GameData/
│   └── <platform>/
│       ├── covers/
│       ├── screenshots/
│       ├── titlescreens/
│       ├── wheels/
│       ├── marquees/
│       ├── fanart/
│       ├── videos/
│       ├── manuals/
│       └── gamelist.xml
└── RomNameCN/
    └── <platform>.csv
```

- `conf/gui-settings.json` stores application settings and DPAPI-protected credentials. Runtime logs are stored in `conf/Logs/`.
- `GameData/` is the default media output directory. Metadata and media are organized by platform.
- `RomNameCN/` stores local ROM title translations. CSV files use UTF-8 encoding and include a header row, for example `rom,chinese_name`.

## Privacy

GMM contains no advertising, analytics, or telemetry. Network requests to ScreenScraper, Gemini, and RomNameCN are initiated by user actions. Personal credentials and proxy passwords are protected locally using Windows DPAPI.

See the [Privacy Policy](docs/PRIVACY.md) for details.

## Build

Open `GameMetadataManager.sln` in Visual Studio 2022 with the .NET desktop development workload installed, or run:

```powershell
dotnet build GameMetadataManager.sln -c Release
```

Windows x64 release packages are built automatically using GitHub Actions. The project is developed with C#, .NET 8, and Windows Forms.

## Uninstall

GMM is distributed as a portable ZIP package and does not use a system-wide installer. To uninstall it, close the application and delete the extracted folder. Back up any game data, media, or configuration you want to keep before deleting it.

## Code signing status

GMM has submitted an application to the SignPath Foundation for free open-source code signing. **The application has not yet been approved, and SignPath signing is not currently enabled.** Current releases must not be described as SignPath-signed until approval is granted and signing has been integrated.

See the [Code Signing Policy](docs/CODE_SIGNING_POLICY.md) for signing roles, release controls, and scope.

## License

GMM is distributed under the **GNU General Public License v3.0 (GPL-3.0)**. See [LICENSE](LICENSE) for the full license text.
