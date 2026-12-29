using SimpleBitware.AspectNet.Attributes;

namespace SimpleBitware.AspectNet.Tests.Library.TestClasses;

public sealed class DistributedCacheTestClass
{
    private int methodExecutionCount;
    private int asyncMethodExecutionCount;

    public int MethodExecutionCount => Volatile.Read(ref methodExecutionCount);
    public int AsyncMethodExecutionCount => Volatile.Read(ref asyncMethodExecutionCount);

    [DistributedCache]
    public int Execute(Guid operationId, int value) => value + Interlocked.Increment(ref methodExecutionCount);

    [DistributedCache]
    public async Task<int> ExecuteAsync(Guid operationId, int value)
    {
        var executionCount = Interlocked.Increment(ref asyncMethodExecutionCount);
        await Task.Yield();
        return value + executionCount;
    }
}
