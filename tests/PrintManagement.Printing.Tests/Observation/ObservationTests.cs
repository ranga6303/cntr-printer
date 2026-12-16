using static PrintManagement.Printing.Contracts.SpoolerState;
using static PrintManagement.Printing.Observation.SpoolerStatusEvaluator;

namespace PrintManagement.Printing.Tests;

public class ObservationTests
{
    private readonly PrintSubmissionResult job = new("r", "p", 9, SubmissionOutcome.SUBMITTED, DateTimeOffset.UtcNow);

    [Theory]
    [InlineData(2 | 64, SPOOLER_ERROR)]
    [InlineData(64 | 1, ACTION_REQUIRED)]
    [InlineData(32, ACTION_REQUIRED)]
    [InlineData(1024, ACTION_REQUIRED)]
    [InlineData(512, ACTION_REQUIRED)]
    [InlineData(1 | 128, PAUSED)]
    [InlineData(128 | 4096, SPOOLER_REPORTED_PRINTED)]
    [InlineData(4096 | 256, SPOOLER_REPORTED_COMPLETE)]
    [InlineData(256 | 4, REMOVED)]
    [InlineData(4 | 16, REMOVAL_PENDING)]
    [InlineData(16 | 8, PRINTING)]
    [InlineData(8 | 8192, SPOOLING)]
    [InlineData(8192, RETAINED)]
    [InlineData(0, QUEUED)]
    [InlineData(16384, UNKNOWN)]
    public void Priority(int mask, SpoolerState expected)
    {
        var observation = Evaluate(job, (uint)mask);
        Assert.Equal(expected, observation.SpoolerState);
        Assert.Equal((uint)mask, observation.RawStatusMask);
        Assert.Equal(System.Numerics.BitOperations.PopCount((uint)mask), observation.StatusFlags.Length);
    }

    [Theory]
    [InlineData(16, PURGED_OUTCOME_UNKNOWN)]
    [InlineData(1, PURGED_OUTCOME_UNKNOWN)]
    [InlineData(128, SPOOLER_REPORTED_PRINTED)]
    [InlineData(4096, SPOOLER_REPORTED_COMPLETE)]
    [InlineData(256, REMOVED)]
    public void OutageThenAbsence(int mask, SpoolerState expected)
    {
        var before = Evaluate(job, (uint)mask);
        var unavailable = Evaluate(before, null, new("Denied", "GetJobW", 5, "Denied"));
        Assert.Equal(STATUS_UNAVAILABLE, unavailable.SpoolerState);
        Assert.Equal(before.SpoolerState, unavailable.LastConfirmedSpoolerState);
        Assert.Empty(unavailable.StatusFlags);
        Assert.Null(unavailable.RawStatusMask);
        Assert.Equal(expected, Evaluate(unavailable, null).SpoolerState);
    }

    [Fact]
    public void CompletionSurvivesRemoval() =>
        Assert.Equal(SPOOLER_REPORTED_PRINTED, Evaluate(Evaluate(Evaluate(job, 128), 256), null).SpoolerState);
}
