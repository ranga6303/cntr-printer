using static PrintManagement.Printing.Native.WinSpoolNative;

namespace PrintManagement.Printing.Observation;

public sealed class SpoolerJobObserver : ISpoolerJobObserver
{
    internal static uint Read(SafePrinterHandle handle, PrintSubmissionResult job)
    {
        if (job.WindowsJobId is not > 0) throw new ArgumentException("Missing job ID.");
        return Query("GetJobW", (nint p, int n, out int need) =>
            GetJobW(handle, job.WindowsJobId.Value, 2, p, n, out need), ptr =>
            {
                var data = Marshal.PtrToStructure<JOB_INFO_2W>(ptr);
                if (data.Id != job.WindowsJobId || Marshal.PtrToStringUni(data.Document) != job.JobReferenceId)
                    throw new InvalidOperationException("Spooler job identity changed.");
                return data.Status;
            });
    }

    public PrintJobObservation GetPrintJobStatus(PrintSubmissionResult previous, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            if (previous.WindowsJobId is not > 0) throw new ArgumentException("Missing job ID.");
            using var handle = Open(previous.PrinterName);
            try { return SpoolerStatusEvaluator.Evaluate(previous, Read(handle, previous)); }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 87)
            {
                // Valid queue, positive job ID and fixed level 2. The ID no longer resolves.
                return SpoolerStatusEvaluator.Evaluate(previous, null);
            }
        }
        catch (Exception ex)
        {
            return SpoolerStatusEvaluator.Evaluate(previous, null, PrintErrorDetail.From(ex, "GetJobW"));
        }
    }
}
