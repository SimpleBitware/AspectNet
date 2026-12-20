using SimpleBitware.AspectNet.Attributes;

namespace SimpleBitware.AspectNet.Tests.Library.TestClasses;

public sealed class SingleFlightSyncTestClass(bool blockExecution = false) : IDisposable
{
    private readonly ManualResetEventSlim executionGate = new(initialState: !blockExecution);
    private readonly ManualResetEventSlim executionStarted = new();
    private int executionCount;

    public int ExecutionCount => Volatile.Read(ref executionCount);

    [SingleFlight]
    public int Execute(Guid operationId)
    {
        Console.WriteLine($"{nameof(SingleFlightSyncTestClass)} executing {nameof(Execute)} with operation {operationId}");
        var invocationCount = Interlocked.Increment(ref executionCount);
        executionStarted.Set();
        executionGate.Wait();
        return invocationCount;
    }

    public bool WaitForExecution(TimeSpan timeout) => executionStarted.Wait(timeout);

    public void ReleaseExecution() => executionGate.Set();

    public void Dispose()
    {
        executionGate.Dispose();
        executionStarted.Dispose();
    }
}
