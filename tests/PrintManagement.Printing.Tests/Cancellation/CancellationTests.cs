using static PrintManagement.Printing.Contracts.CancellationOutcome;

namespace PrintManagement.Printing.Tests;

public class CancellationTests
{
    [Fact]
    public void AcceptanceDoesNotConfirmCancellation()
    {
        var job = new PrintSubmissionResult("a", "p", 1, SubmissionOutcome.SUBMITTED, DateTimeOffset.UtcNow);
        Assert.Equal(CANCEL_REQUEST_ACCEPTED, WindowsJobCanceller.Request(() => { }).Outcome);
        Assert.Equal(SpoolerState.PURGED_OUTCOME_UNKNOWN, SpoolerStatusEvaluator.Evaluate(job, null).SpoolerState);
        var confirmed = SpoolerStatusEvaluator.Evaluate(job, 256, cancellationConfirmed: true);
        Assert.Equal(SpoolerState.CANCELLED, SpoolerStatusEvaluator.Evaluate(confirmed, null).SpoolerState);
        Assert.Equal(CANCEL_CONFIRMED, new WindowsJobCanceller().CancelPrintJob(confirmed).Outcome);
        Assert.Equal(CANCEL_FAILED, WindowsJobCanceller.Request(() => throw new System.ComponentModel.Win32Exception(5)).Outcome);
        Assert.Equal(CANCEL_UNKNOWN, WindowsJobCanceller.Request(() => throw new TimeoutException()).Outcome);
    }
}
