# WindowsPrintingService

Phase 1 starts with an empty WPF window and an in-process printing library.
Step 0 contains no printing implementation or test cases.

## Build on Windows

Use Windows 11 x64 and .NET SDK 10.0.405 with the Windows desktop targeting
pack. NuGet access is needed for the first restore. For development, open
this repository folder in VS Code with C# Dev Kit.

Run from the folder containing PrintManagement.sln in PowerShell or CMD.

```powershell
dotnet restore
dotnet build --configuration Release --no-restore
dotnet test --configuration Release --no-build
```

VSTest should discover no tests until test cases are added.

## Layout

| Path | Purpose |
| --- | --- |
| src/PrintManagement.Printing | WPF-independent library |
| src/PrintManagement.Dashboard | WPF host |
| tests/PrintManagement.Printing.Tests | Unit test project |
| tests/PrintManagement.Printing.IntegrationTests | Integration project and fixtures |
| docs | Architecture, dependency decisions, printer checklist and session handoff |

Read [AGENTS.md](AGENTS.md) and the [handoff](docs/AGENT_HANDOFF.md)
before contributing.
