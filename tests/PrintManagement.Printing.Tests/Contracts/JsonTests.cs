using System.Text.Json;

namespace PrintManagement.Printing.Tests;

public class JsonTests
{
    [Fact]
    public void WireFormat()
    {
        var job = new PrintSubmissionResult("r", "p", null, SubmissionOutcome.SUBMISSION_UNKNOWN, null);
        var value = JsonSerializer.SerializeToElement(job, JsonSerializerOptions.Web);
        Assert.Equal(12, value.EnumerateObject().Count());
        Assert.Equal("GDI_PDFIUM", value.GetProperty("pipeline").GetString());
        Assert.Equal("SUBMISSION_UNKNOWN", value.GetProperty("submissionOutcome").GetString());
        foreach (var name in new[] { "windowsJobId", "observedAt", "submittedAt", "rawStatusMask", "error" })
            Assert.Equal(JsonValueKind.Null, value.GetProperty(name).ValueKind);
        var observed = SpoolerStatusEvaluator.Evaluate(job, uint.MaxValue);
        value = JsonSerializer.SerializeToElement(observed, JsonSerializerOptions.Web);
        var roundTrip = value.Deserialize<PrintJobObservation>(JsonSerializerOptions.Web);
        Assert.Equal(observed.RawStatusMask, roundTrip?.RawStatusMask);
        Assert.Equal(uint.MaxValue, value.GetProperty("rawStatusMask").GetUInt32());
        Assert.Equal(observed.ObservedAt, value.GetProperty("observedAt").GetDateTimeOffset());
        Assert.Equal("SPOOLER_ERROR", value.GetProperty("spoolerState").GetString());
    }
}
