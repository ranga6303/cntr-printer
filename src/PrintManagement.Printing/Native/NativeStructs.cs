using Microsoft.Win32.SafeHandles;

namespace PrintManagement.Printing.Native;

internal sealed class SafePrinterHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    public SafePrinterHandle() : base(true) { }
    protected override bool ReleaseHandle() => WinSpoolNative.ClosePrinter(handle);
}

internal sealed class SafeDeviceContextHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    public SafeDeviceContextHandle() : base(true) { }
    protected override bool ReleaseHandle() => GdiNative.DeleteDC(handle);
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct DOCINFOW
{
    public int Size;
    public string Name;
    public string? Output;
    public nint DataType;
    public uint Type;
}

// Public printer union on win-x64. Private bytes follow dmSize.
[StructLayout(LayoutKind.Explicit, Size = 220)]
internal struct DEVMODEW
{
    [FieldOffset(68)] public ushort Size;
    [FieldOffset(70)] public ushort Extra;
    [FieldOffset(72)] public uint Fields;
    [FieldOffset(76)] public short Orientation;
    [FieldOffset(78)] public short Paper;
    [FieldOffset(84)] public short Scale;
    [FieldOffset(86)] public short Copies;
    [FieldOffset(88)] public short Source;
    [FieldOffset(90)] public short Quality;
    [FieldOffset(92)] public short Colour;
    [FieldOffset(94)] public short Duplex;
    [FieldOffset(96)] public short YResolution;
    [FieldOffset(100)] public short Collate;
    [FieldOffset(180)] public uint Nup;
}

[StructLayout(LayoutKind.Sequential)]
internal struct PRINTER_INFO_2W
{
    public nint Server, Name, Share, Port, Driver, Comment, Location, DevMode, Separator,
        Processor, DataType, Parameters, Security;
    public uint Attributes, Priority, DefaultPriority, Start, Until, Status, Jobs, Average;
}

[StructLayout(LayoutKind.Sequential)]
internal struct JOB_INFO_2W
{
    public uint Id;
    public nint Printer, Machine, User, Document, Notify, DataType, Processor, Parameters,
        Driver, DevMode, StatusText, Security;
    public uint Status, Priority, Position, Start, Until, TotalPages, Size;
    // SYSTEMTIME is eight WORDs, aligned to two bytes even on x64.
    public ushort Year, Month, DayOfWeek, Day, Hour, Minute, Second, Milliseconds;
    public uint Time, PagesPrinted;
}
