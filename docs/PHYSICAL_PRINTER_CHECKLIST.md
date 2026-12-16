# Physical Printer On-Site Validation Checklist

**Overall Status:** `NOT_VALIDATED`

**Target Hardware:** Two large production printing machines + one small printing machine at the college Xerox centre.

> Physical printer compatibility must remain marked `NOT_VALIDATED` until each item below is executed and verified on-site against the actual deployed machines.

| Machine | Queue and driver | Evidence / operator / date | Result |
| --- | --- | --- | --- |
| Large 1 | Pending | Pending | NOT_VALIDATED |
| Large 2 | Pending | Pending | NOT_VALIDATED |
| Small | Pending | Pending | NOT_VALIDATED |

Use controlled sample documents and record expected versus observed sheet counts,
orientation, margins and order for each run. Only cancel jobs created for this check.

## 1. Environment & Driver Baseline
- [ ] Record deployment Windows edition, build number, and `.NET 10` runtime status.
- [ ] Record exact printer queue names, port types (USB / TCP-IP / WSD), and installed driver names/versions for all 3 machines.
- [ ] Verify standard non-admin Windows user permissions can enumerate queues, query capabilities, submit jobs, and call `GetJobW` / `SetJobW`.
- [ ] Snapshot initial `PRINTER_INFO_2W` defaults and `PRINTER_ATTRIBUTE_KEEPPRINTEDJOBS` flags before testing.

## 2. Capability Discovery & Preference Mapping
- [ ] Run `DiscoverPrinters` and `GetPrinterCapabilities` on all 3 machines; record `SUPPORTED`, `UNSUPPORTED`, and `UNKNOWN` fields.
- [ ] Verify silent PDF printing with zero modal dialogs or driver popups.
- [ ] Verify page selection (`CUSTOM` ranges, exclusions, odd/even parity, reverse order).
- [ ] Verify colour vs. monochrome output (`dmColor`).
- [ ] Verify supported paper sizes (e.g., A4, Letter, Legal, A3 if supported).
- [ ] Verify portrait and landscape orientation (`dmOrientation`).
- [ ] Verify simplex, long-edge duplex, and short-edge duplex (`dmDuplex`).
- [ ] Verify multi-copy and collation behavior (`dmCopies`, `dmCollate`) without duplicate application.
- [ ] Verify scaling (`ACTUAL_SIZE`, `FIT_TO_PRINTABLE_AREA`, `CUSTOM_PERCENTAGE`) and N-up (`pagesPerSheet`) margins/clipping.
- [ ] Verify optional `printQuality` and `paperSource` trays where reported `SUPPORTED`.

## 3. Spooler Telemetry, Faults & Concurrency
- [ ] Log actual `GetJobW` status bitmasks (`SPOOLING`, `PRINTING`, `PRINTED`, `COMPLETE`) on each physical machine.
- [ ] Induce recoverable faults (paper tray empty, cover open, offline) and confirm `ACTION_REQUIRED` transitions and recovery.
- [ ] Submit a multi-page job and test `CancelPrintJob` (`JOB_CONTROL_CANCEL`); verify `CANCEL_REQUEST_ACCEPTED` vs. `CANCEL_CONFIRMED` and confirm other queued jobs are unaffected.
- [ ] Submit concurrent jobs to the same printer and across different printers; verify `windowsJobId` isolation and per-job `DEVMODEW` isolation.

## 4. Post-Test Non-Invasive Verification
- [ ] Re-inspect all 3 queues and confirm global printer defaults, default printer selection, and `PRINTER_ATTRIBUTE_KEEPPRINTEDJOBS` remain identical to the pre-test snapshot.