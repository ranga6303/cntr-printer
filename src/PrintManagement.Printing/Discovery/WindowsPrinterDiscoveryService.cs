using static PrintManagement.Printing.Native.WinSpoolNative;

namespace PrintManagement.Printing.Discovery;

public sealed class WindowsPrinterDiscoveryService : IPrinterDiscoveryService
{
    private static PrinterInfo Read(nint ptr)
    {
        var p = Marshal.PtrToStructure<PRINTER_INFO_2W>(ptr);
        return new(Marshal.PtrToStringUni(p.Name)!, Marshal.PtrToStringUni(p.Driver) ?? "",
            Marshal.PtrToStringUni(p.Port) ?? "", p.Attributes);
    }

    public ImmutableArray<PrinterInfo> DiscoverPrinters(CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        int count = 0;
        return Query("EnumPrintersW", (nint p, int n, out int need) =>
            EnumPrintersW(6, 0, 2, p, n, out need, out count), ptr =>
            Enumerable.Range(0, count).Select(i => Read(ptr + i * Marshal.SizeOf<PRINTER_INFO_2W>())).ToImmutableArray());
    }

    public PrinterCapabilities GetPrinterCapabilities(string printerName, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        using var handle = Open(printerName);
        var printer = Query("GetPrinterW", (nint p, int n, out int need) =>
            GetPrinterW(handle, 2, p, n, out need), Read);
        if (!printer.Name.Equals(printerName, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Queue does not match the explicit printer name.");

        int Cap(ushort feature, nint buffer = 0)
        {
            token.ThrowIfCancellationRequested();
            return DeviceCapabilitiesW(printerName, printer.Port, feature, buffer, 0);
        }
        CapabilitySupport Support(ushort feature) => Cap(feature) switch
        {
            1 => CapabilitySupport.SUPPORTED,
            0 => CapabilitySupport.UNSUPPORTED,
            _ => CapabilitySupport.UNKNOWN
        };

        ImmutableArray<T> ReadList<T>(ushort feature, int stride, Func<nint, T> read)
        {
            int count = Cap(feature);
            if (count <= 0) return [];
            var ptr = Marshal.AllocHGlobal(checked(count * stride));
            try
            {
                if (Cap(feature, ptr) != count) throw new IOException("Driver capability list changed.");
                return Enumerable.Range(0, count).Select(i => read(ptr + stride * i)).ToImmutableArray();
            }
            finally { Marshal.FreeHGlobal(ptr); }
        }

        var papers = ReadList(2, 2, Marshal.ReadInt16);
        var names = ReadList(16, 128, p => Marshal.PtrToStringUni(p, 64)!.Split('\0')[0].Trim());
        var sizes = ImmutableDictionary.CreateBuilder<string, short>(StringComparer.OrdinalIgnoreCase);
        if (papers.Length == names.Length)
            for (int i = 0; i < papers.Length; i++) sizes[names[i]] = papers[i];
        var resolutions = ReadList(13, 8, p => (X: Marshal.ReadInt32(p), Y: Marshal.ReadInt32(p, 4)));
        int fields = Cap(1);
        return new(printer, Support(32), Support(7), Support(22), Cap(18), sizes.ToImmutable(),
            ReadList(6, 2, Marshal.ReadInt16),
            [.. resolutions.Where(r => r.X == r.Y).Select(r => r.X)], fields == -1 ? 0 : (uint)fields);
    }
}
