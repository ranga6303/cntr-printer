using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace PrintManagement.Dashboard;

internal readonly record struct JobKey(uint Id, string Document, string Owner, Guid Submitted);
internal record QueueJob(JobKey Key, uint Mask, uint PagesPrinted)
{
    // Never issue controls against completed, deleted or deleting jobs, even
    // if another flag has higher display priority.
    public bool Finished => (Mask & (128 | 4096 | 256 | 4)) != 0;
    public bool Paused => (Mask & 1) != 0;
}

internal static class JobQueue
{
    private const uint PrinterUse = 8, PrinterAdminister = 4;
    private const uint JobControlPause = 1, JobControlResume = 2;
    private const int InsufficientBuffer = 122, AccessDenied = 5, InvalidParameter = 87;

    public static QueueJob[] Read(string printer)
    {
        using var handle = Open(printer, PrinterUse);
        return Query(handle, null);
    }

    public static string Change(string printer, JobKey key, bool pause)
    {
        try
        {
            // The owner can normally manage a job with PRINTER_ACCESS_USE.
            // Request administration rights only after an explicit access denial.
            try { return Send(PrinterUse); }
            catch (Win32Exception e) when (e.NativeErrorCode == AccessDenied)
            {
                return Send(PrinterUse | PrinterAdminister);
            }
        }
        catch (Win32Exception e) when (e.NativeErrorCode == AccessDenied)
        {
            return $"Access denied for job {key.Id}. Use the job owner's account or request Manage Documents permission.";
        }

        string Send(uint access)
        {
            using var handle = Open(printer, access);
            try
            {
                var job = Query(handle, key.Id).SingleOrDefault();
                if (job == null || job.Key != key || job.Finished)
                    return $"Job {key.Id} has finished, disappeared or changed. No command sent.";
                if (job.Paused == pause)
                    return $"Job {key.Id} is already {(pause ? "paused" : "unpaused")}.";
                if (!SetJobW(handle, key.Id, 0, 0, pause ? JobControlPause : JobControlResume))
                    throw Error("SetJobW");
                return $"{(pause ? "Pause" : "Resume")} request accepted for job {key.Id}.";
            }
            catch (Win32Exception e) when (e.NativeErrorCode == InvalidParameter)
            {
                return $"Job {key.Id} is no longer available for this action.";
            }
        }
    }

    private static PrinterHandle Open(string printer, uint access)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(printer);
        var defaults = new PrinterDefaults { DesiredAccess = access };
        if (!OpenPrinterW(printer, out var handle, ref defaults)) throw Error("OpenPrinterW");
        return handle;
    }

    private static QueueJob[] Query(PrinterHandle printer, uint? id)
    {
        // A queue can grow between the size probe and the data call.
        int size = 0;
        for (int attempt = 0; attempt < 4; attempt++)
        {
            nint buffer = size == 0 ? 0 : Marshal.AllocHGlobal(size);
            try
            {
                int count = 1;
                bool ok = id.HasValue
                    ? GetJobW(printer, id.Value, 1, buffer, size, out int needed)
                    : EnumJobsW(printer, 0, uint.MaxValue, 1, buffer, size, out needed, out count);
                if (!ok)
                {
                    var error = Error(id.HasValue ? "GetJobW" : "EnumJobsW");
                    if (error.NativeErrorCode != InsufficientBuffer || needed <= size) throw error;
                    size = needed;
                    continue;
                }
                int stride = Marshal.SizeOf<JobInfo1>();
                if (count < 0 || count > size / stride) throw new InvalidOperationException("Invalid spooler response.");
                var jobs = new QueueJob[count];
                for (int i = 0; i < count; i++)
                {
                    var row = Marshal.PtrToStructure<JobInfo1>(buffer + i * stride);
                    var key = new JobKey(row.Id, Marshal.PtrToStringUni(row.Document) ?? "",
                        Marshal.PtrToStringUni(row.User) ?? "", row.Submitted);
                    jobs[i] = new(key, row.Status, row.PagesPrinted);
                }
                return jobs;
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        throw new InvalidOperationException("Queue changed during refresh. Refresh again.");
    }

    private static Win32Exception Error(string operation)
    {
        int code = Marshal.GetLastPInvokeError();
        return new(code, $"{operation} ({code}): {new Win32Exception(code).Message}");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PrinterDefaults
    {
        public nint DataType, DevMode;
        public uint DesiredAccess;
    }

    // JOB_INFO_1W on win-x64. SYSTEMTIME starts at byte 76 and is used
    // as an opaque identity token, independent of the observation time.
    [StructLayout(LayoutKind.Sequential)]
    private struct JobInfo1
    {
        public uint Id;
        public nint Printer, Machine, User, Document, DataType, StatusText;
        public uint Status, Priority, Position, TotalPages, PagesPrinted;
        public Guid Submitted;
    }

    private sealed class PrinterHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        public PrinterHandle() : base(true) { }
        protected override bool ReleaseHandle() => ClosePrinter(handle);
    }

    private const string Lib = "winspool.drv";
    [DllImport(Lib, ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool OpenPrinterW(string name, out PrinterHandle handle, ref PrinterDefaults defaults);
    [DllImport(Lib, ExactSpelling = true)]
    private static extern bool ClosePrinter(nint handle);
    [DllImport(Lib, ExactSpelling = true, SetLastError = true)]
    private static extern bool EnumJobsW(PrinterHandle handle, uint first, uint count, uint level, nint data,
        int size, out int needed, out int returned);
    [DllImport(Lib, ExactSpelling = true, SetLastError = true)]
    private static extern bool GetJobW(PrinterHandle handle, uint id, uint level, nint data, int size, out int needed);
    [DllImport(Lib, ExactSpelling = true, SetLastError = true)]
    private static extern bool SetJobW(PrinterHandle handle, uint id, uint level, nint data, uint command);
}
