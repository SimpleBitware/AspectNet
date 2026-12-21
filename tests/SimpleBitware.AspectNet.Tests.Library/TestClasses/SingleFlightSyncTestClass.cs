using SimpleBitware.AspectNet.Attributes;

namespace SimpleBitware.AspectNet.Tests.Library.TestClasses;

public sealed class SingleFlightSyncTestClass(bool blockExecution = false) : IDisposable
{
    private readonly ManualResetEventSlim executionGate = new(initialState: !blockExecution);
    private readonly ManualResetEventSlim executionStarted = new();
    private int methodExecutionCount;

    public int ExecutionCount => Volatile.Read(ref methodExecutionCount);

    [SingleFlight]
    public int Execute(Guid operationId)
    {
        Console.WriteLine($"{nameof(SingleFlightSyncTestClass)} executing {nameof(Execute)} with operation {operationId}");
        var executionCount = Interlocked.Increment(ref methodExecutionCount);
        executionStarted.Set();
        executionGate.Wait();
        return executionCount;
    }

    public bool WaitForExecution(TimeSpan timeout) => executionStarted.Wait(timeout);

    public void ReleaseExecution() => executionGate.Set();

    public void Dispose()
    {
        executionGate.Dispose();
        executionStarted.Dispose();
    }
}
