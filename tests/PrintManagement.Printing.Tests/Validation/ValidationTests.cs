using System.Collections.Immutable;

namespace PrintManagement.Printing.Tests;

public class ValidationTests
{
    [Fact]
    public void RejectsUnsupportedSettingsAndOutputOnPhysicalQueues()
    {
        var c = new PrintCommand("ref", "queue", typeof(ValidationTests).Assembly.Location);
        var caps = new PrinterCapabilities(new("queue", "driver", "USB", 0), CapabilitySupport.UNKNOWN,
            CapabilitySupport.UNSUPPORTED, CapabilitySupport.UNKNOWN, 1, ImmutableDictionary<string, short>.Empty,
            [], [], uint.MaxValue);
        PrintCommandValidator.Validate(c, caps);
        PrintCommand[] invalid = [c with { JobReferenceId=" " },c with { PrinterName="" },
            c with { Copies=2 },c with { PaperSource=3 }, c with { PrintQuality=600 },
            c with { PaperSize="A4" }, c with { Colour=ColourMode.COLOUR },c with { Duplex=DuplexMode.LONG_EDGE },
            c with { PagesPerSheet=3 },c with { ScalePercentage=50 },c with { OutputFilePath="file.pdf" }];
        foreach (var item in invalid) Assert.Throws<ArgumentException>(() => PrintCommandValidator.Validate(item, caps));
        var pdf = caps with { Printer = caps.Printer with { Driver = "Microsoft Print To PDF" } };
        Assert.Throws<ArgumentException>(() => PrintCommandValidator.Validate(c, pdf));
        Assert.Throws<ArgumentException>(() => PrintCommandValidator.Validate(c with { OutputFilePath = "relative.pdf" }, pdf));
    }
}
