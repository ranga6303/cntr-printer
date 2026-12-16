using static PrintManagement.Printing.Contracts.CancellationOutcome;
using static PrintManagement.Printing.Native.WinSpoolNative;

namespace PrintManagement.Printing.Observation;

public sealed class WindowsJobCanceller : IWindowsJobCanceller
{
    public PrintCancellationResult CancelPrintJob(PrintSubmissionResult job, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (job.WindowsJobId is not > 0)
            return new(CANCEL_FAILED, new("NO_JOB_ID", "CancelPrintJob", null, "Missing job ID."));
        if (job.Evidence == SpoolerState.CANCELLED) return new(CANCEL_CONFIRMED);
        return Request(() =>
        {
            using var handle = Open(job.PrinterName);
            SpoolerJobObserver.Read(handle, job);
            token.ThrowIfCancellationRequested();
            if (!SetJobW(handle, job.WindowsJobId!.Value, 0, 0, 3)) throw Error("SetJobW");
        });
    }

    internal static PrintCancellationResult Request(Action send)
    {
        try { send(); return new(CANCEL_REQUEST_ACCEPTED); }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            var outcome = ex is Win32Exception { NativeErrorCode: 5 or 1801 } or ArgumentException
                ? CANCEL_FAILED : CANCEL_UNKNOWN;
            return new(outcome, PrintErrorDetail.From(ex, "CancelPrintJob"));
        }
    }
}
