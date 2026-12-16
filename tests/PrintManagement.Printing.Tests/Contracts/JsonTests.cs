using System.Text.Json;

namespace PrintManagement.Printing.Tests;

public class JsonTests
{
    [Theory]
    [InlineData(0, "QUEUED", 0)]
    [InlineData(8, "SPOOLING", 1)]
    [InlineData(9, "PAUSED", 2)]
    public void DashboardSerializesLatestObservation(int mask, string state, int flagCount)
    {
        var job = new PrintSubmissionResult("r", "p", 17, SubmissionOutcome.SUBMITTED, DateTimeOffset.UtcNow);
        object result = SpoolerStatusEvaluator.Evaluate(job, (uint)mask);
        var json = JsonSerializer.SerializeToElement(result, JsonSerializerOptions.Web);
        Assert.Equal(state, json.GetProperty("spoolerState").GetString());
        Assert.Equal(state, json.GetProperty("lastConfirmedSpoolerState").GetString());
        Assert.Equal((uint)mask, json.GetProperty("rawStatusMask").GetUInt32());
        Assert.Equal(flagCount, json.GetProperty("statusFlags").GetArrayLength());
        Assert.Equal(((PrintJobObservation)result).ObservedAt, json.GetProperty("observedAt").GetDateTimeOffset());
    }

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
