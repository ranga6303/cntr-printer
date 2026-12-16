using PrintManagement.Printing.Contracts;
using PrintManagement.Printing.Observation;

namespace PrintManagement.Dashboard;

internal sealed record JobRow(JobKey Key, PrintSubmissionResult Observation, QueueJob? Current, bool PauseRequested = false)
{
    public string Title => $"#{Key.Id}   {Key.Document}";
    public string Summary => $"{(PauseRequested ? "Pause requested" : Observation.SpoolerState.ToString())}   ·   {Key.Owner}";
    public bool CanControl => Current is { Finished: false };
    public bool CanResume => CanControl && (PauseRequested || Current!.Paused);
}

internal sealed class QueueHistory
{
    public JobRow[] Rows { get; private set; } = [];
    private PrintSubmissionResult? pending;

    public void Track(PrintSubmissionResult submission, QueueJob? pauseAccepted = null)
    {
        pending = submission;
        if (pauseAccepted == null) return;

        // Enable Resume immediately, but only report PAUSED when Windows sets the bit.
        var observation = SpoolerStatusEvaluator.Evaluate(submission, pauseAccepted.Mask);
        var row = new JobRow(pauseAccepted.Key, observation, pauseAccepted, !pauseAccepted.Paused);
        Rows = [row, .. Rows.Where(old => old.Key != row.Key)];
        pending = null;
    }

    public void Update(string printer, QueueJob[] jobs)
    {
        var previous = Rows.ToDictionary(row => row.Key);
        var next = new List<JobRow>();
        foreach (var job in jobs)
        {
            var key = job.Key;
            previous.Remove(key, out var prior);
            var receipt = prior?.Observation;
            if (pending?.WindowsJobId == key.Id && pending.JobReferenceId == key.Document)
            {
                receipt = pending;
                pending = null;
            }
            // External jobs have no dashboard submission receipt. Only observation
            // fields are displayed, and submission time and outcome remain unknown.
            receipt ??= new(key.Document, printer, checked((int)key.Id), SubmissionOutcome.SUBMISSION_UNKNOWN, null);
            next.Add(new(key, SpoolerStatusEvaluator.Evaluate(receipt, job.Mask), job));
        }

        if (pending is { WindowsJobId: > 0 } sent)
        {
            var key = new JobKey((uint)sent.WindowsJobId, sent.JobReferenceId, "", Guid.Empty);
            if (!previous.Values.Any(r => r.Key.Id == key.Id && r.Key.Document == key.Document))
                next.Add(new(key, SpoolerStatusEvaluator.Evaluate(sent, null), null));
            pending = null;
        }

        // Only a successful full snapshot can establish absence. Keep recent
        // history without continually changing its disappearance timestamps.
        next.AddRange(previous.Values.Select(row => row.Current == null &&
            row.Observation.SpoolerState != SpoolerState.STATUS_UNAVAILABLE ? row :
            new JobRow(row.Key, SpoolerStatusEvaluator.Evaluate(row.Observation, null), null))
            .OrderByDescending(row => row.Observation.ObservedAt).Take(30));
        Rows = next.ToArray();
    }

    public void Unavailable(Exception error)
    {
        var detail = new PrintErrorDetail("QUEUE_UNAVAILABLE", "Read queue",
            (error as System.ComponentModel.Win32Exception)?.NativeErrorCode, error.Message);
        Rows = Rows.Select(row => row.Current == null && row.Observation.SpoolerState != SpoolerState.STATUS_UNAVAILABLE
            ? row : new JobRow(row.Key, SpoolerStatusEvaluator.Evaluate(row.Observation, null, detail), null)).ToArray();
    }
}
