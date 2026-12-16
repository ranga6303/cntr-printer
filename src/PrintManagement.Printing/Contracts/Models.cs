using System.Text.Json.Serialization;

namespace PrintManagement.Printing.Contracts;

[JsonConverter(typeof(JsonStringEnumConverter<PageSelectionMode>))]
public enum PageSelectionMode { ALL, CUSTOM }

[JsonConverter(typeof(JsonStringEnumConverter<PageParity>))]
public enum PageParity { ALL, ODD, EVEN }

[JsonConverter(typeof(JsonStringEnumConverter<PageOrder>))]
public enum PageOrder { NORMAL, REVERSE }

[JsonConverter(typeof(JsonStringEnumConverter<ColourMode>))]
public enum ColourMode { COLOUR, MONOCHROME }

[JsonConverter(typeof(JsonStringEnumConverter<DuplexMode>))]
public enum DuplexMode { SIMPLEX, LONG_EDGE, SHORT_EDGE }

[JsonConverter(typeof(JsonStringEnumConverter<PrintOrientation>))]
public enum PrintOrientation { PORTRAIT, LANDSCAPE }

[JsonConverter(typeof(JsonStringEnumConverter<ScalingMode>))]
public enum ScalingMode { ACTUAL_SIZE, FIT_TO_PRINTABLE_AREA, CUSTOM_PERCENTAGE }

[JsonConverter(typeof(JsonStringEnumConverter<CapabilitySupport>))]
public enum CapabilitySupport { SUPPORTED, UNSUPPORTED, UNKNOWN }

[JsonConverter(typeof(JsonStringEnumConverter<SubmissionOutcome>))]
public enum SubmissionOutcome { SUBMITTED, SUBMISSION_FAILED, SUBMISSION_UNKNOWN }

[JsonConverter(typeof(JsonStringEnumConverter<SpoolerState>))]
public enum SpoolerState { NOT_OBSERVED, QUEUED, SPOOLING, PRINTING, PAUSED, RETAINED, ACTION_REQUIRED, SPOOLER_ERROR, REMOVAL_PENDING, REMOVED, CANCELLED, SPOOLER_REPORTED_PRINTED, SPOOLER_REPORTED_COMPLETE, PURGED_OUTCOME_UNKNOWN, STATUS_UNAVAILABLE, UNKNOWN }

[JsonConverter(typeof(JsonStringEnumConverter<CancellationOutcome>))]
public enum CancellationOutcome { CANCEL_REQUEST_ACCEPTED, CANCEL_CONFIRMED, CANCEL_FAILED, CANCEL_UNKNOWN }

public sealed record PageSelection(PageSelectionMode Mode = PageSelectionMode.ALL,
    string? Include = null, string? Exclude = null, PageParity Parity = PageParity.ALL,
    PageOrder Order = PageOrder.NORMAL);

public sealed record PrintCommand(string JobReferenceId, string PrinterName, string PdfPath,
    string? OutputFilePath = null, PageSelection? PageSelection = null, int Copies = 1,
    bool Collate = false, string? PaperSize = null, DuplexMode Duplex = DuplexMode.SIMPLEX,
    ColourMode? Colour = null, PrintOrientation Orientation = PrintOrientation.PORTRAIT,
    ScalingMode Scaling = ScalingMode.FIT_TO_PRINTABLE_AREA, int? ScalePercentage = null,
    int PagesPerSheet = 1, int? PrintQuality = null, short? PaperSource = null);

public sealed record PrinterInfo(string Name, string Driver, string Port, uint Attributes)
{
    public bool IsPdf => Driver.Equals("Microsoft Print To PDF", StringComparison.OrdinalIgnoreCase);
}

public sealed record PrinterCapabilities(PrinterInfo Printer, CapabilitySupport Colour,
    CapabilitySupport Duplex, CapabilitySupport Collation, int MaxCopies,
    ImmutableDictionary<string, short> PaperSizes, ImmutableArray<short> Sources,
    ImmutableArray<int> Resolutions, uint Fields);

public sealed record PrintErrorDetail(string Code, string Operation, int? Win32ErrorCode, string Message)
{
    internal static PrintErrorDetail From(Exception e, string operation) =>
        new(e.GetType().Name, e.Data["operation"] as string ?? operation,
            (e as Win32Exception)?.NativeErrorCode, e.Message);
}

public record PrintSubmissionResult(string JobReferenceId, string PrinterName, int? WindowsJobId,
    SubmissionOutcome SubmissionOutcome, DateTimeOffset? SubmittedAt, PrintErrorDetail? Error = null)
{
    public string Pipeline => "GDI_PDFIUM";
    public SpoolerState SpoolerState { get; init; } = SpoolerState.NOT_OBSERVED;
    public SpoolerState? LastConfirmedSpoolerState { get; init; }
    public uint? RawStatusMask { get; init; }
    public ImmutableArray<string> StatusFlags { get; init; } = [];
    public DateTimeOffset? ObservedAt { get; init; }
    [JsonIgnore] internal SpoolerState? Evidence { get; init; }
}

public sealed record PrintJobObservation : PrintSubmissionResult
{
    [JsonConstructor]
    public PrintJobObservation(string jobReferenceId, string printerName, int? windowsJobId,
        SubmissionOutcome submissionOutcome, DateTimeOffset? submittedAt, PrintErrorDetail? error)
        : base(jobReferenceId, printerName, windowsJobId, submissionOutcome, submittedAt, error) { }

    public PrintJobObservation(PrintSubmissionResult previous) : base(previous) { }
}

public sealed record PrintCancellationResult(CancellationOutcome Outcome, PrintErrorDetail? Error = null);

public sealed record PreparedDocument(ImmutableArray<byte> Bytes, ImmutableArray<int> Pages);
