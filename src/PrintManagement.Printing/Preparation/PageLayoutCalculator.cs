namespace PrintManagement.Printing.Preparation;

public readonly record struct PrintableArea(int Width, int Height, int DpiX, int DpiY);
public readonly record struct Placement(int X, int Y, int Width, int Height);

public static class PageLayoutCalculator
{
    // Printer DC origin already accounts for the hardware's non-printable margins.
    public static Placement Calculate(PrintableArea area, double widthPoints, double heightPoints,
        PrintCommand command, int slot)
    {
        if (area.Width <= 0 || area.Height <= 0 || area.DpiX <= 0 || area.DpiY <= 0 ||
            !(widthPoints > 0 && heightPoints > 0) || slot < 0 || slot >= command.PagesPerSheet)
            throw new ArgumentException("Invalid page geometry.");
        var (cols, rows) = command.PagesPerSheet switch
        {
            1 => (1, 1),
            2 => (1, 2),
            4 => (2, 2),
            6 => (2, 3),
            9 => (3, 3),
            16 => (4, 4),
            _ => throw new ArgumentException("Unsupported N-up.")
        };
        if (area.Width > area.Height) (cols, rows) = (rows, cols);
        int w = area.Width / cols, h = area.Height / rows;
        double x = widthPoints * area.DpiX / 72, y = heightPoints * area.DpiY / 72;
        double scale = command.Scaling switch
        {
            ScalingMode.FIT_TO_PRINTABLE_AREA => Math.Min(w / x, h / y),
            ScalingMode.ACTUAL_SIZE => 1,
            ScalingMode.CUSTOM_PERCENTAGE when command.ScalePercentage > 0 => command.ScalePercentage.Value / 100d,
            _ => throw new ArgumentException("Invalid scale.")
        };
        int width = checked((int)Math.Round(x * scale)), height = checked((int)Math.Round(y * scale));
        if (width < 1 || height < 1 || width > w || height > h)
            throw new ArgumentException("Page will not fit. Select fit to printable area.");
        return new(slot % cols * w + (w - width) / 2, slot / cols * h + (h - height) / 2, width, height);
    }
}
