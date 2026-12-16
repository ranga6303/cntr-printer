namespace PrintManagement.Printing.Abstractions;

public interface IPrinterDiscoveryService
{
    ImmutableArray<PrinterInfo> DiscoverPrinters(CancellationToken token = default);
    PrinterCapabilities GetPrinterCapabilities(string printerName, CancellationToken token = default);
}

public interface ISpoolerJobObserver
{
    PrintJobObservation GetPrintJobStatus(PrintSubmissionResult previous, CancellationToken token = default);
}

public interface IWindowsJobCanceller
{
    PrintCancellationResult CancelPrintJob(PrintSubmissionResult job, CancellationToken token = default);
}

public interface IWindowsPrintingService : IPrinterDiscoveryService, ISpoolerJobObserver, IWindowsJobCanceller
{
    PrintErrorDetail? ValidatePrintCommand(PrintCommand command, CancellationToken token = default);
    PrintSubmissionResult SubmitPrintJob(PrintCommand command, CancellationToken token = default);
}

public interface IPdfDocumentPreparer
{
    PreparedDocument Prepare(PrintCommand command, CancellationToken token);
}

public interface IDevModeConfigurator
{
    byte[] Configure(PrintCommand command, PrinterCapabilities capabilities);
}

public interface IWindowsPrintSubmitter
{
    void Preflight(PrintCommand command, PrinterCapabilities capabilities, PreparedDocument document, CancellationToken token);
    PrintSubmissionResult Submit(PrintCommand command, PrinterCapabilities capabilities,
        PreparedDocument document, CancellationToken token);
}
