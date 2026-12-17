
# AGENTS.md — WindowsPrintingService (Phase 1 MVP)

## 1. Session Protocol
1. Read `AGENTS.md` and `docs/AGENT_HANDOFF.md` before modifying any files.
2. Execute all builds, tests, and Win32 printing validations natively on Windows 11 (`win-x64`), never in WSL or Linux containers.
3. Update `docs/AGENT_HANDOFF.md` at the end of every session with completed milestones, test counts, and open blockers.
4. Keep commits focused and local; do not push to remote repositories or commit generated PDFs, `bin/`, or `obj/`.

---

## 2. Project Identity & Scope
- **Domain:** College Xerox centre print management MVP (Phase 1: Windows Printing Subsystem).
- **Runtime & Tooling:** Windows 11 (`win-x64`), .NET 10 LTS (`10.0.405`), `net10.0-windows`, VS Code with C# Dev Kit.
- **Architecture:** In-process C# class library (`PrintManagement.Printing`) embedded inside a minimal WPF desktop shell (`PrintManagement.Dashboard`).
- **Core Principle:** Report what Windows confirms, never what we assume happened. Durable order lifecycle, business idempotency, and retry decisions belong to the future Java Spring Boot backend.

### Solution Layout
- `src/PrintManagement.Printing` — Pure Windows printing class library (`net10.0-windows`, zero WPF dependencies).
- `src/PrintManagement.Dashboard` — Minimal WPF shell exercising `IWindowsPrintingService`.
- `tests/PrintManagement.Printing.Tests` — Fast, deterministic xUnit unit tests (using controlled test doubles).
- `tests/PrintManagement.Printing.IntegrationTests` — Real Windows Spooler + `Microsoft Print to PDF` integration and performance tests.

---

## 3. Hard Constraints & Explicit Non-Goals

### Hard Constraints
- Use standard Windows printing APIs (`winspool.drv`, `gdi32.dll`) and existing installed printer drivers only.
- Prioritize GDI submission (`CreateDCW`, `StartDocW`, `StartPage`, `EndPage`, `EndDoc`, `AbortDoc`, `DeleteDC`) paired with a validated open-source PDF rendering library. Do NOT use `StartDocPrinterW`/`WritePrinter` RAW submission as the primary PDF pipeline.
- Never silently fall back to the Windows default printer; require an explicit `printerName`.
- Never mutate global printer defaults, printer drivers, Spooler service state, or `PRINTER_ATTRIBUTE_KEEPPRINTEDJOBS`.
- Never delegate PDF page selection (`1-3,5`, exclusions, parity, reverse order) to `DEVMODEW`—handle page selection and N-up/scaling transformations in document preparation, and apply copies/collation/scaling/N-up exactly once.
- Never automatically retry ambiguous or partially submitted print jobs.
- Wrap every Win32 `HANDLE` and `HDC` in a `SafeHandle` (`SafePrinterHandle`, `SafeDeviceContextHandle`) so handles release deterministically on both success and failure paths.
- Central Package Management is active (`Directory.Packages.props`): always add NuGet packages via `dotnet package add <PackageName> --project <ProjectPath>` and never put `Version="..."` attributes inside `.csproj` files.

### Explicit Non-Goals (Do Not Implement)
- Separate Windows Service, HTTP server, REST/SSE endpoints, IPC server, or adapter terminology/project.
- Custom spooler, custom printer driver, custom PDF renderer, or manufacturer-specific printer SDKs/protocols.
- Direct USB/COM/TCP port `9100` hardware I/O, UI automation, keyboard/mouse simulation, or shell PDF viewer commands.
- Java backend, database integration, authentication, payments, pricing, business scheduling, or production installers.

---

## 4. Mandatory Contracts & State Rules

### A. Submission Outcomes (`SubmissionOutcome`)
- `SUBMITTED`: `StartDocW` succeeded, positive `windowsJobId` captured, all intended pages submitted, and `EndDoc` succeeded.
- `SUBMISSION_FAILED`: Definitive failure occurred *before* Windows accepted/created a print job (safe for future backend to evaluate retry).
- `SUBMISSION_UNKNOWN`: Failure, timeout, or exception occurred *after* submission began without confirmed completion (including `StartDocW` succeeding but page rendering or `EndDoc` failing, or acceptance without capturing `windowsJobId`). Preserve `windowsJobId` if captured. **Never auto-retry.**

