# WindowsPrintingService

The WPF dashboard prints PDFs through an in-process .NET library using
PDFium, GDI and installed Windows printer drivers. The library reports
spooler observations separately from submission. Physical printer
compatibility remains **NOT_VALIDATED**.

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

The full suite uses a running Windows Spooler and the installed Microsoft
Print to PDF queue on PORTPROMPT:. It creates temporary PDFs and cancels
only its own open test job. Missing prerequisites fail the integration suite.
Run the suites separately or start the dashboard with these commands.

```powershell
dotnet test tests/PrintManagement.Printing.Tests --configuration Release --no-build
dotnet test tests/PrintManagement.Printing.IntegrationTests --configuration Release --no-build --logger "console;verbosity=detailed"
dotnet run --project src/PrintManagement.Dashboard --configuration Release --no-build
```

## Print from the dashboard

Select a queue explicitly, browse to a PDF and optionally enter one-based
pages such as `3,1-2`. For Microsoft Print to PDF, enter a **new absolute**
output path ending in .pdf. Leave that field blank for physical printers.
Validate first. Print creates a real job and queries its status once after
successful submission. A suspended queue can still report an individual
job as QUEUED (mask 0, empty flags). PAUSED requires the job's pause flag.
Check last job refreshes the observation and
Cancel last job targets that submission, regardless of the current selection.
The dashboard retains one job in memory. Review unknown results before
submitting again.

## Integration coverage

Cases A–I cover discovery, all pages, custom ranges with exclusions,
reverse odd pages, four-up with a partial sheet, landscape actual size,
custom scaling, malformed input and concurrent jobs. The tests reopen
output PDFs and sample page-specific gray marks. Further checks cover
live cancellation, oversize rejection and 24 input pages across three jobs.
The performance checks use smoke-test limits of two minutes and 256 MiB
private memory growth. They do not establish production throughput.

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
