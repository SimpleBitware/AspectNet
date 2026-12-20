namespace SimpleBitware.AspectNet.Attributes.SingleFlight;

internal sealed class SyncFlight
{
    private readonly ManualResetEventSlim done = new(initialState: false);
    private SyncOutcome? syncOutcome;
    private int completed;

    public void CompleteWithValue(object? value) => Complete(new SyncOutcome(value, null, false));

    public void CompleteWithException(Exception exception) => Complete(new SyncOutcome(null, exception, true));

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
