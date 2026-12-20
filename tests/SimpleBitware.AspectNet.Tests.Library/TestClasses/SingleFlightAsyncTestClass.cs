using SimpleBitware.AspectNet.Attributes;

namespace SimpleBitware.AspectNet.Tests.Library.TestClasses;

public sealed class SingleFlightAsyncTestClass(bool blockExecution = false) : IDisposable
{
    private readonly TaskCompletionSource executionGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ManualResetEventSlim executionStarted = new();
    private int executionCount;

    public int ExecutionCount => Volatile.Read(ref executionCount);

    [SingleFlight]
    public async Task<int> ExecuteAsync(Guid operationId)
    {
        Console.WriteLine($"{nameof(SingleFlightAsyncTestClass)} executing {nameof(ExecuteAsync)} with operation {operationId}");
        var invocationCount = Interlocked.Increment(ref executionCount);
        executionStarted.Set();

        if (blockExecution)
            await executionGate.Task.ConfigureAwait(false);

        return invocationCount;
    }

    public bool WaitForExecution(TimeSpan timeout) => executionStarted.Wait(timeout);

    public void ReleaseExecution() => executionGate.TrySetResult();

    public void Dispose() => executionStarted.Dispose();
}
