using SimpleBitware.AspectNet.Attributes;

namespace SimpleBitware.AspectNet.Tests.Library.TestClasses;

public sealed class CacheSingleFlightTestClass(bool blockExecution = false) : IDisposable
{
    private readonly ManualResetEventSlim executionGate = new(initialState: !blockExecution);
    private readonly TaskCompletionSource asyncExecutionGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ManualResetEventSlim executionStarted = new();
    private int methodExecutionCount;
    private int expiringMethodExecutionCount;
    private int sizeLimitedMethodExecutionCount;

    public int ExecutionCount => Volatile.Read(ref methodExecutionCount);
    public int ExpiringMethodExecutionCount => Volatile.Read(ref expiringMethodExecutionCount);
    public int SizeLimitedMethodExecutionCount => Volatile.Read(ref sizeLimitedMethodExecutionCount);

    [Cache]
    [SingleFlight]
    public int Execute(Guid operationId)
    {
        var executionCount = Interlocked.Increment(ref methodExecutionCount);
        executionStarted.Set();
        executionGate.Wait();
        return executionCount;
    }

    [Cache]
    [SingleFlight]
    public async Task<int> ExecuteAsync(Guid operationId, CancellationToken cancellationToken)
    {
        var executionCount = Interlocked.Increment(ref methodExecutionCount);
        executionStarted.Set();
        if (blockExecution)
            await asyncExecutionGate.Task.ConfigureAwait(false);
        return executionCount;
    }

    [Cache(Duration = "00:00:00.250")]
    [SingleFlight]
    public int ExecuteWithExpiration() => Interlocked.Increment(ref expiringMethodExecutionCount);

    [Cache(SizeLimit = 1)]
    [SingleFlight]
    public int ExecuteWithSizeLimit(int value) => value + Interlocked.Increment(ref sizeLimitedMethodExecutionCount);

    public bool WaitForExecution(TimeSpan timeout) => executionStarted.Wait(timeout);

    public void ReleaseExecution()
    {
        executionGate.Set();
        asyncExecutionGate.TrySetResult();
    }

    public void Dispose()
    {
        executionGate.Dispose();
        executionStarted.Dispose();
    }
}
