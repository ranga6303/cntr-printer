using PrintManagement.Printing.Preparation;
using static PrintManagement.Printing.Native.GdiNative;
using static PrintManagement.Printing.Native.PdfiumNative;

namespace PrintManagement.Printing.Submission;

public sealed class GdiPrintSubmitter(IDevModeConfigurator configurator) : IWindowsPrintSubmitter
{
    public void Preflight(PrintCommand command, PrinterCapabilities capabilities,
        PreparedDocument document, CancellationToken token) =>
        Process(command, capabilities, document, token, validateOnly: true);

    public PrintSubmissionResult Submit(PrintCommand command, PrinterCapabilities capabilities,
        PreparedDocument document, CancellationToken token) =>
        Process(command, capabilities, document, token, validateOnly: false)!;

    private PrintSubmissionResult? Process(PrintCommand command, PrinterCapabilities capabilities,
        PreparedDocument document, CancellationToken token, bool validateOnly)
    {
        token.ThrowIfCancellationRequested();
        if (!capabilities.Printer.Name.Equals(command.PrinterName, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Printer does not match capabilities.");
        var mode = configurator.Configure(command, capabilities);
        using var dc = CreateDCW("WINSPOOL", command.PrinterName, 0, mode);
        if (dc.IsInvalid) throw WinSpoolNative.Error("CreateDCW");
        return ProcessDocument(command, capabilities, dc, validateOnly, document, token);
    }

    private static PrintSubmissionResult? ProcessDocument(PrintCommand command, PrinterCapabilities capabilities,
        SafeDeviceContextHandle dc, bool validateOnly,
        PreparedDocument document, CancellationToken token)
    {
        var area = new PrintableArea(GetDeviceCaps(dc, 8), GetDeviceCaps(dc, 10),
            GetDeviceCaps(dc, 88), GetDeviceCaps(dc, 90));
        var info = new DOCINFOW
        {
            Size = Marshal.SizeOf<DOCINFOW>(),
            Name = command.JobReferenceId,
            Output = capabilities.Printer.IsPdf ? command.OutputFilePath : null
        };
        return WithDocument<PrintSubmissionResult?>(document.Bytes, doc =>
        {
            // Preflight all slots against the actual driver DC before creating a job.
            int n = command.PagesPerSheet;
            var layout = document.Pages.Select((number, i) => WithPage(doc, number, page =>
            {
                token.ThrowIfCancellationRequested();
                return PageLayoutCalculator.Calculate(area, FPDF_GetPageWidth(page),
                    FPDF_GetPageHeight(page), command, i % n);
            })).ToArray();
            if (layout.Length == 0) throw new InvalidDataException("Empty document.");

            if (capabilities.Printer.IsPdf && (info.Output == null || File.Exists(info.Output)))
                throw new IOException("Missing or occupied output path.");
            if (validateOnly) return null;

            void Render()
            {
                for (int i = 0; i < layout.Length; i++)
                {
                    token.ThrowIfCancellationRequested();
                    if (i % n == 0 && StartPage(dc) <= 0) throw WinSpoolNative.Error("StartPage");
                    var r = layout[i];
                    WithPage(doc, document.Pages[i], page =>
                    {
                        const int printingWithAnnotations = 0x801;
                        FPDF_RenderPage(dc, page, r.X, r.Y, r.Width, r.Height, 0, printingWithAnnotations);
                        return true;
                    });
                    token.ThrowIfCancellationRequested();
                    if (((i + 1) % n == 0 || i == layout.Length - 1) && EndPage(dc) <= 0)
                        throw WinSpoolNative.Error("EndPage");
                }
            }
            return Execute(command, () => StartDocW(dc, ref info), Render, () => EndDoc(dc), () => AbortDoc(dc));
        });
    }

    internal static PrintSubmissionResult Execute(PrintCommand c, Func<int> start, Action render,
        Func<int> end, Action abort)
    {
        int? id = null;
        bool rejected = false;
        try
        {
            int result = start();
            if (result <= 0)
            {
                rejected = result < 0;
                throw WinSpoolNative.Error("StartDocW");
            }
            id = result;
            render();
            if (end() <= 0) throw WinSpoolNative.Error("EndDoc");
            return new(c.JobReferenceId, c.PrinterName, id, SubmissionOutcome.SUBMITTED, DateTimeOffset.UtcNow);
        }
        catch (Exception ex)
        {
            if (id.HasValue)
            {
                try { abort(); }
                catch (Exception cleanup) { ex.Data["AbortDoc"] = cleanup.Message; }
            }
            return new(c.JobReferenceId, c.PrinterName, id,
                rejected ? SubmissionOutcome.SUBMISSION_FAILED : SubmissionOutcome.SUBMISSION_UNKNOWN,
                null, PrintErrorDetail.From(ex, "GDI submission"));
        }
    }
}
