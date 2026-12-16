using static PrintManagement.Printing.Contracts.SpoolerState;

namespace PrintManagement.Printing.Observation;

public static class SpoolerStatusEvaluator
{
    private static readonly (uint Mask, string Flag, SpoolerState State)[] Priority =
    [
        (2, "ERROR", SPOOLER_ERROR),
        (64, "PAPEROUT", ACTION_REQUIRED),
        (32, "OFFLINE", ACTION_REQUIRED),
        (1024, "USER_INTERVENTION", ACTION_REQUIRED),
        (512, "BLOCKED_DEVQ", ACTION_REQUIRED),
        (1, "PAUSED", PAUSED),
        (128, "PRINTED", SPOOLER_REPORTED_PRINTED),
        (4096, "COMPLETE", SPOOLER_REPORTED_COMPLETE),
        (256, "DELETED", REMOVED),
        (4, "DELETING", REMOVAL_PENDING),
        (16, "PRINTING", PRINTING),
        (8, "SPOOLING", SPOOLING),
        (8192, "RETAINED", RETAINED),
        (2048, "RESTART", UNKNOWN),
        (16384, "RENDERING_LOCALLY", UNKNOWN)
    ];

    public static PrintJobObservation Evaluate(PrintSubmissionResult previous, uint? mask,
        PrintErrorDetail? error = null, bool cancellationConfirmed = false)
    {
        var flags = Priority.Where(f => (mask.GetValueOrDefault() & f.Mask) != 0).ToArray();
        var evidence = previous.Evidence ?? Confirmed(previous.LastConfirmedSpoolerState);
        if (cancellationConfirmed && evidence is not (SPOOLER_REPORTED_PRINTED or SPOOLER_REPORTED_COMPLETE))
            evidence = CANCELLED;
        var state = error != null ? STATUS_UNAVAILABLE :
            mask == null ? evidence ?? PURGED_OUTCOME_UNKNOWN :
            mask == 0 ? QUEUED : flags.Length == 0 ? UNKNOWN : flags[0].State;
        if (state == REMOVED && evidence == CANCELLED) state = CANCELLED;
        if (state is SPOOLER_REPORTED_PRINTED or SPOOLER_REPORTED_COMPLETE) evidence = state;
        else if (state == REMOVED) evidence ??= REMOVED;
        return new PrintJobObservation(previous)
        {
            SpoolerState = state,
            LastConfirmedSpoolerState = mask.HasValue && error == null ? state : previous.LastConfirmedSpoolerState,
            Evidence = evidence,
            RawStatusMask = error == null ? mask : null,
            StatusFlags = error == null ? [.. flags.Select(f => "JOB_STATUS_" + f.Flag)] : [],
            ObservedAt = DateTimeOffset.UtcNow,
            Error = error
        };
    }

    private static SpoolerState? Confirmed(SpoolerState? state) => state is
        SPOOLER_REPORTED_PRINTED or SPOOLER_REPORTED_COMPLETE or CANCELLED or REMOVED ? state : null;
}
