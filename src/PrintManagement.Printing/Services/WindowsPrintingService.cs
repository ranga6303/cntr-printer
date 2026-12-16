using PrintManagement.Printing.Discovery;
using PrintManagement.Printing.Observation;
using PrintManagement.Printing.Preparation;
using PrintManagement.Printing.Submission;

namespace PrintManagement.Printing.Services;

public sealed class WindowsPrintingService : IWindowsPrintingService
{
    private readonly IPrinterDiscoveryService discovery = new WindowsPrinterDiscoveryService();
    private readonly IPdfDocumentPreparer preparer = new PdfDocumentPreparer();
    private readonly IWindowsPrintSubmitter submitter = new GdiPrintSubmitter(new DevModeConfigurator());
    private readonly ISpoolerJobObserver observer = new SpoolerJobObserver();
    private readonly IWindowsJobCanceller canceller = new WindowsJobCanceller();

    public ImmutableArray<PrinterInfo> DiscoverPrinters(CancellationToken token = default) =>
        discovery.DiscoverPrinters(token);

    public PrinterCapabilities GetPrinterCapabilities(string printerName, CancellationToken token = default) =>
        discovery.GetPrinterCapabilities(printerName, token);

    private (PrinterCapabilities Caps, PreparedDocument Document) Prepare(PrintCommand c, CancellationToken token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(c.JobReferenceId);
        var caps = GetPrinterCapabilities(c.PrinterName, token);
        PrintCommandValidator.Validate(c, caps);
        return (caps, preparer.Prepare(c, token));
    }

    public PrintErrorDetail? ValidatePrintCommand(PrintCommand command, CancellationToken token = default)
    {
        try
        {
            var (caps, document) = Prepare(command, token);
            submitter.Preflight(command, caps, document, token);
            return null;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        { return PrintErrorDetail.From(e, "ValidatePrintCommand"); }
    }

    public PrintSubmissionResult SubmitPrintJob(PrintCommand command, CancellationToken token = default)
    {
        try
        {
            var (caps, document) = Prepare(command, token);
            return submitter.Submit(command, caps, document, token);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return new(command.JobReferenceId, command.PrinterName, null, SubmissionOutcome.SUBMISSION_FAILED,
                null, PrintErrorDetail.From(e, "Prepare submission"));
        }
    }

    public PrintJobObservation GetPrintJobStatus(PrintSubmissionResult previous, CancellationToken token = default) =>
        observer.GetPrintJobStatus(previous, token);

    public PrintCancellationResult CancelPrintJob(PrintSubmissionResult job, CancellationToken token = default) =>
        canceller.CancelPrintJob(job, token);
}
