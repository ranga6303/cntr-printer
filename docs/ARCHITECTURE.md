# WindowsPrintingService — Phase 1 Architecture

## 1. System Boundary & Responsibility Split
`WindowsPrintingService` runs in-process inside `PrintManagement.Dashboard` (`net10.0-windows`) as a thin, observational orchestration layer over the Windows Print Spooler subsystem.

| Responsibility | Owner | Mechanism |
| :--- | :--- | :--- |
| Parameter validation & capability matching | `PrintManagement.Printing` | `WindowsPrinterDiscoveryService` + `PrintCommandValidator` |
| PDF validation, page slicing, parity, order, scaling & N-up | `PrintManagement.Printing` | `PageSelectionParser` + `PageLayoutCalculator` + `PdfDocumentPreparer` |
| Per-job preference mapping (`DEVMODEW`) | `PrintManagement.Printing` | `DevModeConfigurator` (`DocumentPropertiesW` with private driver data preserved) |
| GDI rendering & job submission | `PrintManagement.Printing` | `GdiPrintSubmitter` (`CreateDCW`, `StartDocW`, `StartPage`, `EndPage`, `EndDoc`) |
| Job status observation & cancellation | `PrintManagement.Printing` | `SpoolerJobObserver` (`GetJobW`) + `WindowsJobCanceller` (`SetJobW`) |
| Spooling, queue scheduling & port dispatch | Windows Print Spooler | `spoolsv.exe` |
| PDL translation & physical device I/O | Installed Printer Drivers | Existing Windows vendor drivers |

---

## 2. Internal Pipeline & Abstractions
1. **Discovery (`IPrinterDiscoveryService`):** Enumerates local and connected queues via `EnumPrintersW`, queries queue attributes via `GetPrinterW`, and inspects hardware capabilities via `DeviceCapabilitiesW` and `DocumentPropertiesW`, mapping each capability to `SUPPORTED`, `UNSUPPORTED`, or `UNKNOWN`.
2. **Validation (`PrintCommandValidator`):** Rejects unknown or unsupported printer capabilities, invalid page expressions, invalid scaling/N-up combinations, or non-null `outputFilePath` on physical printers before touching GDI.
3. **Preparation (`IPdfDocumentPreparer`):**
   - Resolves 1-based page numbers (`include`, `exclude`, `parity`, `order`), deduplicates while preserving order, and rejects empty selections.
   - Computes target printable-area geometry (`ACTUAL_SIZE`, `FIT_TO_PRINTABLE_AREA`, `CUSTOM_PERCENTAGE`, and `pagesPerSheet`).
   - Serializes native PDFium access safely across concurrent print requests.
4. **Submission (`IWindowsPrintSubmitter` — `GdiPrintSubmitter`):**
   - Clones and mutates a per-job `DEVMODEW` buffer (never modifying global defaults).
   - Opens a printer `HDC` via `CreateDCW` wrapped in `SafeDeviceContextHandle`.
   - Calls `StartDocW` (with `DOCINFOW.lpszOutput` populated only for explicit virtual PDF paths) and captures `windowsJobId` immediately.
   - Renders each prepared page via `StartPage` / `EndPage` and commits via `EndDoc`.
   - On mid-job failure, attempts `AbortDoc`, preserves the captured `windowsJobId`, and classifies the outcome as `SUBMISSION_UNKNOWN`.
5. **Observation (`ISpoolerJobObserver`):** Polls `GetJobW` (`JOB_INFO_2W`) using `(printerName, windowsJobId)`, evaluates the `Status` bitmask strictly by priority, and applies disappearance rules without inferring physical print completion.

---

## 3. Calling the library

Create a WindowsPrintingService and pass a PrintCommand. Use System.Text.Json
with JsonSerializerOptions.Web for the camelCase wire format. A minimal request
for the virtual queue looks like this.

```json
{
  "jobReferenceId": "example-001",
  "printerName": "Microsoft Print to PDF",
  "pdfPath": "C:\\Print\\source.pdf",
  "outputFilePath": "C:\\Print\\new-output.pdf",
  "pageSelection": { "mode": "CUSTOM", "include": "1-5", "exclude": "3", "parity": "ODD", "order": "REVERSE" },
  "copies": 1,
  "collate": false,
  "orientation": "PORTRAIT",
  "duplex": "SIMPLEX",
  "scaling": "FIT_TO_PRINTABLE_AREA",
  "pagesPerSheet": 2
}
```

Optional paperSize is the driver-reported name, paperSource is a tray ID and
printQuality is a square DPI resolution. Omitted colour, paper size, tray and
resolution retain driver defaults. Supply scalePercentage only with
CUSTOM_PERCENTAGE. Supported sheet counts are 1, 2, 4, 6, 9 and 16.
Validation opens the driver DC to check the actual printable area. It probes
output writability by exclusively creating a delete-on-close file. Use a
unique path per job. Validation does not reserve the path.

Pass the latest returned observation back into GetPrintJobStatus to carry
evidence forward. The service does not store jobs. A missing positive ID
on an opened queue (GetJobW error 87 with level 2) triggers disappearance
rules. Other failures and document identity mismatches report unavailable.
SetJobW acceptance alone never supplies independent cancellation evidence.

CancellationToken checks run between synchronous calls and pages. A blocked
driver call cannot be interrupted by the token. PDFium work is serialized,
including StartDoc through EndDoc. Each request holds its compressed input
in memory. FPDF_RenderPage returns void, so GDI success cannot certify
visual fidelity. Integration tests independently inspect generated page marks.

## 4. Handoff to Future Java Spring Boot Backend
- `WindowsPrintingService` maintains no database and performs no automatic retries.
- The Java backend owns durable print order persistence, idempotency keys, retry policy (allowed only on `SUBMISSION_FAILED` or explicit operator review on `SUBMISSION_UNKNOWN` / `PURGED_OUTCOME_UNKNOWN`), and business lifecycle states.