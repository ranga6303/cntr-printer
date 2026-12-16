namespace PrintManagement.Printing.Preparation;

public static class PrintCommandValidator
{
    public static void Validate(PrintCommand c, PrinterCapabilities caps)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(c.JobReferenceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(c.PrinterName);
        if (c.JobReferenceId.Contains('\0') || !c.PrinterName.Equals(caps.Printer.Name, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Invalid reference or queue.");
        if (!Path.IsPathFullyQualified(c.PdfPath) || !File.Exists(c.PdfPath))
            throw new ArgumentException("An existing absolute input path is required.");
        if (caps.Printer.IsPdf)
        {
            if (c.OutputFilePath is not string path || !Path.IsPathFullyQualified(path)
                || !Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase)
                || File.Exists(path) || Directory.Exists(path) || !Directory.Exists(Path.GetDirectoryName(path)))
                throw new ArgumentException("Use a new absolute .pdf output path in an existing directory.");
            using var probe = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
        }
        else if (c.OutputFilePath != null || caps.Printer.Port.Equals("PORTPROMPT:", StringComparison.OrdinalIgnoreCase)
            || caps.Printer.Port.Equals("FILE:", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Only Microsoft Print to PDF supports file output.");

        if (!Enum.IsDefined(c.Scaling) || c.PagesPerSheet is not (1 or 2 or 4 or 6 or 9 or 16)
            || (c.Scaling == ScalingMode.CUSTOM_PERCENTAGE ? c.ScalePercentage is null or <= 0 : c.ScalePercentage != null))
            throw new ArgumentException("Invalid scaling or pages per sheet.");
        bool Has(uint fields) => (caps.Fields & fields) == fields;
        if (!Enum.IsDefined(c.Orientation) || !Has(1)
            || c.PaperSize != null && (!Has(2) || !caps.PaperSizes.ContainsKey(c.PaperSize))
            || c.Copies is < 1 or > short.MaxValue || c.Copies > 1 && (!Has(256) || c.Copies > caps.MaxCopies)
            || c.Collate && (c.Copies == 1 || !Has(32768) || caps.Collation != CapabilitySupport.SUPPORTED)
            || !Enum.IsDefined(c.Duplex) || c.Duplex != DuplexMode.SIMPLEX && (!Has(4096) || caps.Duplex != CapabilitySupport.SUPPORTED)
            || c.Colour is ColourMode colour && (!Enum.IsDefined(colour) || !Has(2048)
                || colour == ColourMode.COLOUR && caps.Colour != CapabilitySupport.SUPPORTED)
            || c.PrintQuality is int dpi && (dpi is <= 0 or > short.MaxValue || !Has(9216) || !caps.Resolutions.Contains(dpi))
            || c.PaperSource is short source && (!Has(512) || !caps.Sources.Contains(source)))
            throw new ArgumentException("Unsupported or unknown printer settings.");
    }
}
