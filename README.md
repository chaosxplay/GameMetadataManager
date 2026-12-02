# Game Metadata Manager

**游戏资料管理器** — A standalone Windows application for scraping and managing video game metadata and media from multiple sources.

## Project goals

- Scan ROM folders and identify platforms and games.
- Match games using file hashes, names, and platform information.
- Retrieve game metadata and media directly from supported source APIs.
- Keep each metadata source's records and media separate.
- Generate ES-DE-compatible `gamelist.xml` files and media folders.
- Support incremental media downloads by source, game, and media category.

## Technology

- C# / .NET 8
- Windows Forms
- Windows x64

This project is independent of Skyscraper and will implement its own API clients, matching pipeline, media management, and ES-DE export.

## Terminology

| English | Chinese |
|---|---|
| Game Metadata | 游戏资料 |
| Metadata Management | 游戏资料管理 |
| Metadata Source | 资料来源 |
| Metadata Editor | 游戏资料编辑器 |
| Fetch Metadata | 获取资料 |
| Update Metadata | 更新资料 |

## Initial development status

The application currently includes ROM scanning, editable game metadata, JSON and ES-DE XML import/export, context actions, local settings, and Windows DPAPI-protected API credentials. Source API clients, matching workflows, and media downloading are being added incrementally.

## ScreenScraper integration requirements

ScreenScraper's official WebAPI documentation states that its API may be integrated into applications that are free and distributed; other distribution models require prior authorization from ScreenScraper. Developers must contact ScreenScraper through its forum to obtain application developer credentials. API requests use HTTPS GET endpoints and support JSON or XML responses. The service enforces per-user request quotas and concurrency limits, so GMM will throttle requests and handle quota responses rather than launching unrestricted parallel scraping.

Configure the following credential fields in **资料来源 → 来源与网络设置**:

- `ScreenScraper.UserName`
- `ScreenScraper.UserPassword`
- `ScreenScraper.DeveloperId`
- `ScreenScraper.DeveloperPassword`

Credentials are protected with Windows DPAPI in the current Windows user profile. Do not share the generated settings file as a way to transfer credentials to another Windows account.

## Build

Open `GameMetadataManager.sln` with Visual Studio 2022 (with the .NET desktop development workload), or run:

```powershell
dotnet build GameMetadataManager.sln -c Release
```

