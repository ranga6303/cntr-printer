namespace PrintManagement.Printing.Native;

internal static class WinSpoolNative
{
    private const string Lib = "winspool.drv";
    [DllImport(Lib, CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    internal static extern bool EnumPrintersW(uint flags, nint name, uint level, nint buffer, int size, out int needed, out int count);
    [DllImport(Lib, CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    internal static extern bool OpenPrinterW(string name, out SafePrinterHandle printer, nint defaults);
    [DllImport(Lib, CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    internal static extern bool ClosePrinter(nint printer);
    [DllImport(Lib, CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    internal static extern bool GetPrinterW(SafePrinterHandle printer, uint level, nint buffer, int size, out int needed);
    [DllImport(Lib, CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    internal static extern bool GetJobW(SafePrinterHandle printer, int id, uint level, nint buffer, int size, out int needed);
    [DllImport(Lib, CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    internal static extern bool SetJobW(SafePrinterHandle printer, int id, uint level, nint job, uint command);
    [DllImport(Lib, CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    internal static extern int DeviceCapabilitiesW(string name, string port, ushort feature, nint output, nint mode);
    [DllImport(Lib, CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    internal static extern int DocumentPropertiesW(nint hwnd, SafePrinterHandle printer, string name, byte[]? output, byte[]? input, int mode);
    internal static Win32Exception Error(string operation) =>
        new(Marshal.GetLastPInvokeError()) { Data = { ["operation"] = operation } };

    internal static SafePrinterHandle Open(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.Contains('\0')) throw new ArgumentException("Invalid printer name.");
        if (!OpenPrinterW(name, out var handle, 0)) throw Error("OpenPrinterW");
        return handle;
    }

    internal delegate bool ReadBuffer(nint ptr, int size, out int needed);

    internal static T Query<T>(string operation, ReadBuffer read, Func<nint, T> parse)
    {
        int size = 0;
        for (int attempt = 0; attempt < 4; attempt++)
        {
            nint ptr = size == 0 ? 0 : Marshal.AllocHGlobal(size);
            try
            {
                if (read(ptr, size, out int needed)) return parse(ptr);
                if (Marshal.GetLastPInvokeError() != 122 || needed <= size) throw Error(operation);
                size = needed;
            }
            finally { Marshal.FreeHGlobal(ptr); }
        }
        throw new IOException(operation + " buffer size kept changing.");
    }
}
