using static PrintManagement.Printing.Native.WinSpoolNative;

namespace PrintManagement.Printing.Submission;

public sealed class DevModeConfigurator : IDevModeConfigurator
{
    public byte[] Configure(PrintCommand command, PrinterCapabilities caps)
    {
        string name = command.PrinterName;
        using var printer = Open(name);
        int length = DocumentPropertiesW(0, printer, name, null, null, 0);
        if (length < Marshal.SizeOf<DEVMODEW>()) throw Error("DocumentPropertiesW size");
        var buffer = new byte[length];
        if (DocumentPropertiesW(0, printer, name, buffer, null, 2) != 1)
            throw Error("DocumentPropertiesW defaults");

        ref var mode = ref MemoryMarshal.AsRef<DEVMODEW>(buffer.AsSpan());
        if (mode.Size < 220 || mode.Size + mode.Extra > length)
            throw new InvalidDataException("Invalid DEVMODE size.");

        // Apply only public fields. Keep the entire driver-specific tail through validation.
        var checks = new List<(int Offset, short Value, uint Flag)>();
        void Set(string field, int value, uint flag, bool requested)
        {
            if ((caps.Fields & flag) == 0 && !requested) return;
            int offset = Marshal.OffsetOf<DEVMODEW>(field).ToInt32();
            checks.Add((offset, checked((short)value), flag));
        }
        Set(nameof(DEVMODEW.Orientation), (int)command.Orientation + 1, 1, true);
        if (command.PaperSize != null)
        {
            mode.Fields &= ~(4u | 8u | 0x10000u);
            Set(nameof(DEVMODEW.Paper), caps.PaperSizes[command.PaperSize], 2, true);
        }
        Set(nameof(DEVMODEW.Scale), 100, 16, false);
        Set(nameof(DEVMODEW.Copies), command.Copies, 256, command.Copies > 1);
        if (command.PaperSource is short source) Set(nameof(DEVMODEW.Source), source, 512, true);
        if (command.PrintQuality is int dpi)
        {
            Set(nameof(DEVMODEW.Quality), dpi, 1024, true);
            Set(nameof(DEVMODEW.YResolution), dpi, 8192, true);
        }
        if (command.Colour is ColourMode colour) Set(nameof(DEVMODEW.Colour), colour == ColourMode.COLOUR ? 2 : 1, 2048, true);
        Set(nameof(DEVMODEW.Duplex), (int)command.Duplex + 1, 4096, command.Duplex != DuplexMode.SIMPLEX);
        Set(nameof(DEVMODEW.Collate), command.Collate ? 1 : 0, 32768, command.Collate);
        foreach (var (offset, value, flag) in checks)
        {
            mode.Fields |= flag;
            BitConverter.TryWriteBytes(buffer.AsSpan(offset), value);
        }
        const uint dmNup = 0x40;
        if ((caps.Fields & dmNup) != 0)
        {
            mode.Fields |= dmNup;
            mode.Nup = 1; // DMNUP_SYSTEM
        }
        var output = new byte[length];
        if (DocumentPropertiesW(0, printer, name, output, buffer, 10) != 1)
            throw Error("DocumentPropertiesW validate");
        var actual = MemoryMarshal.Read<DEVMODEW>(output);
        foreach (var (offset, value, flag) in checks)
            if ((actual.Fields & flag) == 0 || BitConverter.ToInt16(output, offset) != value)
                throw new InvalidOperationException($"Driver rejected DEVMODE field 0x{flag:X}.");
        return output;
    }
}
