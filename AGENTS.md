# WindowsPrintingService Phase 1

Read docs/AGENT_HANDOFF.md at session start. Update it before ending every
session with changes, checks, unresolved decisions and next steps.

## Boundaries

The WPF dashboard hosts PrintManagement.Printing in process. Keep the library
free of WPF. Phase 1 covers printer discovery, PDF preparation, explicit
submission, job observation and user-requested cancellation.

- No HTTP or IPC server and no Windows Service.
- Never mutate PRINTER_ATTRIBUTE_KEEPPRINTEDJOBS.
- Require an explicit printer. Fail visibly if unavailable. Never silently
  fall back to the default printer.
- No automatic retries. An uncertain submission could already have printed.
- Keep submission acceptance separate from spooler outcome and physical output.

## Observation

Evaluate the GetJobW status bitmask in this priority order. First match wins.

```text
ERROR -> ACTION_REQUIRED -> PAUSED -> SPOOLER_REPORTED_PRINTED -> SPOOLER_REPORTED_COMPLETE -> REMOVED/CANCELLED -> REMOVAL_PENDING -> PRINTING -> SPOOLING -> RETAINED -> QUEUED -> UNKNOWN
```

For a missing job preserve previously confirmed completion or cancellation.
Otherwise report PURGED_OUTCOME_UNKNOWN. Disappearance alone proves neither
success nor cancellation. A cancellation request alone is not confirmation.
Keep query failures distinct from a confirmed missing job.

## Mandatory JSON contracts

Proposed Phase 1 field definitions pending review. All keys below are required.
Use camelCase, UUID strings for commandId and UTC ISO 8601 timestamps.
Carry the same commandId and printerName through all three DTOs.

### PrintCommand

```json
{
  "commandId": "5fa57842-1b0e-4b36-902c-a01a319c0cde",
  "printerName": "Office",
  "pdfPath": "C:\\Documents\\sample.pdf",
  "copies": 1
}
```

Require nonblank printerName, an absolute PDF path and positive integer copies.

### SubmissionResult

```json
{
  "commandId": "5fa57842-1b0e-4b36-902c-a01a319c0cde",
  "printerName": "Office",
  "accepted": true,
  "jobId": 42,
  "error": null
}
```

accepted is boolean. On acceptance return a positive integer jobId and null
error. On failure return null jobId and a nonempty error string.

### JobObservation

```json
{
  "commandId": "5fa57842-1b0e-4b36-902c-a01a319c0cde",
  "printerName": "Office",
  "jobId": 42,
  "observedAtUtc": "2026-12-16T15:00:00Z",
  "status": "QUEUED",
  "rawStatus": 0
}
```

Use the accepted jobId. status is one of the states above, including
PURGED_OUTCOME_UNKNOWN. REMOVED and CANCELLED are separate values.
rawStatus is the unsigned 32-bit mask or null when unavailable.

## Packages

Always use `dotnet package add <Name> --project <Path>`. Keep versions in
Directory.Packages.props. Never add Version attributes to PackageReference
items in .csproj files. Keep the default VSTest runner.
