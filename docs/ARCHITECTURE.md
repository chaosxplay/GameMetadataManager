# GMM Architecture

**Current baseline:** v1.0.0

GMM consists of a separately compiled launcher and a .NET 8 Windows Forms application.

## Runtime flow

    GMM.exe -> App/GameMetadataManager.exe -> Program.cs -> MainForm.cs

MainForm is the main UI and workflow orchestrator. Provider clients and shared services are separate classes, but there is no universal provider adapter interface or dynamic plugin loader.

## Source areas

| Area | Responsibility |
|---|---|
| Program.cs | Startup, settings, UI culture, exception logging |
| MainForm.cs | UI, scraping orchestration, provider switching and editing |
| Domain | GameMetadata and platform definitions |
| Services | Provider clients, matching, storage, networking, XML and video |
