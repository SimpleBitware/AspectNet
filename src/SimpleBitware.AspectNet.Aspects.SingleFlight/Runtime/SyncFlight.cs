namespace SimpleBitware.AspectNet.Aspects.SingleFlight.Runtime;

/// <summary>
/// Coordinates synchronous callers waiting for one shared outcome.
/// </summary>
public sealed class SyncFlight
{
    private readonly ManualResetEventSlim done = new(initialState: false);
    private SyncOutcome? syncOutcome;
    private int completed;

    /// <summary>
    /// Completes the flight with a successful value.
    /// </summary>
    /// <param name="value">The value produced by the leader.</param>
    public void CompleteWithValue(object? value) => Complete(new SyncOutcome(value, null, false));

    /// <summary>
    /// Completes the flight with the leader's exception.
    /// </summary>
    /// <param name="exception">The exception raised by the leader.</param>
    public void CompleteWithException(Exception exception) => Complete(new SyncOutcome(null, exception, true));

    /// <summary>
    /// Waits for the flight outcome, optionally allowing this caller to cancel its wait.
    /// </summary>
    /// <param name="cancellationToken">The token that cancels this caller's wait.</param>
    /// <returns>The value or exception recorded by the leader.</returns>
    public SyncOutcome WaitForOutcome(CancellationToken cancellationToken)
    {
        done.Wait(cancellationToken);
        return syncOutcome ?? throw new InvalidOperationException("SyncOutcome is null");
    }

    private void Complete(SyncOutcome outcome)
    {
        if (Interlocked.Exchange(ref completed, 1) != 0)
            return;

        syncOutcome = outcome;
        done.Set();
    }
}
