using SimpleBitware.AspectNet.Attributes;

namespace SimpleBitware.AspectNet.Tests.Library.TestClasses;

public sealed class CacheSingleFlightTestClass(bool blockExecution = false) : IDisposable
{
    private readonly ManualResetEventSlim executionGate = new(initialState: !blockExecution);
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

    [Cache(Duration = "00:00:00.250")]
    [SingleFlight]
    public int ExecuteWithExpiration() => Interlocked.Increment(ref expiringMethodExecutionCount);

    [Cache(SizeLimit = 1)]
    [SingleFlight]
    public int ExecuteWithSizeLimit(int value) => value + Interlocked.Increment(ref sizeLimitedMethodExecutionCount);

    public bool WaitForExecution(TimeSpan timeout) => executionStarted.Wait(timeout);

    public void ReleaseExecution() => executionGate.Set();

    public void Dispose()
    {
        executionGate.Dispose();
        executionStarted.Dispose();
    }
}