### B. `GetJobW` Bitmask Evaluation Priority (`SpoolerState`)
Evaluate `JOB_INFO_2W.Status` (`DWORD`) in this exact priority order while preserving `rawStatusMask` (`uint?`) and all decoded `statusFlags`:
1. `JOB_STATUS_ERROR` -> `SPOOLER_ERROR`
2. `JOB_STATUS_PAPEROUT | JOB_STATUS_OFFLINE | JOB_STATUS_USER_INTERVENTION | JOB_STATUS_BLOCKED_DEVQ` -> `ACTION_REQUIRED`
3. `JOB_STATUS_PAUSED` -> `PAUSED`
4. `JOB_STATUS_PRINTED` -> `SPOOLER_REPORTED_PRINTED`
5. `JOB_STATUS_COMPLETE` -> `SPOOLER_REPORTED_COMPLETE`
6. `JOB_STATUS_DELETED` -> `REMOVED` (or `CANCELLED` only when independent cancellation evidence confirms it)
7. `JOB_STATUS_DELETING` -> `REMOVAL_PENDING`
8. `JOB_STATUS_PRINTING` -> `PRINTING`
9. `JOB_STATUS_SPOOLING` -> `SPOOLING`
10. `JOB_STATUS_RETAINED` -> `RETAINED`
11. Successful observation with `Status == 0` -> `QUEUED`
12. Unclassified non-zero status mask -> `UNKNOWN`

### C. Missing Job & Unavailable Observation Rules
- **Observation Unavailable** (RPC/spooler outage, access denied, invalid handle/printer name): Return `STATUS_UNAVAILABLE`, `rawStatusMask: null`, `statusFlags: []`, and preserve last confirmed observation and completion/cancellation evidence.
- **Confirmed Job Absence** (job disappeared from spooler queue):
  - Preserve previously observed `SPOOLER_REPORTED_PRINTED` or `SPOOLER_REPORTED_COMPLETE`.
  - Otherwise preserve independently confirmed `CANCELLED` or `REMOVED`.
  - Otherwise return `PURGED_OUTCOME_UNKNOWN`. Never infer successful printing from job disappearance after `QUEUED`, `SPOOLING`, `PRINTING`, or `PAUSED`.

### D. Cancellation Outcomes (`CancellationOutcome`)
- `CANCEL_REQUEST_ACCEPTED` | `CANCEL_CONFIRMED` | `CANCEL_FAILED` | `CANCEL_UNKNOWN`
- `SetJobW` (`JOB_CONTROL_CANCEL`) acceptance is `CANCEL_REQUEST_ACCEPTED`, not `CANCEL_CONFIRMED`. Disappearance alone after a cancel request is not sufficient confirmation.

### E. Unattended `Microsoft Print to PDF`
- Set `DOCINFOW.lpszOutput` to a unique, writable absolute output file path when testing `Microsoft Print to PDF` (`PORTPROMPT:`).
- Set `DOCINFOW.lpszOutput` to `null` for all physical printer submissions.

### F. Observation & Submission DTO Schema
```json
{
  "jobReferenceId": "req_98f2a1c0",
  "printerName": "Microsoft Print to PDF",
  "windowsJobId": 17,
  "pipeline": "GDI_PDFIUM",
  "submissionOutcome": "SUBMITTED",
  "spoolerState": "PURGED_OUTCOME_UNKNOWN",
  "lastConfirmedSpoolerState": "PRINTING",
  "rawStatusMask": null,
  "statusFlags": [],
  "observedAt": "2026-12-16T20:45:00+05:30",
  "submittedAt": "2026-12-16T20:44:58+05:30",
  "error": null
}
```

Read AGENTS.md at session start and update this file before ending each session.

## Git commits

Create a local commit without waiting for a separate request when a coherent
change is complete and verified, unless the user asks to leave it uncommitted.
Group a fix or feature with its tests and relevant documentation. Split
independent changes. Skip empty commits and unfinished experiments.

- Check `git status --short` before editing. Stage only files or hunks for the
  current task. Preserve unrelated work, including already staged changes.
- Run checks appropriate to the change. Review `git diff --cached` and run
  `git diff --cached --check` before committing. Exclude generated artifacts.
- Use Conventional Commits with the subject `type(scope): imperative summary`.
  Choose a specific scope and a type such as `feat`, `fix`, `refactor`, `test`,
  `docs`, or `chore`. Aim for 72 characters or fewer with no trailing period.
  When context matters, leave a blank line and explain the reason and impact.
- Report the short hash, subject, checks run and any remaining changes.
  Keep commits local. Do not push to a remote.

Examples

- `fix(spooler): observe job status after successful submission`
- `feat(dashboard): apply the dark theme to print controls`
- `test(printing): cover paused jobs and failed queue lookups`
