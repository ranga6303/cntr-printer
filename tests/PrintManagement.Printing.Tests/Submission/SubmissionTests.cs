using static PrintManagement.Printing.Contracts.SubmissionOutcome;

namespace PrintManagement.Printing.Tests;

public class SubmissionTests
{
    [Theory]
    [InlineData(-1, false, 1, SUBMISSION_FAILED)]
    [InlineData(0, false, 1, SUBMISSION_UNKNOWN)]
    [InlineData(14, true, 1, SUBMISSION_UNKNOWN)]
    [InlineData(15, false, -1, SUBMISSION_UNKNOWN)]
    [InlineData(16, false, 1, SUBMITTED)]
    public void FailureBoundary(int id, bool fail, int end, SubmissionOutcome expected)
    {
        int starts = 0, aborts = 0;
        var result = GdiPrintSubmitter.Execute(new("a", "p", "file"), () => { starts++; return id; },
            () => { if (fail) throw new IOException(); }, () => end, () => aborts++);
        Assert.Equal(1, starts);
        Assert.Equal(expected, result.SubmissionOutcome);
        Assert.Equal(id > 0 ? id : (int?)null, result.WindowsJobId);
        Assert.Equal(expected == SUBMITTED, result.SubmittedAt.HasValue);
        Assert.Equal(id > 0 && expected != SUBMITTED ? 1 : 0, aborts);
    }

    [Fact]
    public void ParallelJobIdsAndEvidenceAreIndependent()
    {
        Parallel.For(1, 101, id =>
        {
            var job = GdiPrintSubmitter.Execute(new(id.ToString(), "p", "file"), () => id, () => { }, () => 1, () => { });
            var observed = SpoolerStatusEvaluator.Evaluate(job, id % 2 == 0 ? 128u : 16u);
            Assert.Equal(id, observed.WindowsJobId);
            Assert.Equal(id % 2 == 0 ? SpoolerState.SPOOLER_REPORTED_PRINTED : SpoolerState.PURGED_OUTCOME_UNKNOWN,
                SpoolerStatusEvaluator.Evaluate(observed, null).SpoolerState);
        });
    }
}
